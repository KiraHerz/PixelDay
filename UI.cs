using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Controls.Primitives;

namespace PixelDay {
internal partial class Widget : Window {
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    static readonly Dictionary<string,Brush> Paints = new Dictionary<string,Brush>();
    const string Ink = "#322B4B", Paper = "#FFF9EC", Lilac = "#D2C4FF", Plum = "#614B91",
        Dim = "#756984", Cream = "#FFF2CD", Rule = "#E8DDDF", Mint = "#80E0BE", Honey = "#FFD576";
    static string Upper(string s){return char.ToUpper(s[0],Ru)+s.Substring(1);}
    static string DateLabel(DateTime day){return Upper(day.ToString("dddd, d MMMM",Ru));}
    static string CountLabel(int n) {
        int a=n%10, b=n%100;
        return n+((b>=11&&b<=14) ? " дел" : a==1?" дело":a>=2&&a<=4?" дела":" дел");
    }
    static void NameFor(DependencyObject o,string label) { AutomationProperties.SetName(o,label); }
    static Thickness Edges(double x=0,double y=0,double right=0,double bottom=0) {return new Thickness(x,y,right,bottom);}
    static TextBlock Txt(string s,double size=14,string color=Ink,bool strong=false) {
        var t=new TextBlock {Text=s,Foreground=Paint(color),FontSize=size,
            FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        return t;
    }
    static Grid Cols(params double[] sizes) {
        var g=new Grid();
        foreach(double n in sizes) g.ColumnDefinitions.Add(new ColumnDefinition{Width=n==0?new GridLength(1,GridUnitType.Star):new GridLength(n)});
        return g;
    }
    static T At<T>(Grid g,int i,T child) where T:UIElement {Grid.SetColumn(child,i);g.Children.Add(child);return child;}
    static T Put<T>(Canvas g,T child,double x,double y) where T:UIElement {
        Canvas.SetLeft(child,x);Canvas.SetTop(child,y);g.Children.Add(child);return child;
    }
    static Border PanelBox(UIElement el,string bg,string line,double border=2,double pad=0){
        return new Border{Child=el,Background=Paint(bg),BorderBrush=Paint(line),BorderThickness=new Thickness(border),Padding=new Thickness(pad)};
    }
    static Border Line(string color=Rule,double height=1){return new Border{Height=height,Background=Paint(color)};}
    static ImageSource Source(byte[] png) {
        var v=new BitmapImage();
        using(var stream=new MemoryStream(png)){
            v.BeginInit();v.CacheOption=BitmapCacheOption.OnLoad;v.StreamSource=stream;v.EndInit();v.Freeze();
        }
        return v;
    }
    static Image Pic(ImageSource src,double w,double h) {
        var i=new Image{Source=src,Width=w,Height=h,Stretch=Stretch.Fill,SnapsToDevicePixels=true,IsHitTestVisible=false};
        RenderOptions.SetBitmapScalingMode(i,BitmapScalingMode.NearestNeighbor);return i;
    }

    static readonly ImageSource[] Cats={Source(Pixels.Cat(0)),Source(Pixels.Cat(1)),Source(Pixels.Cat(2)),Source(Pixels.Cat(3))};
    static readonly Dictionary<string,string> Glyphs=new Dictionary<string,string>{
        {"heart",".###.###./#wwp#ppp#/#wppppwp#/#ppppppp#/.#ppppp#./..#ppp#../...#p#.../....#...."},
        {"glint","....#..../...#w#.../...#w#.../..#www#../##wwwww##/..#www#../...#w#.../...#w#.../....#...."},
        {"star",".....#...../....#o#..../....#o#..../####owo####/#owooooooo#/.#ooooooo#./..#ooooo#../..#ooooo#../.#ooo#ooo#./.#oo#.#oo#./.###...###."},
        {"plus","...#.../...#.../...#.../#######/...#.../...#.../...#..."},
        {"minus","#######"},
        {"menu","#######/......./#######/......./#######"},
        {"close","#.....#/.#...#./..#.#../...#.../..#.#../.#...#./#.....#"},
        {"ok",".......#/......#./.....#../#...#.../.#.#..../..#....."},
        {"left","...#../..#.../.#..../#...../.#..../..#.../...#.."},
        {"right","..#.../...#../....#./.....#/....#./...#../..#..."},
        {"down","#.....#/.#...#./..#.#../...#..."},
        {"calendar","..#...#../#########/#p#ppp#p#/#ppppppp#/#########/#wwwwwww#/#w#w#w#w#/#wwwwwww#/#w#w#www#/#wwwwwww#/#########"},
        {"bin","...###.../..#...#../#########/.#.....#./.#.#.#.#./.#.#.#.#./.#.#.#.#./.#.#.#.#./.#######."},
        {"trophy",".#######./##ooooo##/#owooooo#/#o#ooo#o#/.##ooo##./...#o#.../....#..../...#o#../..#####.."},
        {"resize","#########/#.......#/#.......#/#.......#/#.....#.#/#....#..#/#...#..##/#.....#.#/#########"},
        {"auto","...#.../..###../.#.#.#./...#.../...#.../...#.../.#.#.#./..###../...#..."}
    };
    static FrameworkElement IconArt(string key,string color=Ink,int size=2,bool filled=true) {
        string[] map=Glyphs[key].Split('/');
        Canvas cv=new Canvas{Width=map[0].Length*size,Height=map.Length*size,VerticalAlignment=VerticalAlignment.Center,
            HorizontalAlignment=HorizontalAlignment.Center,IsHitTestVisible=false};
        RenderOptions.SetEdgeMode(cv,EdgeMode.Aliased);
        for(int y=0;y<map.Length;y++) for(int x=0;x<map[y].Length;x++){
            char point=map[y][x];
            if(point=='.'||point==' '||(!filled&&point!='#'))continue;
            string c=point=='o'?"#FFDA82":point=='p'?"#FFB2C7":point=='w'?"#FFFDF1":color;
            int last=x;while(last+1<map[y].Length&&map[y][last+1]==point)last++;
            Put(cv,new Rectangle{Width=(last-x+1)*size,Height=size,Fill=Paint(c)},x*size,y*size);x=last;
        }
        return cv;
    }
    static ControlTemplate Face() {
        var frame=new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        frame.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));
        frame.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Control.BorderThicknessProperty));
        var inside=new FrameworkElementFactory(typeof(ContentPresenter));
        inside.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        inside.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);frame.AppendChild(inside);
        var t=new ControlTemplate(typeof(Button)){VisualTree=frame};
        return t;
    }
    static readonly ControlTemplate ButtonFace=Face();
    static Button Btn(UIElement content,string label,Action click,string bg="Transparent",double stroke=0,string hover="#EAE0FF"){
        var b=new Button{Template=ButtonFace,Content=content,Cursor=Cursors.Hand,Foreground=Paint(Ink),Background=Paint(bg),
          BorderBrush=Paint(Ink),BorderThickness=new Thickness(stroke),ToolTip=label,Padding=new Thickness(0)};
        NameFor(b,label);
        b.MouseEnter+=delegate { b.Background=Paint(hover); };
        b.MouseLeave+=delegate { b.Background=Paint(bg); };
        b.PreviewMouseLeftButtonDown+=delegate { b.Opacity=0.68; };
        b.LostMouseCapture+=delegate {b.Opacity=1;};
        b.PreviewMouseLeftButtonUp+=delegate {b.Opacity=1;};
        b.Click+=delegate {click();};return b;
    }
    static Button Square(string key,string label,Action a,string bg=Paper,double size=30){
        Button b=Btn(IconArt(key),label,a,bg,2);b.Width=b.Height=size;return b;
    }
    static Button Small(string word,string label,Action a){
        var b=Btn(Txt(word,13,Plum,true),label,a);b.Padding=new Thickness(4);return b;
    }
    static TextBox Field(string text,string label){
        var v=new TextBox{Text=text,FontSize=14.5,VerticalContentAlignment=VerticalAlignment.Center,Background=Brushes.Transparent,
            BorderThickness=new Thickness(0),Padding=new Thickness(2,0,1,1),Foreground=Paint(Ink),CaretBrush=Paint(Plum),SelectionBrush=Paint(Lilac),
            AcceptsReturn=false,AcceptsTab=false,MaxLength=500};
        NameFor(v,label);return v;
    }
    static string Clean(string t) {
        return t.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ').Trim();
    }
    static UIElement Meter(int done,int left) {
        Grid row=Cols(24,0,63);row.Height=34; row.Margin=Edges(13,2,13,2);
        At(row,0,IconArt("heart","#58445F"));
        var track=new Grid{Height=9,Background=Paint(Track)};
        var pct=done+left==0?0:(double)done/(done+left);
        var fill=new Grid();
        fill.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(pct,GridUnitType.Star)});
        fill.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-pct,GridUnitType.Star)});
        At(fill,0,new Border{Background=Paint(Accent),BorderThickness=new Thickness(0,3,0,2),
            BorderBrush=Paint(Pink)});track.Children.Add(fill);
        var ticks=new UniformGrid{Columns=12,Rows=1}; for(int i=1;i<=12;i++)ticks.Children.Add(new Border{
            BorderBrush=Paint(EdgeColor),Opacity=0.34,BorderThickness=new Thickness(0,0,i<12?1:0,0)});
        track.Children.Add(ticks);var frame=PanelBox(track,Track,EdgeColor,1);frame.VerticalAlignment=VerticalAlignment.Center;frame.Margin=Edges(9,0,0,0);
        At(row,1,frame);
        var number=Txt(done+" / "+(left+done),14,Ink,true);number.HorizontalAlignment=HorizontalAlignment.Right;
        if(left+done>99)number.FontSize=12;
        At(row,2,number);row.ToolTip="Выполнено сегодня "+done+" из "+(done+left);NameFor(row,(string)row.ToolTip);return row;
    }
}
}


