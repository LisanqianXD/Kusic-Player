using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace Kusic {
 public partial class Client {
  readonly Dictionary<string,Button> navigationButtons=new Dictionary<string,Button>();
  const int SidebarSectionCount=3;
  readonly string[] sectionOrder={"首页","资料库","我的收藏","我的歌单"};
  readonly TranslateTransform selectionPosition=new TranslateTransform();
  readonly TranslateTransform sectionMarkerPosition=new TranslateTransform();
  readonly TranslateTransform pagePosition=new TranslateTransform();
  readonly TranslateTransform listeningContentPosition=new TranslateTransform();
  readonly ScaleTransform pageScale=new ScaleTransform(1,1);
  bool selectionReady,pagePrepared,pageAnimating;
  int pageGeneration;
  int SectionIndex(string name){return Array.IndexOf(sectionOrder,name);}
  void SlidePage(int step){BeginPageMotion(step);CompletePageMotion(step,true,true);}
  void InitializeMotion(){
   Get<Border>("NavigationSelection").Visibility=Visibility.Visible;
   Get<Border>("NavigationSelection").RenderTransform=selectionPosition;
   Get<ScrollViewer>("MainScroll").RenderTransform=TransformPair(pageScale,pagePosition);Get<ScrollViewer>("MainScroll").RenderTransformOrigin=new Point(.5,.12);
   Get<StackPanel>("PageContent").RenderTransform=listeningContentPosition;
   Get<Border>("CurrentSectionMarker").RenderTransform=sectionMarkerPosition;
   Get<Grid>("SidebarNavigationArea").SizeChanged+=delegate{PositionSectionMarker(false);};
   Get<QuietScrollViewer>("SidebarPlaylistsScroll").ScrollChanged+=delegate{PositionSectionMarker(false);};
   view.Loaded+=delegate{UpdateNavigation();};
   view.SizeChanged+=delegate{if(pagePrepared||pageAnimating)StopPageMotion();};
  }
  void StyleSidebarRow(Button button,string title,string glyph,bool selected,bool ownBackground){
   button.Height=46;button.Margin=new Thickness(0,2,0,2);button.Padding=new Thickness(10,8,10,8);
   button.HorizontalContentAlignment=HorizontalAlignment.Left;
   var label=new StackPanel{Orientation=Orientation.Horizontal};
   string color=selected?AppTheme.Accent:"#68686E";
   var icon=OutlineIcon(glyph,color);
   icon.Margin=new Thickness(0,0,12,0);label.Children.Add(icon);
   var caption=Text(title,15,selected?AppTheme.Accent:"#46464C");
   caption.FontWeight=selected?FontWeights.SemiBold:FontWeights.Medium;caption.VerticalAlignment=VerticalAlignment.Center;
   label.Children.Add(caption);button.Content=label;
   button.Background=selected && ownBackground?ThemePalette.AccentSoft:Brushes.Transparent;
  }
  void UpdateNavigation(){
   UpdateSidebarPlaylistSelection();
   var host=Get<StackPanel>("Navigation");
   foreach(string s in sectionOrder.Take(SidebarSectionCount)){
    Button b;if(!navigationButtons.TryGetValue(s,out b)){
     string target=s;b=Button("",delegate{Navigate(target);});
     System.Windows.Automation.AutomationProperties.SetName(b,s);navigationButtons[s]=b;host.Children.Add(b);
    }
    StyleSidebarRow(b,s,s=="首页"?"home":s=="我的收藏"?"heart":"library",section==s && activePlaylistButton==null,false);
   }
   var indicator=Get<Border>("NavigationSelection");int index=SectionIndex(section);
   bool inSidebar=index>=0&&index<SidebarSectionCount&&activePlaylistButton==null;
   bool playlistHeadingSelected=section=="我的歌单" && homeDetail==null;
   StyleSidebarRow(Get<Button>("PlaylistsHeading"),"我的歌单","queue",playlistHeadingSelected,true);
   double from=indicator.Opacity,to=inSidebar?1:0;indicator.BeginAnimation(UIElement.OpacityProperty,null);indicator.Opacity=to;
   if(MotionSettings.Enabled&&selectionReady)indicator.BeginAnimation(UIElement.OpacityProperty,MotionSettings.To(from,to,.18,false));
   if(inSidebar){double y=2+index*50;if(selectionReady)MotionSettings.Animate(selectionPosition,TranslateTransform.YProperty,y,.40,true);else selectionPosition.Y=y;}
   selectionReady=true;
   PositionSectionMarker(true);
  }

  void PositionSectionMarker(bool animate){
   var marker=Get<Border>("CurrentSectionMarker");
   var area=Get<Grid>("SidebarNavigationArea");
   Button target=activePlaylistButton;
   QuietScrollViewer scroll=null;
   if(target!=null)scroll=Get<QuietScrollViewer>("SidebarPlaylistsScroll");
   else if(section=="我的歌单")target=Get<Button>("PlaylistsHeading");
   else navigationButtons.TryGetValue(section,out target);
   bool visible=target!=null&&target.ActualHeight>0;
   double y=0;
   if(visible){
    double center=target.TranslatePoint(new Point(0,target.ActualHeight/2),area).Y;
    y=center-marker.Height/2;
    if(scroll!=null){
     double top=scroll.TranslatePoint(new Point(),area).Y;
     visible=y>=top && y+marker.Height<=top+scroll.ActualHeight;
    }
   }
   if(!visible){marker.Visibility=Visibility.Hidden;return;}
   bool wasVisible=marker.Visibility==Visibility.Visible;
   marker.Visibility=Visibility.Visible;
   if(wasVisible && Math.Abs((double)sectionMarkerPosition.GetAnimationBaseValue(TranslateTransform.YProperty)-y)<.01)return;
   if(animate && wasVisible){
    // Match the selection pill within the upper group; ease out on longer jumps.
    bool nearby=Math.Abs(sectionMarkerPosition.Y-y)<=205;
    MotionSettings.Animate(sectionMarkerPosition,TranslateTransform.YProperty,y,nearby?.40:.34,nearby);
   }else{
    sectionMarkerPosition.BeginAnimation(TranslateTransform.YProperty,null);
    sectionMarkerPosition.Y=y;
   }
  }
  void BeginPageMotion(int direction){
   StopPageMotion();
   pagePrepared=MotionSettings.Enabled&&view.IsVisible&&Get<Border>("PageLoadingCover").Visibility!=Visibility.Visible&&Get<Grid>("NowPlaying").Visibility!=Visibility.Visible;
  }
  void CompletePageMotion(int direction,bool horizontal=false,bool contentOnly=false){
   if(Get<Border>("PageLoadingCover").Visibility==Visibility.Visible){StopPageMotion();return;}
   if(!pagePrepared)return;
   pagePrepared=false;AnimatePageArrival(direction,horizontal,contentOnly);
  }
  void AnimatePageArrival(int direction,bool horizontal,bool contentOnly=false){
   int generation=++pageGeneration;
   var target=contentOnly?(FrameworkElement)Get<StackPanel>("PageContent"):Get<ScrollViewer>("MainScroll");
   var position=contentOnly?listeningContentPosition:pagePosition;
   pageAnimating=true;
   double offset=direction*(contentOnly?48:horizontal?24:18);
   var property=horizontal?TranslateTransform.XProperty:TranslateTransform.YProperty;
   var arrival=MotionSettings.To(offset,0,contentOnly?.28:.24,false);
   arrival.Completed+=delegate{if(generation==pageGeneration)StopPageMotion();};
   position.BeginAnimation(property,arrival);
   if(!contentOnly){
    pageScale.BeginAnimation(ScaleTransform.ScaleXProperty,MotionSettings.To(.993,1,.24,false));
    pageScale.BeginAnimation(ScaleTransform.ScaleYProperty,MotionSettings.To(.993,1,.24,false));
   }
   target.BeginAnimation(UIElement.OpacityProperty,MotionSettings.To(.76,1,.16,false));
  }
  void StopPageMotion(){
   ++pageGeneration;pagePrepared=pageAnimating=false;
   Get<ScrollViewer>("MainScroll").BeginAnimation(UIElement.OpacityProperty,null);
   Get<StackPanel>("PageContent").BeginAnimation(UIElement.OpacityProperty,null);
   listeningContentPosition.BeginAnimation(TranslateTransform.XProperty,null);
   pagePosition.BeginAnimation(TranslateTransform.XProperty,null);pagePosition.BeginAnimation(TranslateTransform.YProperty,null);
   pageScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);pageScale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
  }
  static bool AncestorControl(DependencyObject value) {
   while (value != null) { if (value is ButtonBase || value is Slider || value is TextBoxBase) return true; value = value is Visual ? VisualTreeHelper.GetParent(value) : LogicalTreeHelper.GetParent(value); } return false;
  }
  static Grid ElevatedSurface(UIElement foreground,CornerRadius corners){
   var surface=new Grid();
   if(!SystemParameters.HighContrast)foreach(bool contact in new[]{false,true}){
    surface.Children.Add(new Border{CornerRadius=corners,Background=Ink("#F8F9FC"),IsHitTestVisible=false,Effect=new DropShadowEffect{
     Color=AppTheme.ShadowColor,Direction=270,
     BlurRadius=contact?AppTheme.ContactShadowBlur:AppTheme.AmbientShadowBlur,
     ShadowDepth=contact?AppTheme.ContactShadowDepth:AppTheme.AmbientShadowDepth,
     Opacity=contact?AppTheme.ContactShadowOpacity:AppTheme.AmbientShadowOpacity
    }});
   }
   surface.Children.Add(foreground);return surface;
  }
  void ApplyGlass(Border shell, double tint) {
   var foreground=shell.Child;shell.Child=null;var layers=new Grid();FrameworkElement source=Get<Grid>("ContentScene");
   bool highContrast=SystemParameters.HighContrast;
   const double bleed=16;
   var brush=new VisualBrush(source){ViewboxUnits=BrushMappingMode.Absolute,Stretch=Stretch.Fill,AutoLayoutContent=false};
   var blur=new Rectangle{Fill=brush,Margin=new Thickness(-bleed),Effect=new BlurEffect{Radius=shell.Name=="SearchIsland"?22:14,RenderingBias=RenderingBias.Performance},IsHitTestVisible=false};
   // Blur only the scene underneath, never the text or controls on the glass.
   if(!highContrast)layers.Children.Add(blur);
   var face=new Border{Background=highContrast?SystemColors.WindowBrush:Ink("#F8F9FC"),Opacity=highContrast?1:tint,IsHitTestVisible=false};
   layers.Children.Add(face);
   Action updateSample=delegate{
    if(layers.ActualWidth<=0||layers.ActualHeight<=0||source.ActualWidth<=0)return;
    Point origin=layers.TranslatePoint(new Point(-bleed,-bleed),source);
    var box=new Rect(origin.X,origin.Y,layers.ActualWidth+2*bleed,layers.ActualHeight+2*bleed);
    if(brush.Viewbox!=box)brush.Viewbox=box;
   };
   var glow=new RadialGradientBrush(Color.FromArgb(36,255,255,255),Colors.Transparent){RadiusX=.8,RadiusY=1.6};ThemePalette.BindColor(glow.GradientStops[0],GradientStop.ColorProperty,"Glow");
   layers.Children.Add(new Border{Background=glow,IsHitTestVisible=false});layers.Children.Add(foreground);
   shell.BorderThickness=new Thickness(1);
   var surface=ElevatedSurface(layers,AppTheme.InsetCorner(shell.CornerRadius,shell.BorderThickness.Left));
   shell.Child=surface;
   shell.BorderBrush=ThemePalette.Line;
   // The shadow is behind the material so text is never rasterized through a group effect.
   layers.LayoutUpdated+=delegate{
    if(layers.ActualWidth<=0||layers.ActualHeight<=0||source.ActualWidth<=0)return;
    if(!highContrast)updateSample();
    var bounds=new Rect(0,0,layers.ActualWidth,layers.ActualHeight);double radius=Math.Max(0,shell.CornerRadius.TopLeft-shell.BorderThickness.Left);
    var clip=layers.Clip as RectangleGeometry;
    if(clip==null||clip.Rect!=bounds||clip.RadiusX!=radius)layers.Clip=new RectangleGeometry(bounds,radius,radius);
   };
   shell.MouseMove+=delegate(object sender,MouseEventArgs e){var pt=e.GetPosition(layers);glow.GradientOrigin=glow.Center=new Point(pt.X/Math.Max(1,layers.ActualWidth),pt.Y/Math.Max(1,layers.ActualHeight));};
  }
 }
}
