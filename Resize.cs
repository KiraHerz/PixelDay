using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace PixelDay {
internal partial class Widget {
    StackPanel contentStack;
    bool sizing;
    static readonly ControlTemplate HitArea=HitTemplate();
    static ControlTemplate HitTemplate(){
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        return new ControlTemplate(typeof(Thumb)){VisualTree=border};
    }
    void ResetSize(bool resetWidth) {
        data.WindowHeight=0;if(resetWidth)data.WindowWidth=344;
        showMenu=false;Redraw();Save();
    }
    static double Clamp(double x,double min,double max){return Math.Max(min,Math.Min(max,x));}
    void ResizeContent(){
        Rect available=SystemParameters.WorkArea;
        double w=data.Folded?188:Math.Round(Clamp(data.WindowWidth,254,Math.Min(760,available.Width)));
        double zoom=data.Folded?1:Math.Min(1.25,(w-16)/328);
        double inner=(w-16)/zoom;
        double cap=available.Height-16;
        // The title and controls need a little more room with large display scaling.
        if(view==null&&!data.Folded)zoom=Math.Min(zoom,cap/445);
        if(zoom<=0)zoom=1;
        inner=(w-16)/zoom;
        contentStack.Width=inner;
        contentStack.LayoutTransform=zoom==1?Transform.Identity:new ScaleTransform(zoom,zoom);
        Size max=new Size(w-16,double.PositiveInfinity);
        if(view!=null){
            view.Height=double.NaN;
            view.MaxHeight=Math.Min(292,Math.Max(75,cap/zoom-245));
        }
        contentStack.Measure(max);
        double size=contentStack.DesiredSize.Height;
        if(view!=null&&data.WindowHeight>0) {
            double fixedPart=size/zoom-view.DesiredSize.Height;
            double wish=Clamp(data.WindowHeight,Math.Ceiling(16+(fixedPart+42)*zoom),available.Height);
            view.MaxHeight=double.PositiveInfinity;
            view.Height=Math.Max(42,(wish-16)/zoom-fixedPart);
            contentStack.Measure(max);
            size=wish-16;
        }
        targetHeight=Math.Ceiling(16+size);
        Width=w;Height=targetHeight;
    }
    void BuildFrame(StackPanel stack) {
        contentStack=stack;
        var interior=Step(stack,Shell,3,1);
        var bevel=new Stepped(2){Child=interior,Background=Paint(Shell),BorderThickness=new Thickness(2,2,0,0),BorderBrush=Paint(High),Padding=new Thickness(0,0,2,2)};
        var rim=Step(bevel,DarkRim,1,2);
        var outer=Step(rim,Rim,2,3);outer.ClipToBounds=true;
        var root=new Grid{Background=Brushes.Transparent,ClipToBounds=true};
        root.Children.Add(outer);
        if(!data.Folded&&view!=null){
            var grip=new Canvas{Width=12,Height=12,HorizontalAlignment=HorizontalAlignment.Right,
                VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,7,7),IsHitTestVisible=false};
            for(int y=0;y<3;y++)for(int x=2-y;x<3;x++)
                Put(grip,new Border{Width=2,Height=2,Background=Paint(Plum)},1+4*x,1+4*y);
            root.Children.Add(grip);
            Edge(root,-1,0);Edge(root,1,0);Edge(root,0,-1);Edge(root,0,1);
            Edge(root,-1,-1);Edge(root,1,-1);Edge(root,-1,1);Edge(root,1,1);
        }
        Content=root;
    }
    Point ScreenPoint(){
        Point physical=PointToScreen(Mouse.GetPosition(this));
        var display=PresentationSource.FromVisual(this);
        return display.CompositionTarget.TransformFromDevice.Transform(physical);
    }
    void ResizeBy(int x,int y,double dx,double dy,double w,double h,double l,double t){
        if(x!=0)data.WindowWidth=Math.Round(Clamp(w+x*dx,254,Math.Min(760,SystemParameters.WorkArea.Width)));
        if(y!=0)data.WindowHeight=Math.Round(Clamp(h+y*dy,120,SystemParameters.WorkArea.Height));
        ResizeContent();
        if(x<0)Left=l+w-Width;
        if(y<0)Top=t+h-targetHeight;
        Fit();
    }
    void FinishSize(){
        sizing=false;
        if(data.WindowHeight>0)data.WindowHeight=targetHeight;
        Save();
    }
    void Edge(Grid root,int x,int y){
        bool corner=x!=0&&y!=0;
        var handle=new Thumb{
            Width=x==0?double.NaN:corner?15:6,Height=y==0?double.NaN:corner?15:6,
            HorizontalAlignment=x<0?HorizontalAlignment.Left:x>0?HorizontalAlignment.Right:HorizontalAlignment.Stretch,
            VerticalAlignment=y<0?VerticalAlignment.Top:y>0?VerticalAlignment.Bottom:VerticalAlignment.Stretch,
            Cursor=x==0?Cursors.SizeNS:y==0?Cursors.SizeWE:x==y?Cursors.SizeNWSE:Cursors.SizeNESW,
            Focusable=false,Template=HitArea
        };
        NameFor(handle,"Изменить размер окна");
        if(x==1&&y==1)handle.ToolTip="Потяните за угол, чтобы изменить размер";
        Point start=new Point();double w=0,h=0,l=0,t=0;
        handle.DragStarted+=delegate{
            sizing=true;BeginAnimation(HeightProperty,null);
            start=ScreenPoint();w=Width;h=Height;l=Left;t=Top;
        };
        handle.DragDelta+=delegate{
            if(!sizing)return;
            var diff=ScreenPoint()-start;
            ResizeBy(x,y,diff.X,diff.Y,w,h,l,t);
        };
        handle.DragCompleted+=delegate{FinishSize();};
        root.Children.Add(handle);
    }
}
}

