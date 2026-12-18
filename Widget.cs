using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Interop;

namespace PixelDay {
internal partial class Widget : Window {
    readonly Planner data;
    readonly string path;
    readonly bool test;
    DateTime today, day, month, joyUntil, undoUntil;
    bool showCalendar, showMenu, manualReport, problem;
    Entry removed, editing;
    DateTime? completed;
    readonly DispatcherTimer clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
    readonly DispatcherTimer poseClock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
    readonly DispatcherTimer undoClock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};
    Image pet;
    Canvas petStage;
    int pose;
    TextBox input;
    ScrollViewer view;
    string draft="";
    public Widget(Planner planner, string file, DateTime initial, bool testing=false) {
        data=planner;path=file;test=testing;
        today=day=initial.Date; data.Tick(today);month=day.AddDays(1-day.Day);
        data.Folded=false;
        Title="PixelDay — Мои дела";
        WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize; WindowStartupLocation=WindowStartupLocation.Manual;
        Topmost=true;ShowInTaskbar=true; ShowActivated=false;
        AllowsTransparency=true;
        UpdateLight(test?initial:DateTime.Now,false);
        FontFamily=new FontFamily("Segoe UI");FontSize=14; Background=Brushes.Transparent;
        UseLayoutRounding=true;SnapsToDevicePixels=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
        clock.Tick+=delegate{CheckDate();};
        poseClock.Tick+=delegate { AnimatePet(); };
        undoClock.Tick+=delegate {undoClock.Stop();removed=null;if(!data.Folded&&!showCalendar&&!showMenu&&editing==null)Redraw();};
        PreviewKeyDown+=HandleKey;
        Loaded+=delegate{
            if(test)return;
            Fit();clock.Start();poseClock.Start();
            if(data.RecoveredFromBackup) MessageBox.Show(this,"Задачи восстановлены из резервной копии. Проверьте последние изменения.",Title);
            Save();
        };
        Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
            if(test)return;
            if(!Save() && MessageBox.Show(this,"Последние изменения не сохранены. Всё равно выйти?",Title,MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)e.Cancel=true;
        };
        Closed+=delegate{clock.Stop();poseClock.Stop();undoClock.Stop();};
        Activated+=delegate{if(!test)CheckDate();};
        Redraw(false);
        var region=SystemParameters.WorkArea;
        Left=double.IsNaN(data.Left)?region.Right-Width-26:data.Left;
        Top=double.IsNaN(data.Top)?region.Top+42:data.Top;
    }
    void Fit(){
        if(test||!IsLoaded)return;
        var src=PresentationSource.FromVisual(this);if(src==null||src.CompositionTarget==null)return;
        var r=System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
        var tr=src.CompositionTarget.TransformFromDevice;
        Point lo=tr.Transform(new Point(r.Left,r.Top)),hi=tr.Transform(new Point(r.Right,r.Bottom));
        Left=Math.Max(lo.X,Math.Min(Left,hi.X-Width));
        Top=Math.Max(lo.Y,Math.Min(Top,hi.Y-targetHeight));
    }
    bool Save() {
        if(test)return true;
        try{
            if(!double.IsNaN(Left)&&!double.IsNaN(Top)){data.Left=Left;data.Top=Top;}
            data.Save(path);problem=false;return true;
        }catch(Exception ex){
            if(!problem){
                problem=true; MessageBox.Show(this,"Не удалось сохранить задачи. Оставьте виджет открытым и проверьте доступ к файлу.\n"+path+"\n"+ex.Message,Title,MessageBoxButton.OK,MessageBoxImage.Warning);
            }
            return false;
        }
    }
    void CheckDate() {
        if(test)return;
        var now=DateTime.Now;
        UpdateLight(now,true);
        if(today==now.Date)return;
        var next=now.Date;
        if(day==today||day<=next)day=next;
        today=next;data.Tick(today);month=day.AddDays(1-day.Day);
        if(data.ShouldShowWeek(today)&&today.DayOfWeek==DayOfWeek.Friday){
            data.Folded=false;
            if(string.IsNullOrEmpty(draft)&&editing==null&&!showCalendar&&!showMenu)day=today;
        }
        manualReport=false;Save();Redraw();
    }
    void HandleKey(object sender,KeyEventArgs e) {
        if(e.Key==Key.Escape){
            if(editing!=null){editing=null;Redraw();}
            else if(showMenu||showCalendar){showMenu=showCalendar=false;Redraw();}
            else if(day!=today)ChooseDate(today);
            else if(manualReport)HideReport();
            else if(!data.Folded)Fold();
            else Unfold();
            e.Handled=true;
        }
        if(Keyboard.Modifiers!=ModifierKeys.Control)return;
        if(e.Key==Key.N){Unfold();FocusInput();e.Handled=true;}
        if(e.Key==Key.D){ToggleCalendar();e.Handled=true;}
        if(e.Key==Key.Z&&removed!=null && !(Keyboard.FocusedElement is TextBox && ((TextBox)Keyboard.FocusedElement).CanUndo)){Undo();e.Handled=true;}
    }
    void FocusInput(){if(input!=null&&IsLoaded){input.Focus();input.CaretIndex=input.Text.Length;}}
    void Drag(object sender,MouseButtonEventArgs e){
        if(e.Handled||e.LeftButton!=MouseButtonState.Pressed)return;
        if(e.ClickCount==2){Fold();return;}
        try{DragMove();Fit();Save();}catch(InvalidOperationException){}
    }
    public void Unfold() {
        data.Folded=false;showMenu=showCalendar=false;editing=null;
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        Redraw(false);Save();if(!test){Show();Activate();}
    }
    void Fold(){
        data.Folded=!data.Folded;showMenu=showCalendar=false;editing=null;
        Redraw(false);Save();
    }
    void ToggleMenu(){showCalendar=false;showMenu=!showMenu;editing=null;Redraw();}
    void ToggleCalendar(){data.Folded=false;showMenu=false;showCalendar=!showCalendar;month=day.AddDays(1-day.Day);editing=null;Redraw();}
    void ChooseDate(DateTime target){day=target;showCalendar=showMenu=false;editing=null;Redraw();FocusInput();}
    void HideReport(){manualReport=false;data.DismissedFriday=data.LastFriday(today);Save();Redraw();}
    void AddTask(){
        if(!test)CheckDate();
        string text=Clean(draft);if(text.Length==0){FocusInput();return;}
        data.Add(text,day,false); draft="";editing=null; Save(); Redraw();FocusInput();if(view!=null)view.ScrollToEnd();
    }
    void RemoveTask(Entry item,bool done){
        if(!test)CheckDate();
        editing=null;removed=item;completed=done?(DateTime?)today:null;
        if(done){
            data.Complete(item,today);joyUntil=DateTime.Now.AddMilliseconds(1650);
        }else data.Delete(item);
        undoUntil=DateTime.Now.AddSeconds(6); undoClock.Stop();if(!test)undoClock.Start(); Save();Redraw();
        if(done){
            if(pet!=null && !test){
                var jump=new TranslateTransform();pet.RenderTransform=jump;
                var a=new DoubleAnimation(0,-8,TimeSpan.FromMilliseconds(165)){AutoReverse=true,RepeatBehavior=new RepeatBehavior(2),EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}};
                jump.BeginAnimation(TranslateTransform.YProperty,a);
                poseClock.Stop();poseClock.Interval=TimeSpan.FromMilliseconds(1700);poseClock.Start();
            }
        }
    }
    void Undo(){
        if(removed==null)return;
        data.Undo(removed,completed);removed=null;undoClock.Stop();joyUntil=DateTime.MinValue;Save();Redraw();
    }
    int RestPose(){return DateTime.Now<joyUntil?1:data.DueCount(today)==0?2:0;}
    void AnimatePet(){
        int next=RestPose();
        if(next==0&&pose==0)next=3;
        pose=next;poseClock.Interval=TimeSpan.FromMilliseconds(next==3?155:4600);
        if(pet==null)return;
        pet.Source=Cats[pose];if(petStage!=null&&petStage.Children.Count>1)petStage.Children[1].Visibility=pose==1?Visibility.Visible:Visibility.Hidden;
    }
    UIElement Header() {
        var p=new StackPanel{Background=Paint(Shell)};
        var bar=Cols(0,32,31);bar.Height=36;bar.Cursor=Cursors.SizeAll;
        bar.Background=Paint(Shell);bar.MouseLeftButtonDown+=Drag;
        var heading=Txt("Мои дела",16,Ink,true);heading.FontFamily=new FontFamily("Tahoma");
        heading.Margin=Edges(12,0,0,2);heading.IsHitTestVisible=false;At(bar,0,heading);
        var shine=new Canvas{Width=63,Height=30,HorizontalAlignment=HorizontalAlignment.Right,
            VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        Put(shine,IconArt("glint","#8F739D",1),4,16);
        Put(shine,IconArt("star","#534361",2),18,3);
        Put(shine,IconArt("glint","#866D96",1),45,7);At(bar,0,shine);
        At(bar,1,Tile("minus","Свернуть в плашку",Fold,ControlFill,27));
        At(bar,2,Tile(showMenu?"close":"menu",showMenu?"Закрыть меню":"Меню",ToggleMenu,Pink,27));
        p.Children.Add(bar);
        var sky=landscape=new Canvas{Height=82,Background=new ImageBrush(Skies[(int)phase]){Stretch=Stretch.Fill},Cursor=Cursors.SizeAll,ClipToBounds=true};
        RenderOptions.SetBitmapScalingMode(sky,BitmapScalingMode.NearestNeighbor);
        sky.MouseLeftButtonDown+=Drag;
        NameFor(sky,Daylight.Name(phase)+" "+timeText);
        timeImage=Put(sky,Pic(Source(Pixels.ClockFace(timeText,phase==Phase.Night)),84,23),13,12);
        var date=Txt(DateLabel(today),14,SkyType,true);date.IsHitTestVisible=false;Put(sky,date,13,39);
        pose=RestPose();petStage=new Canvas{Width=100,Height=90,IsHitTestVisible=false};
        pet=Put(petStage,Pic(Cats[pose],80,70),5,7);
        var heart=Put(petStage,IconArt("heart","#58445F"),79,3);heart.Visibility=pose==1?Visibility.Visible:Visibility.Hidden;
        sky.Children.Add(petStage);Canvas.SetRight(petStage,39);Canvas.SetTop(petStage,1);
        p.Children.Add(PanelBox(sky,Shell,EdgeColor,1));
        return p;
    }
    UIElement Mini(){
        var g=Cols(44,0,33);g.Height=39;g.Background=Paint(Shell);g.MouseLeftButtonDown+=Drag;g.Cursor=Cursors.SizeAll;
        pose=RestPose();pet=Pic(Cats[pose],44,39);petStage=null;At(g,0,pet);
        int n=data.DueCount(today);
        At(g,1,Btn(Txt(n==0?"Всё готово":CountLabel(n),14,Ink,true),"Развернуть",Fold));
        At(g,2,Tile("down","Развернуть",Fold,Pink,27));return g;
    }
    UIElement Report(){
        WeekInfo w=data.Week(today);
        var panel=new StackPanel();
        string range=w.Start.Month==w.End.Month?w.Start.Day+"–"+w.End.ToString("d MMMM",Ru):w.Start.ToString("d MMM",Ru)+" – "+w.End.ToString("d MMM",Ru);
        var top=Cols(27,0,27);top.Height=26;
        At(top,0,IconArt("trophy"));At(top,1,Txt("Сводка за "+range,14,Ink,true)).Margin=Edges(6);
        At(top,2,Btn(IconArt("close",Ink,1),"Закрыть сводку",HideReport));panel.Children.Add(top);
        Grid counts=Cols(0,0); counts.Margin=Edges(7,1,0,2);
        At(counts,0,Txt("Выполнено  "+w.Done,14,"#256A5A",true));
        At(counts,1,Txt("Осталось  "+w.Open,14,"#934B43",true));panel.Children.Add(counts);
        var card=Step(Step(panel,Note,5,1),EdgeColor,1,1);card.Margin=Edges(10,8,10,6);
        card.ToolTip="Выполнено с понедельника по пятницу. В остатке — все незакрытые дела к этой дате.";
        return card;
    }
    UIElement UndoBar(){
        var row=Cols(0,78);row.Height=30;row.Margin=Edges(14,0,8,0);
        At(row,0,Txt(completed==null?"Дело удалено":"Дело выполнено!",13,"#28594F",true));At(row,1,Small("Отменить","Вернуть дело",Undo));
        return PanelBox(row,"#E1F7EC","#C1DACF",0);
    }
    UIElement NewTask(){
        var g=Cols(0,40,36);g.Margin=Edges(2,7,7,3);g.Height=35;
        At(g,1,Tile("calendar","Календарь  ·  Ctrl+D",ToggleCalendar,ControlFill,34));
        var inside=Cols(0);
        var box=new Grid(); var placeholder=Txt(day==today?"Новое дело…":"Добавить на "+day.ToString("d MMMM",Ru)+"…",14,Dim);
        placeholder.Margin=Edges(9,0,0,1);placeholder.IsHitTestVisible=false;box.Children.Add(placeholder);
        var field=Field(draft,"Новое дело");input=field;field.Margin=Edges(5,0,0,0);
        placeholder.Visibility=draft.Length==0?Visibility.Visible:Visibility.Collapsed;
        field.TextChanged+=delegate{ draft=field.Text;placeholder.Visibility=draft.Length==0?Visibility.Visible:Visibility.Collapsed;};
        field.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter){e.Handled=true;AddTask();}};
        box.Children.Add(field);At(inside,0,box);
        At(g,2,Tile("plus","Добавить дело  ·  Enter",AddTask,Pink,34));
        var frame=Step(Step(inside,"#FFFEF8",1,1),EdgeColor,1,1);frame.Margin=Edges(0,0,3);At(g,0,frame);
        return PanelBox(g,Shell,Shell,0);
    }
    UIElement TaskRow(Entry item) {
        if(item==editing)return EditRow(item);
        var g=Cols(36,0,34);g.Margin=Edges(6,0,6);g.MinHeight=40;
        var check=PanelBox(null,"#FFFEF8",EdgeColor,1);check.Height=check.Width=18;check.CornerRadius=new CornerRadius(4);
        var complete=Btn(check,"Выполнить — "+item.Text,()=>RemoveTask(item,true),"Transparent",0,"#DDF9E8");At(g,0,complete);
        complete.MouseEnter+=delegate{check.Child=IconArt("ok","#21765F",1);check.Background=Paint(Mint);};
        complete.MouseLeave+=delegate{check.Child=null;check.Background=Paint("#FFFEF8");};
        var block=new StackPanel{Margin=Edges(5,7,3,7),VerticalAlignment=VerticalAlignment.Center,Background=Brushes.Transparent,Cursor=Cursors.IBeam,Focusable=true};
        var label=Txt(item.Text,14.5,Ink,item.Important);label.TextWrapping=TextWrapping.Wrap;label.TextTrimming=TextTrimming.None;
        block.Children.Add(label);
        if(item.Day<today){
            var s=Txt("С "+item.Day.ToString(item.Day.Year==today.Year?"d MMMM":"d MMMM yyyy",Ru),12,"#99504A",true);
            s.Margin=Edges(0,1);block.Children.Add(s);
        }
        block.ToolTip="Изменить или удалить";NameFor(block,"Изменить — "+item.Text);
        block.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;editing=item;Redraw(false);};
        block.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter){e.Handled=true;editing=item;Redraw(false);}};
        At(g,1,block);
        At(g,2,Btn(IconArt("star",item.Important?Ink:"#A89CB3",2,item.Important),item.Important?"Снять приоритет":"Важное дело",
               delegate{item.Important=!item.Important;Save();Redraw();if(view!=null&&item.Important)view.ScrollToTop();},"Transparent",0,"#FFF0C8"));
        return g;
    }
    UIElement EditRow(Entry item) {
        var g=Cols(34,0,33,31);g.Height=44;g.Margin=Edges(7,2,7,2);
        var edit=Field(item.Text,"Изменить дело");
        Action save=delegate {
            string s=Clean(edit.Text);if(s.Length==0){edit.Focus();return;}
            item.Text=s;editing=null;Save();Redraw();
        };
        At(g,0,Btn(IconArt("bin","#9E4A5D"),"Удалить дело",()=>RemoveTask(item,false)));
        At(g,1,PanelBox(edit,"#FFFEF9",Plum,1));
        At(g,2,Btn(IconArt("ok","#286A55"),"Сохранить",save));
        At(g,3,Btn(IconArt("close",Dim),"Отменить правку",delegate{editing=null;Redraw();}));
        edit.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter){e.Handled=true;save();}};
        edit.Loaded+=delegate{edit.Focus();edit.SelectAll();edit.BringIntoView();};
        return g;
    }
    UIElement List() {
        var tasks=new StackPanel();
        if(day==today&&(manualReport||data.ShouldShowWeek(today)))tasks.Children.Add(Report());
        var items=data.Items.Where(i=>day==today?i.Day<=day:i.Day==day).OrderByDescending(i=>i.Important).ThenBy(i=>i.Day);
        foreach(var i in items){
            if(tasks.Children.Count>0)tasks.Children.Add(new Border{Height=1,Background=Paint(Rule),Margin=Edges(13,0,13)});
            tasks.Children.Add(TaskRow(i));
        }
        if(tasks.Children.Count==0)tasks.Children.Add(new Border{Height=35});
        view=new ScrollViewer{Content=tasks,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            MaxHeight=Math.Min(292,Math.Max(94,SystemParameters.WorkArea.Height-375)),Focusable=false};
        return view;
    }
    UIElement FutureLabel(){
        var row=Cols(0,86);row.Height=38;row.Margin=Edges(13,0,9);
        At(row,0,Txt(DateLabel(day),14,Plum,true)); At(row,1,Small("← Сегодня","Вернуться к сегодняшним делам",()=>ChooseDate(today)));
        return PanelBox(row,"#EEE8FF",Rule,0);
    }
    UIElement CalendarPage(){
        var p=new StackPanel{Margin=Edges(12,9,12,11)};
        var nav=Cols(34,0,34);nav.Height=30;
        var prev=Btn(IconArt("left"),"Предыдущий месяц",delegate{month=month.AddMonths(-1);Redraw(false);});
        if(month.Year==today.Year&&month.Month==today.Month){prev.IsEnabled=false;prev.Opacity=.3;}
        At(nav,0,prev);var caption=Txt(Upper(month.ToString("MMMM yyyy",Ru)),15,Ink,true);caption.HorizontalAlignment=HorizontalAlignment.Center;At(nav,1,caption);
        var next=Btn(IconArt("right"),"Следующий месяц",delegate{month=month.AddMonths(1);Redraw(false);});At(nav,2,next);
        if(month.Year==9999&&month.Month==12)next.IsEnabled=false;p.Children.Add(nav);
        var grid=new UniformGrid{Columns=7,Margin=Edges(0,4)};
        foreach(var name in new[]{"Пн","Вт","Ср","Чт","Пт","Сб","Вс"}){
            var t=Txt(name,12,Dim,true);t.HorizontalAlignment=HorizontalAlignment.Center;t.Height=29;grid.Children.Add(t);
        }
        int blanks=((int)month.DayOfWeek+6)%7;
        for(int i=0;i<blanks;i++)grid.Children.Add(new Border());
        var dates=new HashSet<DateTime>(data.Items.Select(i=>i.Day.Date));
        for(int i=0;i<DateTime.DaysInMonth(month.Year,month.Month);i++){
            DateTime d=month.AddDays(i);
            var cell=new Grid{Width=34,Height=30};var n=Txt(d.Day.ToString(),14,d<today?"#A49BAC":d==day?"#FFFFFF":Ink,d==today||d==day);
            n.HorizontalAlignment=HorizontalAlignment.Center;cell.Children.Add(n);
            if(dates.Contains(d))cell.Children.Add(new Border{Width=5,Height=3,VerticalAlignment=VerticalAlignment.Bottom,
                HorizontalAlignment=HorizontalAlignment.Center,Background=Paint(d==day?Honey:Plum),Margin=Edges(0,0,0,1)});
            var tile=Btn(cell,DateLabel(d),()=>ChooseDate(d),d==day?"#766194":d==today?"#FFE2A3":"Transparent",0,d==day?"#57448D":"#E1D8FF");
            tile.IsEnabled=d>=today;tile.Margin=new Thickness(1);grid.Children.Add(tile);
        }
        p.Children.Add(grid);p.Children.Add(new Border{Height=9});
        var ends=Cols(0,0);ends.Height=32;
        At(ends,0,Btn(Txt("Сегодня",14,Ink,true),"Дела на сегодня",()=>ChooseDate(today),Note,1)).Margin=Edges(0,0,4);
        At(ends,1,Btn(Txt("Закрыть",14,Ink,true),"Закрыть календарь",ToggleCalendar,Track,1)).Margin=Edges(4);p.Children.Add(ends);
        return p;
    }
    UIElement MenuPage() {
        var p=new StackPanel{Margin=Edges(10,8,10,9)};
        Action<string,string,Action> menuItem=delegate(string key,string label,Action run){
            Grid row=Cols(32,0);row.Width=296;row.Height=38;
            At(row,0,IconArt(key));At(row,1,Txt(label,14,Ink,true)).Margin=Edges(8);
            p.Children.Add(Btn(row,label,run));
        };
        menuItem("calendar","Календарь",ToggleCalendar);
        menuItem("trophy","Сводка за неделю",delegate{showMenu=false;manualReport=true;day=today;Redraw();});
        if(data.WindowHeight>0)menuItem("auto","Высота по списку дел",delegate{ResetSize(false);});
        if(data.WindowHeight>0||data.WindowWidth!=344)menuItem("resize","Исходный размер окна",delegate{ResetSize(true);});
        bool enabled=!test&&Startup.Enabled;
        menuItem(enabled?"ok":"plus",enabled?"Отключить автозапуск":"Включить автозапуск",delegate{
            if(test)return;
            try{Startup.Set(!enabled);Redraw(false);}
            catch(Exception e){MessageBox.Show(this,e.Message,Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
        });
        p.Children.Add(Line());menuItem("minus","Свернуть в плашку",Fold);
        menuItem("close","Выйти из виджета",()=>Close());return p;
    }
    double targetHeight;
    void Redraw(bool animate=true) {
        bool returnFocus=input!=null&&input.IsKeyboardFocusWithin;
        int caret=returnFocus?input.CaretIndex:0;
        double offset=view==null?0:view.VerticalOffset;
        view=null;input=null;landscape=null;timeImage=null;
        var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Top,Background=Paint(Paper)};
        if(data.Folded)stack.Children.Add(Mini());
        else{
            stack.Children.Add(Header());
            if(showMenu)stack.Children.Add(MenuPage());
            else if(showCalendar)stack.Children.Add(CalendarPage());
            else{
                bool hasMeter=day==today&&(data.DoneOn(today)+data.DueCount(today)>0);
                if(day!=today)stack.Children.Add(FutureLabel());
                else if(hasMeter)stack.Children.Add(Meter(data.DoneOn(today),data.DueCount(today)));
                if(hasMeter)stack.Children.Add(Line());
                stack.Children.Add(List());
                if(removed!=null && DateTime.Now<undoUntil)stack.Children.Add(UndoBar());
                stack.Children.Add(NewTask());
            }
        }
        double old=Height;
        BeginAnimation(HeightProperty,null);
        BuildFrame(stack);
        ResizeContent();
        double h=targetHeight;
        if(!test&&IsLoaded&&animate&&SystemParameters.ClientAreaAnimation&&!double.IsNaN(old)&&Math.Abs(old-h)>1){
            var transition=new DoubleAnimation(old,h,TimeSpan.FromMilliseconds(165)){
                EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
            BeginAnimation(HeightProperty,transition);
        }
        Fit();
        if(view!=null&&offset>0)view.ScrollToVerticalOffset(offset);
        if(returnFocus&&input!=null){input.Focus();input.CaretIndex=Math.Min(caret,draft.Length);}
    }
}
}


