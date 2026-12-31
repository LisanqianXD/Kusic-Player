using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
namespace Kusic {
 public sealed class PointSlider:Slider {
  public bool PointerDragging{get;private set;}
  public event EventHandler PointerStarted;
  public event EventHandler PointerCommitted;
  public event EventHandler PointerCanceled;
  public PointSlider(){IsMoveToPointEnabled=false;AddHandler(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler(Down),true);AddHandler(Mouse.PreviewMouseMoveEvent,new MouseEventHandler(Move),true);AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler(Up),true);}
  public double ValueAt(Point point){var track=GetTemplateChild("PART_Track")as System.Windows.Controls.Primitives.Track;if(track==null||track.ActualWidth<1)return Value;var local=TranslatePoint(point,track);double thumb=track.Thumb==null?12:track.Thumb.ActualWidth;double ratio=(local.X-thumb*.5)/Math.Max(1,track.ActualWidth-thumb);if(FlowDirection==FlowDirection.RightToLeft)ratio=1-ratio;return Minimum+Math.Max(0,Math.Min(1,ratio))*(Maximum-Minimum);}
  public void SetFromPosition(Point point){double value=ValueAt(point);if(!double.IsNaN(value))SetCurrentValue(ValueProperty,value);}
  void Down(object sender,MouseButtonEventArgs e){
   if(e.ChangedButton!=MouseButton.Left||!IsEnabled)return;
   Focus();
   if(!CaptureMouse())return;
   PointerDragging=true;
   if(PointerStarted!=null)PointerStarted(this,EventArgs.Empty);
   SetFromPosition(e.GetPosition(this));
   e.Handled=true;
  }
  void Move(object sender,MouseEventArgs e){if(PointerDragging&&e.LeftButton==MouseButtonState.Pressed){SetFromPosition(e.GetPosition(this));e.Handled=true;}}
  void Up(object sender,MouseButtonEventArgs e){if(e.ChangedButton!=MouseButton.Left||!PointerDragging)return;SetFromPosition(e.GetPosition(this));PointerDragging=false;ReleaseMouseCapture();if(PointerCommitted!=null)PointerCommitted(this,EventArgs.Empty);e.Handled=true;}
  protected override void OnLostMouseCapture(MouseEventArgs e){
   bool canceled=PointerDragging;
   PointerDragging=false;
   base.OnLostMouseCapture(e);
   if(canceled&&PointerCanceled!=null)PointerCanceled(this,EventArgs.Empty);
  }
  protected override void OnPreviewMouseWheel(MouseWheelEventArgs e){if(Name=="VolumeSlider"||Name=="InlineVolumeSlider"||Name=="LargeVolume"){Value=Math.Max(Minimum,Math.Min(Maximum,Value+Math.Sign(e.Delta)*.02));if(PointerCommitted!=null)PointerCommitted(this,EventArgs.Empty);e.Handled=true;}base.OnPreviewMouseWheel(e);}
 }
}
