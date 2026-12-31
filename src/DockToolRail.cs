using System;
using System.Windows;
using System.Windows.Controls;

namespace Kusic {
 public sealed class DockToolRail : Panel {
  const double ButtonGap=8;

  protected override Size MeasureOverride(Size available) {
   double width=0,height=0;
   int count=0;
   foreach(UIElement button in InternalChildren) {
    if(button.Visibility==Visibility.Collapsed)continue;
    button.Measure(new Size(available.Width,double.PositiveInfinity));
    width=Math.Max(width,button.DesiredSize.Width);
    height+=button.DesiredSize.Height;
    count++;
   }
   return new Size(width,height+Math.Max(0,count-1)*ButtonGap);
  }

  protected override Size ArrangeOverride(Size bounds) {
   double top=0;
   foreach(UIElement button in InternalChildren) {
    if(button.Visibility==Visibility.Collapsed)continue;
    var size=button.DesiredSize;
    button.Arrange(new Rect(Math.Max(0,(bounds.Width-size.Width)/2),top,size.Width,size.Height));
    top+=size.Height+ButtonGap;
   }
   return bounds;
  }
 }
}
