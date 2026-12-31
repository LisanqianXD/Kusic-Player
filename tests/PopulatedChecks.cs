using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kusic {
 public partial class Client {
  Rect ViewRect(string name){
   var element=Get<FrameworkElement>(name);
   return element.TransformToAncestor(view).TransformBounds(new Rect(element.RenderSize));
  }
  void CheckEmptyTools(){
   RefreshDockWidth();Layout();
   Assert(ViewRect("TrackIsland").Width==500&&Get<Button>("DockQualityButton").Visibility==Visibility.Collapsed,"dock-empty-width");
   foreach(string n in new[]{"DockTranslationButton","DockLyricsViewButton","MiniButton"})
    Assert(!Get<ToggleButton>(n).IsEnabled,"empty-disabled-"+n);
  }
  void SizePlayer(double width,double height){
   view.Width=width;view.Height=height;Layout();
   Render();Layout();RefreshDockWidth();Layout();
  }
  void CheckPlayerLayout(string label,double pixels){
   Rect dock=ViewRect("TrackIsland"),tile=ViewRect("DockCoverTile"),info=ViewRect("TitleViewport");
   Rect lyricsRect=ViewRect("DockLyrics"),rail=ViewRect("DockToolRail"),divider=ViewRect("DockActionDivider");
   var progress=ViewRect("ProgressSlider");var quality=ViewRect("DockQualityButton");
   string[] controls={"DockTranslationButton","DockLyricsViewButton","MiniButton"};
   foreach(string n in new[]{"TrackIsland","DockCoverTile","TitleViewport","DockQualityButton","DockLyrics","DockActionDivider","DockToolRail","ProgressSlider"}){
    Console.WriteLine("RECT "+label+" "+n+" "+ViewRect(n).ToString(CultureInfo.InvariantCulture));
   }
   Assert(dock.X==200&&dock.Y==view.Height-dock.Height-30&&dock.Right<=ViewRect("PlaybackIsland").X-1,label+"-islands");
   Assert(tile.Width>0&&info.Left>tile.Right&&info.Right<lyricsRect.Left&&
    quality.Left==info.Left&&quality.Right<lyricsRect.Left&&quality.Bottom<progress.Top&&
    lyricsRect.Right<divider.Left&&rail.Left>=divider.Left&&rail.Right<=dock.Right&&
    progress.Right<divider.Left&&progress.Bottom<dock.Bottom,label+"-separation");
   Assert(lyricsRect.Width>=90&&lyricsRect.Height>=44&&Get<Canvas>("DockLyrics").ClipToBounds&&
    Get<Grid>("TitleViewport").ClipToBounds&&Get<Grid>("ArtistViewport").ClipToBounds,label+"-viewport");
   double top=dock.Top;
   foreach(string key in controls){
    var r=ViewRect(key);
    Assert(r.Width>=28&&r.Height==28&&r.Top>top&&r.Bottom<dock.Bottom&&r.Left>divider.Left&&
     Get<ToggleButton>(key).IsEnabled&&Get<ToggleButton>(key).Visibility==Visibility.Visible,label+"-"+key);
    top=r.Bottom;
   }
   int w=(int)(view.Width*pixels),h=(int)(view.Height*pixels);
   var render=new RenderTargetBitmap(w,h,96*pixels,96*pixels,PixelFormats.Pbgra32);
   render.Render(view);
   var region=new Int32Rect((int)(rail.X*pixels),(int)(rail.Y*pixels),(int)(rail.Width*pixels),(int)(rail.Height*pixels));
   byte[] data=new byte[region.Width*region.Height*4];
   render.CopyPixels(region,data,region.Width*4,0);
   var ink=data.Where((b,i)=>i%4==1);
   Assert(ink.Max()-ink.Min()>40,label+"-raster-rail");
  }
  void CheckMiniSurface(){
   var miniButton=Get<ToggleButton>("MiniButton");
   var glyph=miniButton.Template.FindName("Glyph",miniButton) as System.Windows.Shapes.Path;
   if(glyph!=null) Console.WriteLine("MINI glyph="+glyph.RenderSize.ToString(CultureInfo.InvariantCulture)+" shape="+(glyph.Data!=null)+
    " stroke="+(glyph.Stroke!=null)+" enabled="+miniButton.IsEnabled+" hit="+miniButton.IsHitTestVisible+
    " visible="+miniButton.Visibility+" label="+(System.Windows.Automation.AutomationProperties.GetName(miniButton)=="打开迷你播放器"));
   Assert(glyph!=null&&glyph.Data!=null&&!glyph.Data.Bounds.IsEmpty&&glyph.Data.Bounds.Width>0&&
     glyph.Stroke!=null&&glyph.Width==16&&glyph.Height==16&&glyph.Stretch==Stretch.Uniform&&glyph.ActualWidth==16&&
     Math.Abs(glyph.ActualHeight-(glyph.StrokeThickness+(16-glyph.StrokeThickness)*glyph.Data.Bounds.Height/glyph.Data.Bounds.Width))<.01&&glyph.Opacity>0&&
     miniButton.IsEnabled&&miniButton.IsHitTestVisible&&miniButton.Visibility==Visibility.Visible&&
     System.Windows.Automation.AutomationProperties.GetName(miniButton)=="打开迷你播放器","mini-drawn-enabled");
   int closed=0;
   var mini=new MiniSurface(this,Get<PointSlider>("ProgressSlider"),()=>closed++);
   mini.SetPlayback("play","播放",false,current);mini.SetArtwork(TrackArtwork(current,64));
   mini.Measure(new Size(472,140));mini.Arrange(new Rect(0,0,472,140));mini.UpdateLayout();
   var body=(Grid)((Grid)mini.Content).Children[1];var head=(Grid)body.Children[0];
   var metadata=(StackPanel)head.Children[1];var actions=(UniformGrid)head.Children[2];
   Assert(((TextBlock)metadata.Children[0]).Text==current.Title&&((TextBlock)metadata.Children[1]).Text==current.Artist&&
     HasCoverImage(((Border)head.Children[0]).Child as FrameworkElement),"mini-metadata-art");
   Assert(actions.Children.Count==4&&actions.Children.Cast<Button>().All(b=>b.ActualWidth>0&&b.IsEnabled)&&
    mini.Progress.ActualWidth>80&&!mini.Progress.IsEnabled,"mini-no-device-progress");
   bool prior=current.Favorite;
   var favorite=(Button)actions.Children[0];
   Click(favorite);
   Assert(current.Favorite!=prior&&LibraryStore.Read(statePath).Tracks.Single().Favorite!=prior,"mini-favorite-action");
   Click(favorite);
   Assert(current.Favorite==prior&&LibraryStore.Read(statePath).Tracks.Single().Favorite==prior,"mini-favorite-reset");
   var close=(Button)((Grid)mini.Content).Children[2];Click(close);
   Assert(closed==1&&player==null&&miniPlayer==null&&!playing,"mini-content-close-only");
  }
  void ExercisePopulated(Track track){
   HideNotice();Layout();RefreshDockWidth();Layout();
   Assert(qualityRead!=null&&qualityRead.Wait(3000)&&qualityRead.Result=="PCM · 16 bit / 8 kHz","quality-local-pcm");
   var button=Get<Button>("DockQualityButton");
   var timer=System.Diagnostics.Stopwatch.StartNew();
   while(!Equals(button.Content,qualityRead.Result)&&timer.ElapsedMilliseconds<1800){
    view.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Background,new Action(delegate{}));
    System.Threading.Thread.Sleep(5);
   }
   Assert(Equals(button.Content,qualityRead.Result)&&button.Visibility==Visibility.Visible,"quality-live-label");
   Click(button);Assert(Get<TextBlock>("NoticeText").Text.Contains("16 bit")&&noticeTimer.IsEnabled,"quality-details");HideNotice();
   Assert(ReadLocalQuality(statePath,0)==null&&ReadLocalQuality(track.FilePath+".absent",0)==null,"quality-unknown");
   SizePlayer(1280,850);
   Assert(ViewRect("TrackIsland").Width==500,"short-metadata-compact");
   var oldTitle=track.Title;var oldText=track.MediaText;double oldPosition=library.Position;
   track.Title="录音一 · 合成样本与歌词排版检查（长标题）";
   track.MediaText=new VersionText();
   library.Position=2.2;
   MediaDetails.SetDraft(track,"[00:00]第一行\n[00:01]第二行\n[00:02]这是合成样本的第三行\n[00:02]第三行的译文\n[00:03]这是用于检查双行显示的第四行\n[00:04]第五行内容较长用来验证工具栏与歌词区域互不重叠");
   LoadLyrics();UpdatePlayer();SizePlayer(1280,850);
   CheckPlayerLayout("full",1);
   var art=ViewRect("DockCoverTile");var r=ViewRect("DockLyrics");
   Assert(ViewRect("TrackIsland").Width==600&&art.X==220&&art.Y==704&&art.Width==64&&art.Height==64&&
    ViewRect("TitleViewport").X==302&&ViewRect("DockActionDivider").X==755&&
    Math.Abs(r.Left+r.Width/2-625)<5,"full-daily-geometry");
   Assert(ThemePalette.Dark&&HasCoverImage(Get<Border>("DockCoverArt").Child as FrameworkElement)&&
    Get<TextBlock>("DockLyricCurrent").Text.Contains("第三行")&&Get<TextBlock>("DockLyricNext").Text.Contains("第四行"),"dark-real-cover-two-rows");
   Capture("populated");
   Click(Get<Button>("ServicesHeading"));Layout();
   Assert(Get<Button>("SidebarImportLyrics").IsEnabled&&Get<Button>("SidebarImportMusic").IsEnabled&&
    ViewRect("SidebarImportLyrics").Bottom<ViewRect("SettingsHeading").Top,"sidebar-current-track-actions");
   Click(Get<Button>("ServicesHeading"));Layout();
   CheckMiniSurface();
   Click(Get<Button>("SettingsHeading"));Layout();Capture("settings");Click(Get<Button>("CloseSettingsButton"));Layout();
   SizePlayer(1060,680);CheckPlayerLayout("narrow",1.25);
   Capture("compact");
   var expand=Get<ToggleButton>("DockLyricsToggle");var dock=Get<Border>("TransportGlass");
   expand.IsChecked=true;SetDockHeight(dock,ExpandedDockHeight,false);Layout();
   CheckPlayerLayout("extended",1.5);
   Assert(ViewRect("DockCoverTile").Width==76&&ViewRect("DockLyrics").Height==110&&
    Get<QuietScrollViewer>("MainScroll").BottomOverlayInset==210&&
    ViewRect("DockLyrics").Bottom<=ViewRect("ProgressSlider").Top,"expanded-five-lines");
   Capture("extended");
   expand.IsChecked=false;SetDockHeight(dock,compactDockHeight,false);Layout();
   var viewButton=Get<ToggleButton>("DockLyricsViewButton");
   viewButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));SettleTransition();Layout();
   Assert(viewButton.IsChecked==true&&Get<Grid>("NowPlaying").Visibility==Visibility.Visible,"rail-open-lyrics");
   Click(Get<Button>("LargeArtButton"));SettleTransition();Layout();
   Assert(viewButton.IsChecked==false&&expansionTarget==0,"rail-close-lyrics");
   SizePlayer(1600,960);CheckPlayerLayout("wide",1.5);
   track.MediaText=oldText;track.Title=oldTitle;library.Position=oldPosition;
   LoadLyrics();UpdatePlayer();SizePlayer(1280,850);
   Assert(!Get<ToggleButton>("DockTranslationButton").IsEnabled&&ViewRect("TrackIsland").Width==500&&
    lyrics.Lines.Count==2&&!playing&&!wanted&&window==null&&player==null,"compact-restore");
  }
 }
}
