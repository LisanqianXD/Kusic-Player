using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Kusic {
 public partial class Client {
  const double DockLyricPitch=22, DockLyricTranslationHeight=18, ExpandedDockHeight=210;
  LyricSheet measuredDockLyrics;
  double measuredDockDpi,dockLyricWidth;
  double compactDockHeight,compactDockTail;
  double compactDockWidth=AppTheme.DockCardWidth,expandedDockWidth=AppTheme.DockCardWidth+110;
  double compactDockMetadata=200,expandedDockMetadata=212;
  int dockResizeGeneration;
  bool dockWidthRefreshQueued;
  void InitializePlayerDetails(){
   InitializeDockTrackLayout();
   InitializeDockLyricsToggle();
   Get<Border>("SearchIsland").MouseLeftButtonDown+=delegate{Get<TextBox>("SearchBox").Focus();};
   Get<ToggleButton>("DockLyricsViewButton").Click+=delegate{
    if(current==null)return;
    if(expansionTarget>.5)Back();else ShowNow();
   };
   Get<Button>("DockQualityButton").Click+=delegate{
    if(current!=null)Notice(localQualityDetails);
   };
  }
  void InitializeDockTrackLayout(){
   var quality=Get<Button>("DockQualityButton");
   AttachMarquee(Get<TextBlock>("CurrentTitle"),Get<Grid>("TitleViewport"));
   AttachMarquee(Get<TextBlock>("CurrentArtist"),Get<Grid>("ArtistViewport"));
   Get<Grid>("TrackIslandSlot").SizeChanged+=delegate(object sender,SizeChangedEventArgs args){if(args.WidthChanged)QueueDockWidthRefresh();};
   view.Loaded+=delegate{QueueDockWidthRefresh();};
   view.IsVisibleChanged+=delegate{QueueDockWidthRefresh();};
   if(window!=null)window.StateChanged+=delegate{QueueDockWidthRefresh();};
   if(window!=null)window.DpiChanged+=delegate{QueueDockWidthRefresh();};
   Get<PointSlider>("ProgressSlider").LostMouseCapture+=delegate{QueueDockWidthRefresh();};
   quality.SizeChanged+=delegate{QueueDockWidthRefresh();};
  }
  void QueueDockWidthRefresh(){
   if(dockWidthRefreshQueued||closing)return;
   dockWidthRefreshQueued=true;
   view.Dispatcher.BeginInvoke(new Action(delegate{
    dockWidthRefreshQueued=false;
    if(!closing&&(window==null||(window.IsVisible&&window.WindowState!=WindowState.Minimized))&&
     !motionActive&&!Get<PointSlider>("ProgressSlider").PointerDragging)RefreshDockWidth();
   }),DispatcherPriority.Loaded);
  }
  void RefreshDockWidth(){
   var slot=Get<Grid>("TrackIslandSlot");
   double slotWidth=Math.Floor(slot.ActualWidth);
   if(slotWidth<=0)return;
   double actionsWidth=Get<ColumnDefinition>("DockActionColumn").Width.Value;
   var title=Get<TextBlock>("CurrentTitle");
   var artist=Get<TextBlock>("CurrentArtist");
   var info=Get<Grid>("DockTrackInfo");
   var track=Get<Border>("TrackIsland");
   Thickness gutters=Get<Canvas>("DockLyrics").Margin;
   double captionGaps=info.ColumnDefinitions[0].Width.Value+info.ColumnDefinitions[2].Width.Value;
   double fixedCompact=track.BorderThickness.Left+track.BorderThickness.Right+captionGaps+AppTheme.DockCoverSize+gutters.Left+gutters.Right+actionsWidth;
   double lyricWidth=Math.Max(92,PreferredDockLyricWidth()+8);
   var quality=Get<Button>("DockQualityButton");
   double qualityWidth=0;
   if(quality.Visibility==Visibility.Visible){
    var font=new Typeface(quality.FontFamily,quality.FontStyle,quality.FontWeight,quality.FontStretch);
    qualityWidth=MeasurePlayerTextWidth(quality.Content as string,quality,font,quality.FontSize,VisualTreeHelper.GetDpi(quality).PixelsPerDip)
     +quality.Padding.Left+quality.Padding.Right;
   }
   double captionPreferred=Math.Max(qualityWidth,Math.Min(232,Math.Max(DockTextWidth(title,title.Text),DockTextWidth(artist,artist.Text))));
   double compactLimit=Math.Max(600,Get<Grid>("AppRoot").ActualWidth/2+actionsWidth);
   double preferredWidth=Math.Max(AppTheme.DockCardWidth,Math.Min(compactLimit,Math.Ceiling(fixedCompact+captionPreferred+lyricWidth)));
   compactDockWidth=Math.Min(slotWidth,preferredWidth);
   expandedDockWidth=Math.Min(slotWidth,preferredWidth+110);
   double coverGrowth=AppTheme.ExpandedDockCoverSize-AppTheme.DockCoverSize;
   // Budget the title against the compact width so expansion gives its space to the lyrics.
   Func<double,double> captionWidth=delegate(double width){
    double budget=Math.Max(0,width-fixedCompact);
    double available=Math.Max(Math.Max(64,qualityWidth),budget-Math.Min(lyricWidth,budget*.56));
    return Math.Min(budget,Math.Ceiling(Math.Min(available,captionPreferred)));
   };
   compactDockMetadata=captionGaps+AppTheme.DockCoverSize+captionWidth(compactDockWidth);
   expandedDockMetadata=captionGaps+AppTheme.ExpandedDockCoverSize+captionWidth(Math.Min(expandedDockWidth-coverGrowth,preferredWidth));
   ApplyDockFrame(Get<Border>("TransportGlass").Height);
  }
  double PreferredDockLyricWidth(){
   var font=Get<TextBlock>("DockLyricCurrent");
   double dpi=VisualTreeHelper.GetDpi(font).PixelsPerDip;
   var timed=current!=null&&current.Id==loadedLyricTrackId&&lyrics.Lines.Count>0?lyrics:null;
   if(ReferenceEquals(measuredDockLyrics,timed)&&measuredDockDpi==dpi)return dockLyricWidth;
   measuredDockLyrics=timed;measuredDockDpi=dpi;
   var lines=timed!=null?timed.Lines.SelectMany(line=>dockTranslationActive?
      new[]{line.OriginalText,line.Translation}:new[]{line.OriginalText})
     .Where(text=>!string.IsNullOrWhiteSpace(text)).Select(SingleLineLyric).ToArray():
     new[]{"暂无歌词"};
   int count=Math.Min(256,lines.Length);
   if(count==0)return dockLyricWidth=0;
   var widths=new double[count];
   var type=new Typeface(font.FontFamily,font.FontStyle,font.FontWeight,font.FontStretch);
   double compactFontSize=Get<TextBlock>("DockLyricNext").FontSize;
   for(int i=0;i<count;i++)widths[i]=MeasurePlayerTextWidth(lines[(int)((long)i*lines.Length/count)],font,type,compactFontSize,dpi);
   Array.Sort(widths);
   // A song keeps one width during playback, with isolated longer lines using the existing ellipsis.
   return dockLyricWidth=widths[(int)Math.Ceiling(count*.90)-1];
  }
  static double DockTextWidth(TextBlock label,string value){
   var type=new Typeface(label.FontFamily,label.FontStyle,label.FontWeight,label.FontStretch);
   return MeasurePlayerTextWidth(value,label,type,label.FontSize,VisualTreeHelper.GetDpi(label).PixelsPerDip);
  }
  static double MeasurePlayerTextWidth(string text,FrameworkElement label,Typeface type,double size,double dpi){
   return new FormattedText(text??"",CultureInfo.CurrentUICulture,label.FlowDirection,type,size,ThemePalette.Primary,dpi).WidthIncludingTrailingWhitespace;
  }
  double DockExpansionProgress(double height){
   return Math.Max(0,Math.Min(1,(height-compactDockHeight)/(ExpandedDockHeight-compactDockHeight)));
  }
  static double DockInterpolate(double from,double to,double progress){return from+(to-from)*progress;}
  void ApplyDockFrame(double height){
   // The animated height drives all sizing before layout. Each frame shares one progress value.
   double progress=DockExpansionProgress(height);
   Get<Border>("TrackIsland").Width=DockInterpolate(compactDockWidth,expandedDockWidth,progress);
   var cover=Get<Grid>("DockCoverTile");
   cover.Width=cover.Height=DockInterpolate(AppTheme.DockCoverSize,AppTheme.ExpandedDockCoverSize,progress);
   Get<ColumnDefinition>("DockMetadataColumn").Width=new GridLength(DockInterpolate(compactDockMetadata,expandedDockMetadata,progress));
   Get<QuietScrollViewer>("MainScroll").BottomOverlayInset=height;
   Get<Border>("DockInputGuard").Height=height+20;
   Get<Border>("NoticePanel").Margin=new Thickness(24,0,24,height+40);
   Get<Border>("ContentTail").Height=compactDockTail+height-compactDockHeight;
   UpdateDockLyricViewport(progress);
  }
  void UpdateDockLyricViewport(double progress){
   var rows=Get<Grid>("DockLyricRows");
   var viewport=Get<Canvas>("DockLyrics");
   var translation=Get<TextBlock>("DockLyricTranslation");
   bool hasTranslation=translation.Text.Length>0;
   // Keep the current translation in its own slot throughout the transition.
   double translationHeight=dockTranslationActive?DockLyricTranslationHeight*(hasTranslation?1:progress):0;
   rows.RowDefinitions[2].Height=new GridLength(DockLyricPitch+translationHeight);
   rows.Height=5*DockLyricPitch+translationHeight;
   double compactHeight=2*DockLyricPitch;
   double viewportHeight=viewport.Height=DockInterpolate(compactHeight,rows.Height,progress);
   double top=-2*DockLyricPitch*(1-progress);
   Canvas.SetTop(rows,top);
   double normalFont=Get<TextBlock>("DockLyricNext").FontSize;
   Get<TextBlock>("DockLyricCurrent").FontSize=Get<TextBlock>("DockLyricPrevious").FontSize=normalFont+2*progress;
   translation.FontSize=normalFont-progress;
   // Fade context in when its line has room, so the viewport never exposes thin slices of glyphs.
   Get<TextBlock>("DockLyricFirst").Opacity=.84*DockLineReveal(top,viewportHeight);
   Get<TextBlock>("DockLyricEarlier").Opacity=DockLineReveal(top+DockLyricPitch,viewportHeight);
   Get<TextBlock>("DockLyricLater").Opacity=.84*DockLineReveal(top+4*DockLyricPitch+translationHeight,viewportHeight);
   Get<Grid>("DockLyricNextSlot").Opacity=hasTranslation?DockLineReveal(top+3*DockLyricPitch+translationHeight,viewportHeight):1;
  }
  static double DockLineReveal(double top,double viewportHeight){
   double visible=Math.Max(0,Math.Min(top+DockLyricPitch,viewportHeight)-Math.Max(0,top));
   double reveal=Math.Max(0,Math.Min(1,(visible/DockLyricPitch-.78)/.22));
   return reveal*reveal*(3-2*reveal);
  }
  void InitializeDockLyricsToggle(){
   var dock=Get<Border>("TransportGlass");
   var toggle=Get<ToggleButton>("DockLyricsToggle");
   var viewport=Get<Canvas>("DockLyrics");
   EventHandler updateArc=delegate{
    var arc=toggle.Template.FindName("LyricCornerArc",toggle) as FrameworkElement;
    var scale=arc==null?null:arc.RenderTransform as ScaleTransform;
    if(scale==null)return;
    if(scale.IsFrozen){scale=scale.Clone();arc.RenderTransform=scale;}
    double target=toggle.IsPressed?.94:toggle.IsMouseOver?1.18:1;
    double duration=toggle.IsPressed?.09:.12;
    MotionSettings.Animate(scale,ScaleTransform.ScaleXProperty,target,duration,false);
    MotionSettings.Animate(scale,ScaleTransform.ScaleYProperty,target,duration,false);
   };
   // Scale the drawing alone so the hit area follows the card corner throughout the resize.
   DependencyPropertyDescriptor.FromProperty(UIElement.IsMouseOverProperty,typeof(ToggleButton)).AddValueChanged(toggle,updateArc);
   DependencyPropertyDescriptor.FromProperty(ButtonBase.IsPressedProperty,typeof(ToggleButton)).AddValueChanged(toggle,updateArc);
   var rows=Get<Grid>("DockLyricRows");
   rows.RenderTransform=dockLyricSlide;
   outgoingDockLyric=new TextBlock{Style=(Style)rows.Resources[typeof(TextBlock)],Opacity=0};
   var outgoingRow=new Grid{Height=DockLyricPitch,RenderTransform=outgoingDockLyricSlide};
   outgoingRow.SetBinding(FrameworkElement.WidthProperty,new Binding("ActualWidth"){Source=viewport});
   outgoingRow.Children.Add(outgoingDockLyric);
   viewport.Children.Insert(0,outgoingRow);
   foreach(string name in new[]{"ProgressSlider","LargeProgress"})
    Get<PointSlider>(name).ValueChanged+=delegate{if(!updating)dockLyricSeek=true;};
   compactDockHeight=dock.Height;
   compactDockTail=Get<Border>("ContentTail").Height;
   DependencyPropertyDescriptor.FromProperty(FrameworkElement.HeightProperty,typeof(Border)).AddValueChanged(dock,delegate{ApplyDockFrame(dock.Height);});
   RoutedEventHandler toggleLyrics=delegate {
    bool expanded=toggle.IsChecked==true;
    string label=expanded?"收起歌词":"展开歌词";
    toggle.ToolTip=label;
    AutomationProperties.SetName(toggle,label);
    SetDockHeight(dock,expanded?ExpandedDockHeight:compactDockHeight,true);
   };
   toggle.Checked+=toggleLyrics;
   toggle.Unchecked+=toggleLyrics;
  }
  void SetDockHeight(Border dock,double target,bool animate){
   int generation=++dockResizeGeneration;
   double from=dock.Height;
   if(!animate||!MotionSettings.Enabled||Math.Abs(from-target)<=.1){
    dock.Height=target;
    dock.BeginAnimation(FrameworkElement.HeightProperty,null);
    return;
   }
   double distance=Math.Abs(from-target)/(ExpandedDockHeight-compactDockHeight);
   // Until the replacement clock ticks, layout still reads the height currently on screen.
   dock.Height=from;
   var animation=new DoubleAnimation(from,target,TimeSpan.FromSeconds(.28*Math.Max(.36,distance))){
    EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.HoldEnd};
   animation.Completed+=delegate{
    if(generation!=dockResizeGeneration)return;
    dock.Height=target;
    dock.BeginAnimation(FrameworkElement.HeightProperty,null);
   };
   dock.BeginAnimation(FrameworkElement.HeightProperty,animation,HandoffBehavior.SnapshotAndReplace);
  }
  static void AttachMarquee(TextBlock text,FrameworkElement viewport,bool trackTextChanges=true){
   var shift=new TranslateTransform();text.RenderTransform=shift;AnimationClock clock=null;
   Action refresh=delegate{
    shift.BeginAnimation(TranslateTransform.XProperty,null);shift.X=0;clock=null;
    double width=viewport.ActualWidth;
    if(width<1)return;
    var measured=new FormattedText(text.Text??"",CultureInfo.CurrentUICulture,text.FlowDirection,new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch),text.FontSize,text.Foreground,VisualTreeHelper.GetDpi(text).PixelsPerDip);
    double natural=Math.Ceiling(measured.WidthIncludingTrailingWhitespace),distance=Math.Max(0,natural-width);
    text.Width=MotionSettings.Enabled?Math.Max(width,natural):width;
    if(distance<3||!MotionSettings.Enabled||!text.IsVisible)return;
    double travel=Math.Max(3,distance/24),wait=1.8;
    var animation=new DoubleAnimationUsingKeyFrames{RepeatBehavior=RepeatBehavior.Forever};
    animation.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)));
    animation.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(wait))));
    animation.KeyFrames.Add(new EasingDoubleKeyFrame(-distance,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(wait+travel))){EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
    animation.KeyFrames.Add(new LinearDoubleKeyFrame(-distance,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(wait*2+travel))));
    animation.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(wait*2+travel*2))){EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
    clock=animation.CreateClock();shift.ApplyAnimationClock(TranslateTransform.XProperty,clock);
   };
   if(trackTextChanges)DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty,typeof(TextBlock)).AddValueChanged(text,delegate{refresh();});
   viewport.SizeChanged+=delegate{refresh();};text.IsVisibleChanged+=delegate{refresh();};
   viewport.MouseEnter+=delegate{if(clock!=null)clock.Controller.Pause();};viewport.MouseLeave+=delegate{if(clock!=null)clock.Controller.Resume();};
   text.Unloaded+=delegate{shift.BeginAnimation(TranslateTransform.XProperty,null);clock=null;};
  }
 }
}
