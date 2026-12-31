using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Kusic {
 public static class MotionSettings {
  public static bool Enabled { get { return SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast; } }
  public static DoubleAnimation To(double from,double to,double seconds,bool spring) {
   return new DoubleAnimation(from,to,TimeSpan.FromSeconds(seconds)){
    EasingFunction=spring?(IEasingFunction)new GentleSpring():new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
  }
  public static void Animate(Animatable target,DependencyProperty property,double value,double seconds,bool spring) {
   double from=(double)target.GetValue(property);target.BeginAnimation(property,null);target.SetValue(property,value);
   if(Enabled&&Math.Abs(from-value)>.0001)target.BeginAnimation(property,To(from,value,seconds,spring),HandoffBehavior.SnapshotAndReplace);
  }
 }
 public sealed class GentleSpring:EasingFunctionBase {
  protected override Freezable CreateInstanceCore(){return new GentleSpring();}
  public GentleSpring(){EasingMode=EasingMode.EaseIn;}
  protected override double EaseInCore(double t){
   if(t<=0)return 0;if(t>=1)return 1;
   const double damping=7.5,frequency=8.5;
   return 1-Math.Exp(-damping*t)*(Math.Cos(frequency*t)+(damping/frequency)*Math.Sin(frequency*t));
  }
 }
 // Animate the template visual, leaving the control's layout and hit target stable.
 public static class MotionFeedback {
  public static readonly DependencyProperty EnabledProperty=DependencyProperty.RegisterAttached("Enabled",typeof(bool),typeof(MotionFeedback),new PropertyMetadata(false,Changed));
  public static bool GetEnabled(DependencyObject d){return (bool)d.GetValue(EnabledProperty);}
  public static void SetEnabled(DependencyObject d,bool value){d.SetValue(EnabledProperty,value);}
  static void Changed(DependencyObject d,DependencyPropertyChangedEventArgs e){
   var b=d as Button;if(b==null)return;
   if((bool)e.NewValue){b.MouseEnter+=Hover;b.MouseLeave+=Hover;b.PreviewMouseLeftButtonDown+=Press;b.PreviewMouseLeftButtonUp+=Release;b.LostMouseCapture+=Hover;b.PreviewKeyDown+=KeyDown;b.PreviewKeyUp+=KeyUp;}
   else{b.MouseEnter-=Hover;b.MouseLeave-=Hover;b.PreviewMouseLeftButtonDown-=Press;b.PreviewMouseLeftButtonUp-=Release;b.LostMouseCapture-=Hover;b.PreviewKeyDown-=KeyDown;b.PreviewKeyUp-=KeyUp;}
  }
  static void Hover(object sender,MouseEventArgs e){var b=(Button)sender;Apply(b,b.IsMouseCaptureWithin&&b.IsMouseOver);}
  static void Press(object sender,MouseButtonEventArgs e){Apply((Button)sender,true);}
  static void Release(object sender,MouseButtonEventArgs e){Apply((Button)sender,false);}
  static void KeyDown(object sender,KeyEventArgs e){if(e.Key==Key.Space||e.Key==Key.Enter)Apply((Button)sender,true);}
  static void KeyUp(object sender,KeyEventArgs e){if(e.Key==Key.Space||e.Key==Key.Enter)Apply((Button)sender,false);}
  static void Apply(Button b,bool pressed){
   if(b.Template==null)return;
   var root=b.Template.FindName("MotionRoot",b)as FrameworkElement;var surface=b.Template.FindName("Interaction",b)as Border;
   var scale=root==null?null:root.RenderTransform as ScaleTransform;
   if(scale!=null&&scale.IsFrozen){scale=scale.Clone();root.RenderTransform=scale;}
   if(scale!=null){double to=pressed?(b.ActualWidth>120?.985:.94):1;MotionSettings.Animate(scale,ScaleTransform.ScaleXProperty,to,pressed?.10:.30,!pressed);MotionSettings.Animate(scale,ScaleTransform.ScaleYProperty,to,pressed?.10:.30,!pressed);}
   if(surface!=null){double from=surface.Opacity,to=b.IsMouseOver||pressed?1:0;surface.BeginAnimation(UIElement.OpacityProperty,null);surface.Opacity=to;if(MotionSettings.Enabled)surface.BeginAnimation(UIElement.OpacityProperty,MotionSettings.To(from,to,.13,false));}
  }
 }
}
