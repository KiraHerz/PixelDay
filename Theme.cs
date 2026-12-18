using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace PixelDay {
internal partial class Widget {
    // Brush instances are shared by the live controls. Changing light never replaces a text box.
    const string Shell="Shell", EdgeColor="Edge", Rim="Rim", High="High", DarkRim="DarkRim",
        Note="Note", Accent="Accent", Pink="Pink", ControlFill="ControlFill", Track="Track", Shadow="Shadow", SkyType="SkyType";
    static readonly Dictionary<string,string[]> Shades=new Dictionary<string,string[]>{
        {Shell,new[]{"F6D3E2","CCD5F5","E7C4E4","57557F"}},
        {EdgeColor,new[]{"AD8499","8686B1","9F789B","A29BC9"}},
        {Rim,new[]{"5A4561","433B5C","553D5A","262339"}},
        {High,new[]{"FFF3EB","F7F9FF","FFF0ED","B8B8E5"}},
        {DarkRim,new[]{"D99FBA","9CA5D7","BB8DBF","373454"}},
        {Ink,new[]{"49344A","383354","47344E","F3ECFF"}},
        {Paper,new[]{"FFFAF6","FFF8FB","FFF5F6","35334E"}},
        {Note,new[]{"FFF0E1","FCE4EF","FFE3D9","4B4564"}},
        {Accent,new[]{"EE9CAC","F2A7C6","F3A097","A192E2"}},
        {Pink,new[]{"FFBED1","FFCAD7","FFC1D2","E2A3C1"}},
        {ControlFill,new[]{"FFF0F4","E7EAFF","F9E6FB","B0ADD8"}},
        {Track,new[]{"F9E2D9","E8E4F4","F6E2F0","4E4969"}},
        {Shadow,new[]{"EDC6D2","D3CBE1","DEC3D6","302D4C"}},
        {Dim,new[]{"826074","766985","816276","C5BEDD"}},
        {Rule,new[]{"F1DFE3","EDE1ED","F1DDE6","514C6B"}},
        {Plum,new[]{"94516B","68518D","88416B","DBCCFF"}},
        {SkyType,new[]{"50334F","42395C","59334E","FFF6DD"}}
    };
    static readonly Dictionary<string,string> NightPaint=new Dictionary<string,string>{
        {"#FFFEF8","47445F"},{"#FFFEF9","47445F"},{"#A89CB3","ADA4C8"},{"#256A5A","A8EAD4"},
        {"#934B43","FFC2CA"},{"#99504A","FFC2CA"},{"#9E4A5D","FCAEBB"},{"#286A55","A7E9D1"},
        {"#EAE0FF","6B648E"},{"#E1D8FF","695E8B"},{"#FFF0C8","62556C"},{"#DDF9E8","50687A"},
        {"#E1F7EC","464B67"},{"#28594F","D2F5EF"},{"#EEE8FF","4E476E"},{"#A49BAC","8E88A3"},
        {"#FFE2A3","63517E"},{"#E4D9FF","57557F"},{"#766194","8669AB"}
    };
    static Phase phase;
    static Color Resolve(string key){
        string[] variants;string alt;
        if(Shades.TryGetValue(key,out variants))return (Color)ColorConverter.ConvertFromString("#"+variants[(int)phase]);
        if(phase==Phase.Night&&NightPaint.TryGetValue(key,out alt))key="#"+alt;
        return (Color)ColorConverter.ConvertFromString(key);
    }
    static Brush Paint(string key){
        Brush brush;
        if(!Paints.TryGetValue(key,out brush))Paints[key]=brush=new SolidColorBrush(Resolve(key));
        return brush;
    }
    static readonly ImageSource[] Skies={Source(Pixels.Scene(Phase.Morning)),Source(Pixels.Scene(Phase.Day)),Source(Pixels.Scene(Phase.Evening)),Source(Pixels.Scene(Phase.Night))};
    Image timeImage;
    Canvas landscape;
    string timeText;
    void UpdateLight(DateTime now, bool animate){
        Phase next=Daylight.At(now);string text=now.ToString("HH:mm",Ru);
        bool change=next!=phase;
        if(change){
            phase=next;
            foreach(var pair in Paints){
                var b=(SolidColorBrush)pair.Value;
                var before=b.Color;var after=Resolve(pair.Key);
                if(before==after)continue;
                b.BeginAnimation(SolidColorBrush.ColorProperty,null);
                b.Color=after;
                if(animate&&SystemParameters.ClientAreaAnimation)b.BeginAnimation(SolidColorBrush.ColorProperty,
                    new ColorAnimation(before,after,TimeSpan.FromMilliseconds(650)){FillBehavior=FillBehavior.Stop});
            }
            if(landscape!=null)landscape.Background=new ImageBrush(Skies[(int)phase]){Stretch=Stretch.Fill};
        }
        if(text!=timeText||change){
            timeText=text;
            if(timeImage!=null)timeImage.Source=Source(Pixels.ClockFace(text,phase==Phase.Night));
            if(landscape!=null)NameFor(landscape,Daylight.Name(phase)+" "+timeText);
        }
    }
    // A stepped silhouette preserves the crisp small corners of pixel-art windows.
    internal class Stepped:Border {
        readonly int k;
        internal Stepped(int scale){k=scale;}
        protected override Size ArrangeOverride(Size finalSize) {
            double w=finalSize.Width,h=finalSize.Height;
            if(w>6*k&&h>6*k) {
                var outline=new StreamGeometry();
                using(var c=outline.Open()){
                    c.BeginFigure(new Point(3*k,0),true,true);
                    Point[] steps={
                        new Point(w-3*k,0),new Point(w-3*k,k),new Point(w-k,k),new Point(w-k,3*k),new Point(w,3*k),
                        new Point(w,h-3*k),new Point(w-k,h-3*k),new Point(w-k,h-k),new Point(w-3*k,h-k),new Point(w-3*k,h),
                        new Point(3*k,h),new Point(3*k,h-k),new Point(k,h-k),new Point(k,h-3*k),new Point(0,h-3*k),
                        new Point(0,3*k),new Point(k,3*k),new Point(k,k),new Point(3*k,k),new Point(3*k,0)};
                    c.PolyLineTo(steps,true,false);
                }
                outline.Freeze();Clip=outline;
            }
            return base.ArrangeOverride(finalSize);
        }
    }
    static Stepped Step(UIElement item,string shade,int inset,int cut) {
        return new Stepped(cut){Child=item,Background=Paint(shade),Padding=new Thickness(inset)};
    }
    static UIElement Bevel(UIElement content,string color) {
        var inside=new Border{Child=content,BorderThickness=new Thickness(1,1,0,0),BorderBrush=Paint(High),Background=Paint(color)};
        var baseLayer=new Border{Child=inside,BorderThickness=new Thickness(0,0,2,2),BorderBrush=Paint(DarkRim)};
        return Step(Step(baseLayer,color,0,1),Rim,1,1);
    }
    static Button Tile(string icon,string title,Action run,string color,double side){
        var center=new Grid{Width=side-5,Height=side-5};center.Children.Add(IconArt(icon,"#403957"));
        var b=Btn(Bevel(center,color),title,run,"Transparent",0,"Transparent");
        b.Width=b.Height=side;
        b.MouseEnter+=delegate{center.Background=Paint(Pink);};
        b.MouseLeave+=delegate{center.Background=Brushes.Transparent;};
        return b;
    }
}
}

