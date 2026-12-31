using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace Kusic {
    public partial class Client {
  double expansion, expansionVelocity, expansionTarget;
        bool motionActive;
  readonly Stopwatch motionClock = new Stopwatch();
  double motionLast;
  FrameworkElement floatingCover;
  readonly TranslateTransform playerPosition=new TranslateTransform(),detailsPosition=new TranslateTransform(),controlsPosition=new TranslateTransform();
  readonly ScaleTransform playerScale=new ScaleTransform(1,1);

  ScaleTransform coverScale;TranslateTransform coverPosition;
  Point coverFrom,coverTo;double coverFromSize=64,coverToSize=360,coverFromCorner=6,coverToCorner=16;
  Rect playerFrom,playerTo;
  readonly RectangleGeometry playerClip=new RectangleGeometry();
  readonly RectangleGeometry floatingCoverClip=new RectangleGeometry(new Rect(0,0,360,360));
  string floatingCoverKey;
  TimeSpan lastPlayerFrame=TimeSpan.MinValue;
  static TransformGroup TransformPair(ScaleTransform scale,TranslateTransform position){var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(position);return group;}
        void InitializePlaybackTransition(){
   var playerTransform=TransformPair(playerScale,playerPosition);
   Get<Grid>("NowPlaying").RenderTransform=playerTransform;Get<Grid>("NowPlaying").Clip=playerClip;
   Get<Border>("LargeArt").Clip=new RectangleGeometry(new Rect(0,0,360,360),AppTheme.PanelRadius,AppTheme.PanelRadius);
   Get<System.Windows.Shapes.Rectangle>("PlayerShadow").RenderTransform=playerTransform;
   Get<Grid>("PlayerDetails").RenderTransform=detailsPosition;Get<StackPanel>("PlayerControls").RenderTransform=controlsPosition;
   // Retain the glyph cache across toggles; only its opacity/transform changes.
   Get<Grid>("PlayerDetails").CacheMode=new BitmapCache{SnapsToDevicePixels=true};
            Get<Button>("ArtButton").ClickMode=ClickMode.Press;
   Get<Button>("LargeArtButton").ClickMode=ClickMode.Press;
   Get<Button>("LargeArtButton").GotKeyboardFocus+=delegate{UpdateMovingCoverFocus();};
   Get<Button>("LargeArtButton").LostKeyboardFocus+=delegate{UpdateMovingCoverFocus();};
            Get<Grid>("NowPlaying").SizeChanged+=delegate {
                if(Get<Grid>("NowPlaying").Visibility==Visibility.Visible){
                    MeasurePlayerTransition();
                    ApplyExpansion(expansion);
                }
            };
        }
  void MeasurePlayerTransition(){
   var rootVisual=Get<Grid>("AppRoot");var pane=Get<Grid>("NowPlaying");var island=Get<Border>("TrackIsland");
   if(pane.ActualWidth<1||pane.ActualHeight<1||island.ActualWidth<1||island.ActualHeight<1)return;
   // Read the layout offset, excluding our current scale/translation. This stays
   // correct when reversing midway or remeasuring after maximize/DPI changes.
   var offset=VisualTreeHelper.GetOffset(pane);
   playerTo=new Rect(offset.X,offset.Y,pane.ActualWidth,pane.ActualHeight);
   playerFrom=island.TransformToAncestor(rootVisual).TransformBounds(new Rect(0,0,island.ActualWidth,island.ActualHeight));
   playerClip.Rect=new Rect(0,0,pane.ActualWidth,pane.ActualHeight);
   var source=Get<Border>("DockCoverArt");var target=Get<Border>("LargeArt");
   if(source.ActualWidth<=0||target.ActualWidth<=0)return;
   Rect from=source.TransformToAncestor(rootVisual).TransformBounds(new Rect(0,0,source.ActualWidth,source.ActualHeight));
   Rect to=target.TransformToAncestor(pane).TransformBounds(new Rect(0,0,target.ActualWidth,target.ActualHeight));
   coverFrom=from.TopLeft;coverFromSize=from.Width;coverTo=new Point(playerTo.X+to.X,playerTo.Y+to.Y);coverToSize=to.Width;
   coverFromCorner=AppTheme.ArtworkRadius(AppTheme.DockCoverSize)*coverFromSize/AppTheme.DockCoverSize;coverToCorner=AppTheme.ArtworkRadius(360)*coverToSize/360;
  }
  void UpdateMovingCoverFocus(){
   var cover=floatingCover as Button;if(cover==null)return;
            bool focused=Get<Button>("LargeArtButton").IsKeyboardFocusWithin;
   cover.BorderThickness=new Thickness(focused?2:0);
  }
  static double PlayerPhase(double progress,double start,double end){
   double value=Math.Max(0,Math.Min(1,(progress-start)/(end-start)));return value*value*(3-2*value);
  }
  void ApplyPlayerMotion(double value){
   expansion=value;double p=Math.Max(0,Math.Min(1,value));var pane=Get<Grid>("NowPlaying");
   if(playerTo.Width<1||playerTo.Height<1)MeasurePlayerTransition();if(playerTo.Width<1||playerTo.Height<1)return;
   // Reveal the actual dock before the collapse completes. Its live layout,
   // border and glass stay in place; there is no surrogate to swap at the end.
   double expandedFace=PlayerPhase(p,.04,.28);
   pane.Opacity=expandedFace;
   double width=playerFrom.Width+(playerTo.Width-playerFrom.Width)*p,height=playerFrom.Height+(playerTo.Height-playerFrom.Height)*p;
   playerScale.ScaleX=width/playerTo.Width;playerScale.ScaleY=height/playerTo.Height;
   playerPosition.X=playerFrom.X+(playerTo.X-playerFrom.X)*p-playerTo.X;
   playerPosition.Y=playerFrom.Y+(playerTo.Y-playerFrom.Y)*p-playerTo.Y;
   // Compensate for the two scale axes so corners stay round, not elliptical.
   playerClip.RadiusX=AppTheme.PanelRadius/playerScale.ScaleX;playerClip.RadiusY=AppTheme.PanelRadius/playerScale.ScaleY;
   var shadow=Get<System.Windows.Shapes.Rectangle>("PlayerShadow");shadow.RadiusX=playerClip.RadiusX;shadow.RadiusY=playerClip.RadiusY;
   if(floatingCover!=null&&coverScale!=null){
    double size=coverFromSize+(coverToSize-coverFromSize)*p,scale=Math.Max(.001,size/360);
    coverScale.ScaleX=coverScale.ScaleY=scale;coverPosition.X=coverFrom.X+(coverTo.X-coverFrom.X)*p;coverPosition.Y=coverFrom.Y+(coverTo.Y-coverFrom.Y)*p;
    floatingCoverClip.RadiusX=floatingCoverClip.RadiusY=(coverFromCorner+(coverToCorner-coverFromCorner)*p)/scale;
   }
   Get<Border>("TrackIsland").Opacity=1;Get<Border>("TransportGlass").Opacity=1-expandedFace;
   double fade=PlayerPhase(p,.40,.94);Get<Grid>("PlayerHeader").Opacity=fade;
   Get<Grid>("PlayerDetails").Opacity=fade;Get<StackPanel>("PlayerControls").Opacity=fade;detailsPosition.Y=14*(1-p);controlsPosition.Y=8*(1-p);
            Get<Grid>("PlayerLyricsFooter").Opacity=fade;
  }
  void CreateFloatingCover() {
   if(floatingCover==null){
    coverScale=new ScaleTransform();coverPosition=new TranslateTransform();
    var cover=new Button{Style=(Style)view.FindResource("MovingCoverButton"),Width=360,Height=360,Clip=floatingCoverClip,RenderTransform=TransformPair(coverScale,coverPosition),Visibility=Visibility.Hidden,Focusable=false,IsTabStop=false};
    cover.Click+=delegate{UpdateMovingCoverFocus();if(expansionTarget>.5)Back();else ShowNow();};
    System.Windows.Automation.AutomationProperties.SetName(cover,"展开或收起播放页");
    floatingCover=cover;Get<Canvas>("CoverLayer").Children.Add(cover);
    RenderOptions.SetBitmapScalingMode(cover,BitmapScalingMode.HighQuality);
   }
            string key=renderedArtKey;
   if(floatingCoverKey==key)return;floatingCoverKey=key;
   var artwork=TrackArtwork(current,360,900);var rounded=artwork as Border;if(rounded!=null){rounded.CornerRadius=new CornerRadius(0);rounded.Clip=null;}
   ((Button)floatingCover).Content=artwork;
  }
  void StopMotion(){if(motionActive)CompositionTarget.Rendering-=MotionFrame;motionActive=false;}
  void AnimateExpansion(double target){
   if(target==0&&Get<Grid>("NowPlaying").Visibility!=Visibility.Visible)return;
   if(motionActive&&expansionTarget==target)return;
            var dock=Get<Border>("TransportGlass");
            var pane=Get<Grid>("NowPlaying");
            if(target==0){CloseLyricsTools();dock.Visibility=Visibility.Visible;}
            else {
                if(current==null)return;
                if(pane.Visibility!=Visibility.Visible){
                    pane.Visibility=Visibility.Visible;
                    pane.Opacity=0;
                    pane.UpdateLayout();
                }
                Get<StackPanel>("MainContent").IsHitTestVisible=false;
                dock.IsHitTestVisible=false;
            }
            Get<ToggleButton>("DockLyricsViewButton").IsChecked=target!=0;
   // Advance the old motion to the click timestamp, then retarget in place.
   // The new direction takes effect immediately rather than coasting toward
   // the old endpoint or rebuilding the transition visual tree.
   if(motionActive){double now=motionClock.Elapsed.TotalSeconds;StepSpring(ref expansion,ref expansionVelocity,expansionTarget,now-motionLast);motionLast=now;}
   expansion=Math.Max(0,Math.Min(1,expansion));expansionTarget=target;expansionVelocity=(target-expansion)*11;
   CreateFloatingCover();floatingCover.Visibility=Visibility.Visible;
   Get<Border>("LargeArt").Opacity=0;Get<Button>("ArtButton").Opacity=0;
   if(!motionActive)MeasurePlayerTransition();ApplyExpansion(expansion);
   if(!MotionSettings.Enabled){StopMotion();ApplyExpansion(target);FinishExpansion();return;}
   if(Math.Abs(expansion-target)<.001&&Math.Abs(expansionVelocity)<.01){StopMotion();ApplyExpansion(target);FinishExpansion();return;}
   if(motionActive)return;motionActive=true;motionClock.Restart();motionLast=0;lastPlayerFrame=TimeSpan.MinValue;CompositionTarget.Rendering+=MotionFrame;
  }
  public static void StepSpring(ref double value,ref double velocity,double target,double elapsed){
   // A primed, critically damped motion responds immediately, then brakes into
   // the destination. Integrate real frame time after each directional retarget.
   double dt=Math.Max(0,elapsed),omega=11,x=value-target,b=velocity+omega*x,decay=Math.Exp(-omega*dt);
   value=target+(x+b*dt)*decay;velocity=(velocity-omega*b*dt)*decay;
  }
  void MotionFrame(object sender,EventArgs args){
   var frame=args as RenderingEventArgs;if(frame!=null&&frame.RenderingTime==lastPlayerFrame)return;if(frame!=null)lastPlayerFrame=frame.RenderingTime;
   double now=motionClock.Elapsed.TotalSeconds;StepSpring(ref expansion,ref expansionVelocity,expansionTarget,now-motionLast);motionLast=now;ApplyExpansion(expansion);
   if(Math.Abs(expansion-expansionTarget)<.0008&&Math.Abs(expansionVelocity)<.015){StopMotion();ApplyExpansion(expansionTarget);FinishExpansion();}
  }
  void ApplyExpansion(double value){ApplyPlayerMotion(value);}
  void FinishExpansion(){
   QueueDockWidthRefresh();
   expansionVelocity=0;
            if(expansionTarget!=0){
                Get<Border>("TransportGlass").Visibility=Visibility.Hidden;
                UpdateMovingCoverFocus();
                FollowCurrentLyrics();
                return;
            }
   Get<Grid>("NowPlaying").Visibility=Visibility.Hidden;if(floatingCover!=null)floatingCover.Visibility=Visibility.Hidden;
   Get<Border>("LargeArt").Opacity=1;Get<Button>("ArtButton").Opacity=1;
   Get<Border>("TrackIsland").Opacity=1;Get<Border>("TransportGlass").Opacity=1;
   Get<StackPanel>("MainContent").IsHitTestVisible=true;Get<Border>("SidebarGlass").IsHitTestVisible=true;Get<Border>("TransportGlass").IsHitTestVisible=true;
   Get<Button>("ArtButton").Focus();
  }
    }
}