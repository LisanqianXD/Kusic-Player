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
using System.Windows.Markup;
using System.Xml;

namespace Kusic {
 public partial class Client {
  static void Assert(bool ok,string name){
   if(!ok)throw new InvalidOperationException(name);
   Console.WriteLine("PASS "+name);
  }
  internal Client(ContentControl surface, Library fixture) {
   view=surface;library=fixture;
   InitializeDockedSidebar();ApplyDockedSidebarMaterial();InitializeMotion();InitializePages();
   foreach(string n in volumeControls)Get<PointSlider>(n).Value=library.Volume;
   UpdateVolumeRefined();InitializeNativeTimeline();
   RegisterFeatureControls();InitializePlaybackTransition();InitializePlaybackButtons();
   LoadLyrics();UpdatePlayer();Render();
  }
  static void Click(Button b){b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));}
  void Layout(){
   view.Measure(new Size(view.Width,view.Height));view.Arrange(new Rect(0,0,view.Width,view.Height));view.UpdateLayout();
  }
  void Capture(string name){
   Layout();
   var bitmap=new RenderTargetBitmap((int)view.Width,(int)view.Height,96,96,PixelFormats.Pbgra32);
   bitmap.Render(view);
   var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
   using(var output=File.Open(name+".png",FileMode.CreateNew,FileAccess.Write))encoder.Save(output);
  }
  void Bounds(string name){
   var item=Get<FrameworkElement>(name);
   Rect r=item.TransformToAncestor(view).TransformBounds(new Rect(item.RenderSize));
   Console.WriteLine("RECT "+name+" "+r.ToString(CultureInfo.InvariantCulture));
   Assert(r.Left>=0 && r.Right<=view.Width && r.Top>=0 && r.Bottom<=view.Height && r.Width>0 && r.Height>0,"bounds-"+name);
  }
  void SettleTransition(){
   var limit=System.Diagnostics.Stopwatch.StartNew();
   while(motionActive&&limit.ElapsedMilliseconds<2500){
    System.Threading.Thread.Sleep(15);MotionFrame(null,EventArgs.Empty);
   }
   Assert(!motionActive,"settled-"+(expansionTarget==1?"open":"close"));
  }
  internal void Exercise(string input){
   Layout();
   Assert(player==null && window==null && !Get<Button>("PlayButton").IsEnabled,"no-window-no-device");
   Assert(Get<Border>("TransportGlass").Visibility==Visibility.Visible,"empty-controls");
   Assert(!Get<Button>("ArtButton").IsEnabled&&!Get<ToggleButton>("DockLyricsToggle").IsEnabled,"empty-art-disabled");
   ShowNow();Assert(expansionTarget==0 && Get<Grid>("NowPlaying").Visibility==Visibility.Hidden && Get<Border>("TransportGlass").Visibility==Visibility.Visible,"empty-no-open");
   Assert(queueFlyoutCount.Text=="0 首","empty-queue-count");
   CheckEmptyTools();
   Capture("empty");
   ExerciseSidebar();
   for(int n=1;n<=4;n++)library.Playlists.Add(new KusicPlaylist{Id="set"+n,Name="歌单 "+n});
   RefreshSidebarPlaylists();Render();Click(Get<Button>("PlaylistsHeading"));Layout();
   Assert(Get<TextBlock>("PlaylistHubCount").Text=="4 张 Kusic 歌单" && Get<DockPanel>("PageHeading").Visibility==Visibility.Collapsed,"original-hub-heading");
   Assert(Get<Border>("BrandCard").CornerRadius.TopLeft==6 && workspaceFace.Opacity==.975,"docked-material");
   Assert(Get<TextBlock>("BrandWord").FontFamily.Source=="Segoe Script, Ink Free, Segoe UI","system-brand-fallback");
   foreach(var key in new[]{"BackIsland","SearchIsland","UtilityIsland","WindowButtons"}){
    var top=Get<FrameworkElement>(key);
    Assert(Math.Abs(top.TranslatePoint(new Point(),view).Y-30)<.01,"top-"+key);
   }
   Capture("four");
   Assert(LyricSheet.Parse("[00:99.99]x\n[１２:１２]x\n[01:٠٥]x\n[00:00.１２]x\n[offset:99999999999999999999999999]").Lines.Count==0,"bad-cues-rejected");
   Assert(LyricSheet.Parse("[01:03.025]x\n[12:６０]x").At(63.1)==0,"valid-cue-after-invalid");
   var errors=LocalImport.AddAsync(library,new[]{input}).GetAwaiter().GetResult();
   Assert(errors.Count==0 && library.Tracks.Count==1 && library.Queue.Count==1,"copy-import");
   var track=library.Tracks[0];
   Assert(track.Title=="录音一" && track.Artist=="合成样本" && DesktopPaths.Available(track.FilePath) && track.FilePath!=input,"independent-copy");
   Assert(!DesktopPaths.Available(input),"outside-library");
   Assert(LocalImport.AddAsync(library,new[]{input+".txt"}).GetAwaiter().GetResult().Count==1 && library.Tracks.Count==1,"invalid-format");
   RefreshSidebarPlaylists();Render();UpdatePlayer();
   Click(Get<Button>("PlaylistsHeading"));Layout();
   var grid=Get<StackPanel>("PageContent").Children.OfType<UniformGrid>().Single();
   Assert(InPlaylistHub && grid.Columns==4 && grid.Children.Count==5,"four-playlists-plus-create");
   Assert(AutomationProperties.GetName(grid.Children[4])=="新建歌单","create-label");
   foreach(string name in new[]{"TrackIsland","PlaybackIsland","VolumeIsland","SidebarGlass","SearchIsland"})Bounds(name);
   var tile=(FrameworkElement)grid.Children[0];
   Console.WriteLine("RECT First "+tile.TransformToAncestor(view).TransformBounds(new Rect(tile.RenderSize)).ToString(CultureInfo.InvariantCulture));
   Capture("playlists");
   Open(new Track{FilePath=Path.Combine(DesktopPaths.Data,"absent.wav")},true,0);
   string failure=Get<TextBlock>("NoticeText").Text;
   Assert(failure.Contains("找不到") && !noticeTimer.IsEnabled && current==null,"play-error-sticky");
   Notice("已入队");
   Assert(Get<TextBlock>("NoticeText").Text==failure && !noticeTimer.IsEnabled,"ordinary-notice-preserves-error");
   Click(Get<Button>("NoticeClose"));
   Assert(Get<Border>("NoticePanel").Visibility==Visibility.Collapsed && playbackError==null,"manual-dismiss");
   Notice("已入队");Assert(noticeTimer.IsEnabled,"normal-timeout");HideNotice();
   Rect firstTile=tile.TransformToAncestor(view).TransformBounds(new Rect(tile.RenderSize));
   Assert(Math.Abs(firstTile.X-220)<.1&&Math.Abs(firstTile.Y-98)<.1&&Math.Abs(firstTile.Width-243.5)<.1,"first-card-geometry");
   var menu=new ContextMenu();AddPlaylistMenu(menu,()=>track);
   var add=(MenuItem)((MenuItem)menu.Items[0]).Items[0];
   add.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));add.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
   Assert(library.Playlists[0].TrackIds.SequenceEqual(new[]{track.Id}),"menu-add-no-duplicate");
   Click(sidebarPlaylistButtons["set1"]);Layout();
   Assert(homeDetail!=null && Filtered().Single()==track && activePlaylistButton!=null,"sidebar-playlist");
   Click(Get<Button>("SearchBack"));Assert(InPlaylistHub,"go-back");
   HideNotice();Click(navigationButtons["首页"]);Layout();
   Assert(IsHomeLanding && Filtered().Single()==track,"home-local");
   Get<TextBox>("SearchBox").Text="录音";searchDelay.Stop();Render();Layout();
   Assert(section=="资料库" && Filtered().Count()==1,"live-search");
   Get<TextBox>("SearchBox").Text="不存在";searchDelay.Stop();Render();
   Assert(!Filtered().Any(),"empty-matches");
   Get<TextBox>("SearchBox").Clear();searchDelay.Stop();Render();Layout();
   Capture("library");
   var host=Get<StackPanel>("PageContent");
   var row=host.Children.OfType<Border>().Last();
   var fav=(Button)((Grid)row.Child).Children[0];Click(fav);
   Assert(track.Favorite && track.FavoriteAt>0,"row-favorite");
   Click(navigationButtons["我的收藏"]);Assert(Filtered().Single()==track,"favorites");
   HideNotice();Click(Get<Button>("QueueButton"));Layout();
   Assert(queueFlyoutOpen && queueFlyoutList.Items.Count==1 && queueFlyoutCount.Text=="1 首","queue-flyout");
   SizeQueueIsland(true);Layout();Capture("queue");
   Click((Button)((DockPanel)((Grid)queueBody.Children[0]).Children[0]).Children[0]);
   Assert(!queueFlyoutOpen && Filtered().Single()==track && section=="播放队列","queue");
   current=track;UpdatePlayer();
   MediaDetails.SetDraft(track,"[00:00.00]第一行\n[00:02.00]第二行");
   LoadLyrics();UpdateLyricPosition(2.1);
   Assert(Get<TextBlock>("DockLyricCurrent").Text=="第二行" && lyrics.Lines.Count==2,"timestamp-lyrics");
   Click(Get<Button>("LyricsEarlierButton"));Assert(track.LyricsOffset==.5,"adjust-offset");
   Click(Get<Button>("LyricsResetButton"));Assert(track.LyricsOffset==0,"reset-offset");
   ExerciseLyrics(track);
   Click(Get<Button>("PlaylistsHeading"));Layout();
   Click(Get<Button>("ThemeButton"));ThemePalette.Apply("dark",false);
   view.Width=1060;view.Height=680;Layout();Render();Layout();
   Assert(ThemePalette.Dark && InPlaylistHub,"theme-preserves-hub");
   Bounds("TrackIsland");Bounds("PlaybackIsland");Bounds("VolumeIsland");
   Capture("narrow");
   view.Width=1280;view.Height=850;Layout();
   AnimatePageArrival(1,false);Assert(pageAnimating,"page-start");StopPageMotion();
   Assert(!pageAnimating&&Get<ScrollViewer>("MainScroll").Opacity==1,"page-stop");
   Click(Get<Button>("ArtButton"));Layout();MeasurePlayerTransition();
   if(motionActive){System.Threading.Thread.Sleep(55);MotionFrame(null,EventArgs.Empty);}
   Assert(expansionTarget==1&&playerTo.Width>playerFrom.Width&&floatingCover!=null,"original-expansion-half");
   SettleTransition();Layout();
   Assert(Get<Grid>("NowPlaying").Visibility==Visibility.Visible&&Get<Border>("TransportGlass").Visibility==Visibility.Hidden,"expanded");
   Capture("lyrics");
   Click(Get<Button>("LargeArtButton"));SettleTransition();
   Assert(expansionTarget==0&&Get<Grid>("NowPlaying").Visibility==Visibility.Hidden&&Get<Border>("TransportGlass").Visibility==Visibility.Visible,"collapsed");
   ExerciseCovers(track);
   ExercisePopulated(track);
   Assert(Save(),"save");
   using(var held=File.Open(statePath,FileMode.Open,FileAccess.Read,FileShare.None)){
    track.Favorite=false;Assert(!Save()&&unsaved&&Get<Border>("NoticePanel").Visibility==Visibility.Visible,"occupied-preserve");
   }
   Assert(LibraryStore.Read(statePath).Tracks.Single().Favorite,"prior-intact");
   Assert(Save()&&!unsaved&&!LibraryStore.Read(statePath).Tracks.Single().Favorite,"retry");
   Click(Get<Button>("FavoriteButton"));Assert(track.Favorite,"dock-favorite");
   var first=LibraryStore.Read(statePath);
   first.Playlists[0].Name="已更新";LibraryStore.Write(statePath,first);
   var prior=File.ReadAllBytes(statePath);var backup=File.ReadAllBytes(statePath+".bak");
   Assert(!Save()&&unsaved&&saveError.Contains("别处")&&!noticeTimer.IsEnabled,"stale-close-blocked");
   library.Playlists[0].Name="尚未提交";
   Assert(!Save()&&library.Playlists[0].Name=="尚未提交"&&LibraryStore.Read(statePath).Playlists[0].Name=="已更新","stale-edit-retained");
   Assert(File.ReadAllBytes(statePath).SequenceEqual(prior)&&File.ReadAllBytes(statePath+".bak").SequenceEqual(backup)&&!File.Exists(statePath+".pending"),"conflict-no-write-or-rotation");
   var saved=System.Text.Encoding.UTF8.GetString(prior);
   Assert(!saved.Contains(":\\\\") && !saved.Contains("LocalEdition.Data") && saved.Contains("media"),"paths-relative");
   Assert(DesktopPaths.Unpack(DesktopPaths.Pack(track.FilePath))==track.FilePath && DesktopPaths.Unpack(track.FilePath)==track.FilePath,"relative-and-current-absolute");
   int refused=0;
   foreach(string bad in new[]{"../other.wav","media/../track.wav",input,"/a.wav","d:bad.wav"}){
    try{DesktopPaths.Unpack(bad);}catch(InvalidDataException){refused++;}catch(IOException){refused++;}
   }
   Assert(refused==5,"reject-outside-or-ambiguous");
   string pending=DesktopPaths.LocalFile(statePath+".pending");
   using(var pendingFile=File.Open(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))pendingFile.WriteByte(42);
   bool blocked=false;
   try{LibraryStore.Write(statePath,first);}catch(IOException){blocked=true;}
   Assert(blocked&&File.ReadAllBytes(pending).SequenceEqual(new byte[]{42})&&File.ReadAllBytes(statePath).SequenceEqual(prior),"preserve-preexisting-pending");
   Assert(!playing && !wanted && player==null,"no-play");
   noticeTimer.Stop();searchDelay.Stop();StopMotion();StopPageMotion();
  }
 }
 public static class LocalChecks {
  static string stage;
  [STAThread] public static int Main(string[] args){
   try{
    var folder=AppDomain.CurrentDomain.BaseDirectory;
    if(args.Length!=1 || !Path.GetFileName(folder.TrimEnd('\\')).StartsWith("build-") ||
       !String.Equals(Path.GetFullPath(Environment.CurrentDirectory).TrimEnd('\\'),folder.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))return 4;
    stage="data";
    string path=Path.Combine(DesktopPaths.Data,"library.json");
    if(args[0]=="probe"){
     try{using(DesktopPaths.OpenLease()){return 13;}}
     catch(IOException e){if((e.HResult & 0xffff)!=32)throw;return 0;}
    }
    if(args[0]=="exercise"&&Directory.Exists(DesktopPaths.Data))return 5;
    using(DesktopPaths.OpenLease()){
    if(args[0]=="reopen"||args[0]=="relocated"){
     var read=LibraryStore.Read(path);var t=read.Tracks.Single();
     if(!DesktopPaths.Available(t.FilePath)||read.Playlists[0].Name!="已更新"||!t.Favorite||read.Playlists.Count!=4||read.Playlists[0].TrackIds.Single()!=t.Id||
        LyricSheet.Parse(MediaDetails.EffectiveLrc(t)).Lines.Count!=2||read.Queue.Single()!=t.Id||read.LastId!=t.Id)return 8;
     if(!t.FilePath.StartsWith(folder,StringComparison.OrdinalIgnoreCase))return 14;
     var listArt=read.PlaylistCovers["Kusic|"+read.Playlists[0].Id];
     if(!DesktopPaths.Available(listArt)||!DesktopPaths.Available(t.CustomCoverPath)||
        !listArt.StartsWith(folder,StringComparison.OrdinalIgnoreCase)||!t.CustomCoverPath.StartsWith(folder,StringComparison.OrdinalIgnoreCase)||
        listArt==t.CustomCoverPath)return 16;
     Console.WriteLine("PASS "+args[0]+"-both-local-covers");
     Console.WriteLine("PASS "+args[0]+"-library-playlist-lyrics-queue");
     if(args[0]=="relocated"){
      read.Playlists[0].Name="移动后保存";LibraryStore.Write(path,read);
      if(LibraryStore.Read(path).Playlists[0].Name!="移动后保存")return 15;
      Console.WriteLine("PASS relocated-write-reread");
     }
     return 0;
    }
    if(args[0]!="exercise")return 5;
    stage="lease";
    var psi=new System.Diagnostics.ProcessStartInfo(typeof(LocalChecks).Assembly.Location,"probe"){WorkingDirectory=folder,UseShellExecute=false,CreateNoWindow=true};
    using(var probe=System.Diagnostics.Process.Start(psi)){
     if(!probe.WaitForExit(8000)){probe.Kill();probe.WaitForExit();return 11;}
     if(probe.ExitCode!=0)return 12;
    }
    Console.WriteLine("PASS concurrent-lease-denied");
    string input=Path.Combine(folder,"合成样本 - 录音一.wav");
    using(var w=new BinaryWriter(File.Open(input,FileMode.CreateNew))){
     w.Write(0x46464952);w.Write(196);w.Write(0x45564157);w.Write(0x20746d66);w.Write(16);w.Write((short)1);
     w.Write((short)1);w.Write(8000);w.Write(16000);w.Write((short)2);w.Write((short)16);w.Write(0x61746164);w.Write(160);w.Write(new byte[160]);
    }
    stage="markup";ThemePalette.Apply("light",false);
    string x;
    using(var inputStream=typeof(Client).Assembly.GetManifestResourceStream("Kusic.MainWindow.xaml"))
    using(var reader=new StreamReader(inputStream))x=reader.ReadToEnd();
    x=x.Replace("<Window ","<ContentControl HorizontalContentAlignment=\"Stretch\" VerticalContentAlignment=\"Stretch\" ")
       .Replace("Window.Resources","ContentControl.Resources").Replace("</Window>","</ContentControl>")
       .Replace("Title=\"Kusic\" WindowStyle=\"None\"","").Replace("WindowStartupLocation=\"CenterScreen\"","");
    var shell=(ContentControl)XamlReader.Parse(x);
    stage="init";var c=new Client(shell,LibraryStore.Read(path));
    stage="exercise";c.Exercise(input);return 0;
    }
   }catch(Exception ex){
    while(ex!=null){
     Console.WriteLine("FAILED "+stage+" "+ex.GetType().Name);
     var xe=ex as XamlParseException;if(xe!=null)Console.WriteLine("LINE "+xe.LineNumber+" "+xe.LinePosition);
     foreach(var frame in new System.Diagnostics.StackTrace(ex).GetFrames()??new System.Diagnostics.StackFrame[0]){
      var m=frame.GetMethod();if(m.DeclaringType!=null&&m.DeclaringType.Namespace=="Kusic")Console.WriteLine("AT "+m.Name);
     }
     ex=ex.InnerException;
    }
    return 9;
   }
  }
 }
}
