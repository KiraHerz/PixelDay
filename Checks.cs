using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

namespace PixelDay {
internal static class Checks {
    [STAThread] public static void Main(){
        try{
            var app=new Application();
            var w=new Widget(new Planner(),"fake.xml",new DateTime(2026,12,18,14,30,0),true);
            w.Probe();
            new Widget(new Planner(),"fake.xml",new DateTime(2026,12,18,8,0,0),true).Preview();
            Console.WriteLine("OK");
        }catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
    }
}
internal partial class Widget {
    public void Preview(){
        data.DismissedFriday=today;
        data.Complete(data.Add("Готово",today,false),today);
        data.Add("Записать урок",today,true);
        data.Add("Проверить макеты",today,false);
        Redraw(false);
        int w=(int)Width,h=(int)Height;
        var previews=new System.Windows.Controls.Canvas {Width=w*2+54,Height=h*2+54,Background=Paint("#F1EBF7")};
        int[] hours={7,13,19,23};
        for(int i=0;i<4;i++){
            UpdateLight(today.AddHours(hours[i]).AddMinutes(i*9+10),false);
            var c=(FrameworkElement)Content;
            c.Measure(new Size(w,h));c.Arrange(new Rect(0,0,w,h));c.UpdateLayout();
            var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bitmap.Render(c);bitmap.Freeze();
            Put(previews,Pic(bitmap,w,h),18+i%2*(w+18),18+i/2*(h+18));
        }
        previews.Measure(new Size(previews.Width,previews.Height));previews.Arrange(new Rect(0,0,previews.Width,previews.Height));
        previews.UpdateLayout();
        var result=new RenderTargetBitmap((int)previews.Width,(int)previews.Height,96,96,PixelFormats.Pbgra32);
        result.Render(previews);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(result));
        using(var stream=File.Create("times.png"))encoder.Save(stream);
    }
    void Assert(bool valid,string step){
        if(!valid)throw new Exception(step);
        Console.WriteLine("PASS "+step);
    }
    void Snapshot(string file){
        var c=(FrameworkElement)Content;
        var size=new Size(Width,Height);
        c.Measure(size);c.Arrange(new Rect(size));c.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)Width,(int)Height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(c);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var stream=File.Create(file+".png"))encoder.Save(stream);
        Console.WriteLine(file+" "+Width+" x "+Height);
    }
    IEnumerable<Button> Buttons(DependencyObject o){
        if(o is Button)yield return (Button)o;
        foreach(object child in LogicalTreeHelper.GetChildren(o)){
            if(child is DependencyObject)foreach(Button b in Buttons((DependencyObject)child))yield return b;
        }
    }
    void Tap(string name){
        var button=Buttons((FrameworkElement)Content).FirstOrDefault(b=>AutomationProperties.GetName(b).StartsWith(name));
        if(button==null||!button.IsEnabled)throw new Exception("Unavailable "+name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    public void Probe(){
        Assert(Topmost,"on top");
        Snapshot("empty");
        input.Text="   ";Tap("Добавить дело");Assert(data.Items.Count==0,"ignore whitespace");
        input.Text="Проверить домашние задания";Tap("Добавить дело");Tap("Важное дело");
        Assert(data.Items.Count==1&&data.Items.First().Important,"input and star");
        data.Add("Отправить макет",today.AddDays(-1),false);
        data.Add("Записать урок",today,false);
        data.Add("Полить цветы",today,false);
        data.Add("Подготовить презентацию",today.AddDays(3),false);
        data.Add("Проверить ссылки",today.AddDays(5),false);
        for(int i=1;i<=5;i++)data.Complete(data.Add("Готово",today.AddDays(-1),false),i<=2?today.AddDays(-1):today);
        Redraw();
        Snapshot("week");
        var sameInput=input; input.Text="Черновик";
        foreach(int hour in new[]{7,13,19,23,11}) {
            UpdateLight(today.AddHours(hour).AddMinutes(24),false);
            Assert(input==sameInput&&input.Text=="Черновик","input retained");
            input.Text="";Snapshot("theme"+hour);input.Text="Черновик";
        }
        input.Text="";
        UpdateLight(today.AddHours(23),true);
        Assert(phase==Phase.Night && timeText=="23:00","animated change");
        UpdateLight(today.AddHours(11).AddMinutes(24),false);
        ResizeBy(1,0,-90,0,Width,Height,Left,Top);FinishSize();Snapshot("narrow");
        Assert(Width==254&&data.WindowHeight==0,"width alone keeps auto-height");
        ResizeBy(1,1,206,535-Height,Width,Height,Left,Top);FinishSize();Snapshot("roomy");
        Assert(Width==460&&Height==535,"diagonal resize");
        Redraw();Assert(Width==460&&Height==535,"keep manual height after refresh");
        double opposite=Left+Width, bottom=Top+Height;
        ResizeBy(-1,-1,150,180,Width,Height,Left,Top);FinishSize();Snapshot("resized");
        Assert(Width==310&&Height==355&&Left+Width==opposite&&Top+Height==bottom,"top-left resize");
        Tap("Меню");Snapshot("size-menu");Tap("Высота по списку дел");
        Assert(data.WindowWidth==310&&data.WindowHeight==0,"restore auto height");
        Tap("Меню");Tap("Исходный размер окна");Assert(Width==344&&data.WindowHeight==0,"restore default");
        Tap("Закрыть сводку");Snapshot("tasks");
        Assert(!data.ShouldShowWeek(today),"dismiss report");
        Tap("Выполнить");Snapshot("joy");Assert(data.Items.Count==5&&data.DueCount(today)==3&&data.DoneOn(today)==4,"complete");
        Tap("Вернуть дело");Assert(data.Items.Count==6&&data.DoneOn(today)==3,"undo complete");
        Tap("Календарь");Snapshot("calendar");
        Tap("Понедельник, 21");Snapshot("planned");
        input.Text="Планы на понедельник";Tap("Добавить дело");
        Assert(data.Items.Last().Day==today.AddDays(3)&&data.DueCount(today)==4,"schedule");
        Tap("Вернуться к сегодняшним");Tap("Свернуть");Snapshot("mini");
        Tap("Развернуть");Tap("Меню");Snapshot("menu");Tap("Сводка за неделю");
        Assert(manualReport&&data.Week(today).Done==5&&data.Week(today).Open==4,"manual summary");
        Tap("Закрыть сводку");
        editing=data.Items.First();Redraw();Snapshot("edit");Tap("Удалить дело");Assert(data.Items.Count==6&&data.DoneOn(today)==3,"delete");
        Tap("Вернуть дело");Assert(data.Items.Count==7,"undo delete");
        data.Add(new string('m',170),today,false);
        for(int j=0;j<20;j++)data.Add("Задача "+j,today,false);
        Redraw();Snapshot("many");Assert(Height<600,"scroll");
        data.Items.Clear();Redraw();Snapshot("done");Assert(pose==2,"nap");
    }
}
}


