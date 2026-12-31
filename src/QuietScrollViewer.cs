using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Kusic {
 public sealed class QuietScrollViewer:ScrollViewer {
  public static readonly DependencyProperty EdgeFadeProperty=DependencyProperty.Register("EdgeFade",typeof(bool),typeof(QuietScrollViewer),new PropertyMetadata(false,EdgesChanged));
  public static readonly DependencyProperty BottomOverlayInsetProperty=DependencyProperty.Register("BottomOverlayInset",typeof(double),typeof(QuietScrollViewer),new PropertyMetadata(0.0,EdgesChanged));
  public bool EdgeFade{get{return (bool)GetValue(EdgeFadeProperty);}set{SetValue(EdgeFadeProperty,value);}}
  public double BottomOverlayInset{get{return (double)GetValue(BottomOverlayInsetProperty);}set{SetValue(BottomOverlayInsetProperty,value);}}
  static void EdgesChanged(DependencyObject d,DependencyPropertyChangedEventArgs e){((QuietScrollViewer)d).UpdateEdges();}
  ScrollContentPresenter presenter;
  LinearGradientBrush edgeMask;
  readonly DispatcherTimer idle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1000)};
  ScrollBar bar;
  double wheelTarget;bool wheelActive;
  public static readonly DependencyProperty AnimatedOffsetProperty=DependencyProperty.Register("AnimatedOffset",typeof(double),typeof(QuietScrollViewer),new PropertyMetadata(0.0,delegate(DependencyObject d,DependencyPropertyChangedEventArgs e){((QuietScrollViewer)d).ScrollToVerticalOffset((double)e.NewValue);}));
  public QuietScrollViewer(){
   ScrollChanged+=delegate(object sender,ScrollChangedEventArgs e){if(Math.Abs(e.VerticalChange)>.01)Reveal();UpdateEdges();};
   SizeChanged+=delegate{UpdateEdges();};
   idle.Tick+=delegate{if(bar!=null&&(bar.IsMouseOver||bar.IsMouseCaptureWithin))return;idle.Stop();Fade(0);};
   Unloaded+=delegate{idle.Stop();StopSmoothScroll();};
  }
  public override void OnApplyTemplate(){
   idle.Stop();if(bar!=null){bar.MouseEnter-=EnterBar;bar.MouseLeave-=LeaveBar;bar.LostMouseCapture-=ReleaseBar;}
   base.OnApplyTemplate();bar=GetTemplateChild("PART_VerticalScrollBar")as ScrollBar;
   // Track calculates its own minimum thumb size; MinHeight alone overflows its allotted track slot.
   if(bar!=null)bar.Resources[SystemParameters.VerticalScrollBarButtonHeightKey]=64.0;
   presenter=GetTemplateChild("PART_ScrollContentPresenter")as ScrollContentPresenter;edgeMask=null;UpdateEdges();
   if(bar!=null){bar.BeginAnimation(OpacityProperty,null);bar.Opacity=SystemParameters.HighContrast?1:0;bar.MouseEnter+=EnterBar;bar.MouseLeave+=LeaveBar;bar.LostMouseCapture+=ReleaseBar;}
  }
  void UpdateEdges(){
   if(bar!=null)bar.Margin=new Thickness(0,2,0,BottomOverlayInset>0?BottomOverlayInset+12:2);
   if(presenter==null)return;
   if(!EdgeFade||SystemParameters.HighContrast){presenter.OpacityMask=null;return;}
   // A short linear ramp has a visible change of slope at both ends. Sample a
   // smooth curve instead, matching zero slope with the clear/opaque regions.
   const int steps=24;const double edgeLength=56;
   if(edgeMask==null){edgeMask=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(0,0)};for(int i=0;i<2*(steps+1);i++)edgeMask.GradientStops.Add(new GradientStop(Colors.White,0));presenter.OpacityMask=edgeMask;}
   double height=Math.Max(1,ActualHeight),top=Math.Min(edgeLength,height*.25),bottom=Math.Min(Math.Max(edgeLength,BottomOverlayInset+20),height*.5);
   double strength=SmoothEdge(VerticalOffset/edgeLength);edgeMask.EndPoint=new Point(0,height);
   for(int i=0;i<=steps;i++){
    double t=i/(double)steps,eased=SmoothEdge(t);
    var upper=edgeMask.GradientStops[i];upper.Offset=top*t/height;upper.Color=EdgeAlpha(1-strength*(1-eased));
    var lower=edgeMask.GradientStops[steps+1+i];lower.Offset=(height-bottom+bottom*t)/height;lower.Color=EdgeAlpha(1-eased);
   }
  }
  static double SmoothEdge(double value){double t=Math.Max(0,Math.Min(1,value));return t*t*(3-2*t);}
  static Color EdgeAlpha(double opacity){return Color.FromArgb((byte)Math.Round(255*opacity),255,255,255);}
  void EnterBar(object sender,MouseEventArgs e){Reveal();}
  void LeaveBar(object sender,MouseEventArgs e){idle.Stop();idle.Start();}
  void ReleaseBar(object sender,MouseEventArgs e){Reveal();}
  void Reveal(){Fade(1);idle.Stop();if(!SystemParameters.HighContrast)idle.Start();}
  void Fade(double value){
   if(bar==null)return;if(SystemParameters.HighContrast)value=1;
   if(SystemParameters.ClientAreaAnimation)bar.BeginAnimation(OpacityProperty,new DoubleAnimation(value,TimeSpan.FromMilliseconds(value>0?120:220)){FillBehavior=FillBehavior.HoldEnd});
   else{bar.BeginAnimation(OpacityProperty,null);bar.Opacity=value;}
  }
  public void StopSmoothScroll(){double offset=VerticalOffset;SetValue(AnimatedOffsetProperty,offset);BeginAnimation(AnimatedOffsetProperty,null);wheelTarget=offset;wheelActive=false;}
  public void SmoothWheel(int delta){
   Reveal();if(ScrollableHeight<=0)return;
   double distance=delta/120.0*(SystemParameters.WheelScrollLines<0?ViewportHeight*.9:Math.Max(1,SystemParameters.WheelScrollLines)*32);
   double target=Math.Max(0,Math.Min(ScrollableHeight,(wheelActive?wheelTarget:VerticalOffset)-distance));
   if(!MotionSettings.Enabled||Math.Abs(delta)<120){StopSmoothScroll();ScrollToVerticalOffset(target);return;}
   double from=VerticalOffset;wheelTarget=target;wheelActive=true;
   var animation=MotionSettings.To(from,target,.24,false);SetValue(AnimatedOffsetProperty,target);
   animation.Completed+=delegate{wheelActive=false;};BeginAnimation(AnimatedOffsetProperty,animation,HandoffBehavior.SnapshotAndReplace);
  }
  protected override void OnMouseWheel(MouseWheelEventArgs e){if(!e.Handled&&VerticalScrollBarVisibility!=ScrollBarVisibility.Disabled&&ScrollableHeight>0){SmoothWheel(e.Delta);e.Handled=true;}else base.OnMouseWheel(e);}
  protected override void OnPreviewMouseDown(MouseButtonEventArgs e){StopSmoothScroll();base.OnPreviewMouseDown(e);}
  protected override void OnPreviewKeyDown(KeyEventArgs e){StopSmoothScroll();base.OnPreviewKeyDown(e);}
  protected override void OnMouseMove(MouseEventArgs e){if(e.GetPosition(this).X>=ActualWidth-22)Reveal();base.OnMouseMove(e);}
 }
 // Mouse clicks do not leave a keyboard focus frame. Tab navigation remains visible.
 public static class InputFeedback {
  public static readonly DependencyProperty KeyboardNavigationProperty=DependencyProperty.RegisterAttached("KeyboardNavigation",typeof(bool),typeof(InputFeedback),new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.Inherits));
  public static void SetKeyboardNavigation(DependencyObject obj,bool value){obj.SetValue(KeyboardNavigationProperty,value);}
  public static bool GetKeyboardNavigation(DependencyObject obj){return (bool)obj.GetValue(KeyboardNavigationProperty);}
  public static void Attach(Window window){
   window.AddHandler(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler(delegate{SetKeyboardNavigation(window,false);}),true);
   window.AddHandler(Mouse.PreviewMouseWheelEvent,new MouseWheelEventHandler(delegate{SetKeyboardNavigation(window,false);}),true);
   window.PreviewTouchDown+=delegate{SetKeyboardNavigation(window,false);};
   window.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Tab||e.Key==Key.Up||e.Key==Key.Down||e.Key==Key.Left||e.Key==Key.Right)SetKeyboardNavigation(window,true);};
  }
 }
}
