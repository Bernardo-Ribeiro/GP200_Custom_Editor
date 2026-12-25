using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace Gp200.Replica;
/// <summary>Presentation-only rotary Slider; existing value and live-edit handlers are reused.</summary>
public sealed class RotaryKnob:RangeBase
{
    public double TickFrequency {get;set;}=1;
    internal int? PeqWord {get;init;}
    public bool IsSnapToTickEnabled {get;set;}=true;
    Point origin;double initial;bool dragging;
    static readonly Brush Ring=new SolidColorBrush(Color.FromRgb(64,74,88)),Accent=new SolidColorBrush(Color.FromRgb(46,136,236));
    public RotaryKnob()
    {
        Width=64;Height=64;Focusable=true;Cursor=Cursors.SizeNS;Template=new ControlTemplate(typeof(RotaryKnob)){VisualTree=new FrameworkElementFactory(typeof(Border))};
        ValueChanged+=(_,_)=>InvalidateVisual();IsEnabledChanged+=(_,_)=>InvalidateVisual();
    }
    internal double Constrain(double value)
    {
        if(IsSnapToTickEnabled&&TickFrequency>0){
            double start=PeqWord.HasValue?(dragging?initial:Value):Minimum;
            value=start+Math.Round((value-start)/TickFrequency)*TickFrequency;
        }
        return Math.Clamp(value,Minimum,Maximum);
    }
    internal void BeginDrag(Point point){origin=point;initial=Value;dragging=true;}
    internal void DragTo(Point point)
    {
        if(dragging&&PeqWord is int word){
            int d=(int)(origin.Y-point.Y+(point.X-origin.X)*.25);
            if(d!=0){Value=Catalog.PeqStep(word,Value,d);origin=point;}
            return;
        }
        if(dragging)Value=Constrain(initial+(origin.Y-point.Y+(point.X-origin.X)*.25)*(Maximum-Minimum)/180);
    }
    internal void EndDrag()=>dragging=false;
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){Focus();BeginDrag(e.GetPosition(this));if(!CaptureMouse())EndDrag();e.Handled=true;}
    protected override void OnMouseMove(MouseEventArgs e){if(!dragging)return;DragTo(e.GetPosition(this));e.Handled=true;}
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){EndDrag();ReleaseMouseCapture();e.Handled=true;}
    protected override void OnLostMouseCapture(MouseEventArgs e){dragging=false;base.OnLostMouseCapture(e);}
    protected override void OnMouseWheel(MouseWheelEventArgs e){Value=PeqWord is int word?Catalog.PeqStep(word,Value,Math.Abs(e.Delta)<120?Math.Sign(e.Delta):e.Delta/120):Constrain(Value+Math.Sign(e.Delta)*(TickFrequency>0?TickFrequency:1));e.Handled=true;}
    protected override void OnKeyDown(KeyEventArgs e)
    {
        double step=TickFrequency>0?TickFrequency:1;
        if(e.Key==Key.Home)Value=Minimum;else if(e.Key==Key.End)Value=Maximum;
        else if(e.Key is Key.Up or Key.Right)Value=Constrain(Value+step);else if(e.Key is Key.Down or Key.Left)Value=Constrain(Value-step);else{base.OnKeyDown(e);return;}e.Handled=true;
    }
    protected override void OnRender(DrawingContext dc)
    {
        var center=new Point(ActualWidth/2,ActualHeight/2);double r=Math.Min(ActualWidth,ActualHeight)*.37;
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        // Subtle hardware scale ticks around the knob
        for(int i=0;i<=10;i++){double a=(135+i*27)*Math.PI/180;var tickBrush=i is 0 or 5 or 10?new SolidColorBrush(Color.FromRgb(145,160,178)):new SolidColorBrush(Color.FromRgb(78,90,106));dc.DrawLine(new Pen(tickBrush,i is 0 or 5 or 10?1.6:1.0),At(r+5,a),At(r+9,a));}
        // Cast shadow angled slightly down-right like physical knobs under overhead light
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(145,6,9,13)),null,new Point(center.X+1.5,center.Y+3.5),r+2.5,r+2.5);
        // Outer dark skirt / metallic bezel
        var skirt=new LinearGradientBrush(Color.FromRgb(76,84,96),Color.FromRgb(16,20,26),new Point(0.15,0),new Point(0.85,1));
        dc.DrawEllipse(skirt,new Pen(new SolidColorBrush(Color.FromRgb(12,15,20)),1.1),center,r,r);
        // Inner glossy cylindrical cap with bevel highlight
        var cap=new LinearGradientBrush(Color.FromRgb(58,64,73),Color.FromRgb(18,22,28),new Point(0.2,0.1),new Point(0.8,0.9));
        dc.DrawEllipse(cap,new Pen(new SolidColorBrush(Color.FromRgb(82,92,106)),0.8),center,r*0.76,r*0.76);
        // Subtle active blue value arc hugging outer bevel
        double fraction=Maximum>Minimum?Math.Clamp((Value-Minimum)/(Maximum-Minimum),0,1):0;
        var arc=new StreamGeometry();using(var context=arc.Open()){context.BeginFigure(At(r+2.5,135*Math.PI/180),false,false);context.ArcTo(At(r+2.5,(135+fraction*270)*Math.PI/180),new Size(r+2.5,r+2.5),0,fraction*270>180,SweepDirection.Clockwise,true,false);}
        if(fraction>0)dc.DrawGeometry(null,new Pen(IsEnabled?Accent:Ring,1.9),arc);
        // Crisp indicator pointer line on the knob face
        double angle=(135+fraction*270)*Math.PI/180;
        var pointerBrush=IsEnabled?new SolidColorBrush(Color.FromRgb(235,242,250)):new SolidColorBrush(Color.FromRgb(110,120,132));
        dc.DrawLine(new Pen(pointerBrush,2.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},At(r*.24,angle),At(r*.72,angle));
        if(IsKeyboardFocused)dc.DrawEllipse(null,new Pen(Accent,1.2),center,r+11,r+11);
        Point At(double radius,double angle)=>new(center.X+Math.Cos(angle)*radius,center.Y+Math.Sin(angle)*radius);
    }
}
