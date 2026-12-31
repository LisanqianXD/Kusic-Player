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
using System.Threading;
using System.Reflection;
[assembly: AssemblyTitle("Kusic 本地播放器")]
[assembly: AssemblyVersion("3.2.2.0")]

namespace Kusic {
 public partial class Client {
  readonly Window window;
  readonly MediaPlayer player;
  readonly DispatcherTimer timer = new DispatcherTimer();
  readonly Random random = new Random();
  Library library;
  Track current;
  string section = "首页";
  string libraryQuery = "";
  string favoritesQuery = "";
  bool InFavorites {get{return section=="我的收藏";}}
  string query {get{return section=="资料库"?libraryQuery.Trim():InFavorites?favoritesQuery.Trim():"";}}
  bool updating, playing, ready, wanted;
  double pendingSeek;
  int ticks;
  readonly ContentControl view;
  bool closing,searchUpdating,unsaved;
  string playbackError,saveError;
  readonly Stack<Tuple<string,string,int,string>> previousPages=new Stack<Tuple<string,string,int,string>>();
  readonly DispatcherTimer searchDelay=new DispatcherTimer(), noticeTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
  string statePath { get { return System.IO.Path.Combine(DesktopPaths.Data, "library.json"); } }
  T Get<T>(string name) where T : class { return view.FindName(name) as T; }
  static Brush Ink(string color) { return ThemePalette.Ink(color); }
  static TextBlock Text(string text, double size, string color) { return new TextBlock { Text = text, FontSize = size, Foreground = Ink(color), TextWrapping = TextWrapping.Wrap }; }
  static Button Button(string text, Action action) {
   var b = new Button { Content = text }; b.Click += delegate { action(); }; return b;
  }
  public Client(){
   library=LibraryStore.Read(statePath);
   library.ThemeMode=ThemePalette.Normalize(library.ThemeMode);ThemePalette.Apply(library.ThemeMode,false);
   using(var markup=typeof(Client).Assembly.GetManifestResourceStream("Kusic.MainWindow.xaml"))
    view=window=(Window)XamlReader.Load(markup);
   player=new MediaPlayer();
   InputFeedback.Attach(window);
   InitializeDockedSidebar();ApplyDockedSidebarMaterial();
   InitializeMotion();
   InitializeWindow();
   InitializePages();
   var box=Get<TextBox>("SearchBox");
   window.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
    if(e.Key==Key.Escape){
     if(sidebarSettingsOpen){SetSidebarSettings(false);e.Handled=true;return;}
     if(queueFlyoutOpen){CloseQueueFlyout(true);e.Handled=true;return;}
     if(CloseLyricsTools(true)){e.Handled=true;return;}
     if(box.IsKeyboardFocusWithin&&box.Text.Length>0)box.Clear();else Back();
     e.Handled=true;return;
    }
    if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control){
     if(Get<Grid>("NowPlaying").Visibility==Visibility.Visible)Back();
     box.Focus();box.SelectAll();e.Handled=true;return;
    }
    if(e.Key==Key.O && Keyboard.Modifiers==ModifierKeys.Control){
     var import=Get<Button>("ImportButton");if(import.IsEnabled)import.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
     e.Handled=true;return;
    }
    if (Keyboard.FocusedElement is TextBox || Keyboard.FocusedElement is Slider) return;
    if (e.Key == Key.M && Keyboard.Modifiers == ModifierKeys.Control) {ToggleMute();e.Handled=true;return;}
    if (e.Key == Key.Space && (Keyboard.FocusedElement is ButtonBase || e.OriginalSource is Thumb)) return;
    if (e.Key == Key.Space) { Toggle(); e.Handled = true; }
    if (e.Key == Key.Right && Keyboard.Modifiers == ModifierKeys.Control) { Next(1); e.Handled = true; }
    if (e.Key == Key.Left && Keyboard.Modifiers == ModifierKeys.Control) { Next(-1); e.Handled = true; }
   };
   window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
    if(choosingCover){Notice("正在处理封面，请稍后再关闭。");e.Cancel=true;return;}
    if(!Get<Button>("ImportButton").IsEnabled){Notice("正在导入，请稍后再关闭。");e.Cancel=true;return;}
    if(!Save() && MessageBox.Show(window,"本次修改尚未保存。放弃修改并退出？","Kusic",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){e.Cancel=true;return;}
    closing=true; StopPageMotion(); searchDelay.Stop(); noticeTimer.Stop(); ClosePlayback();
   };
   InitializePlayback();
   Track restored = library.Tracks.FirstOrDefault(t => t.Id == library.LastId && CanQueuePlay(t));
   if(restored==null){restored=library.Tracks.FirstOrDefault(CanQueuePlay);library.Position=0;}
   if(restored!=null)Open(restored,false,library.Position);
   else Render();
  }
  void InitializePages(){
   InitializeSurfaces();
   Navigation();
   Get<Button>("ImportButton").Click += async delegate { await Import(); };
   Get<Button>("SongInventoryPlayAll").Click+=delegate{PlayAllVisibleSongs();};
   Get<Button>("FavoritesPlayAll").Click+=delegate{PlayAllVisibleSongs();};
   RefreshSidebarPlaylists();
   Get<Button>("PlaylistsHeading").Click+=delegate{Navigate("我的歌单");};
   InitializeSidebarSettings();
   Get<Button>("LargeArtButton").Click+=delegate{Back();};
   Get<Button>("SearchBack").Click+=delegate{Back();};
   Get<Button>("QueueButton").Click+=delegate{ToggleQueueFlyout();};
   Get<Button>("NoticeClose").Click+=delegate{playbackError=null;HideNotice();};
   noticeTimer.Tick+=delegate{HideNotice();};
   searchDelay.Interval=TimeSpan.FromMilliseconds(160);
   searchDelay.Tick+=delegate{searchDelay.Stop();Render();};
   var box=Get<TextBox>("SearchBox");
   box.TextChanged+=delegate{
    Get<TextBlock>("SearchHint").Visibility=box.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
    if(searchUpdating)return;
    if(!InFavorites && section!="资料库"){
     libraryQuery=box.Text; selectedPlaylistId=""; Navigate("资料库");
    }
    if(InFavorites)favoritesQuery=box.Text;else libraryQuery=box.Text;
    pageIndex=0;searchDelay.Stop();searchDelay.Start();
    Get<ScrollViewer>("MainScroll").ScrollToTop();
   };
   InitializePlayerDetails();
   InitializeMiniPlayer();
  }
  void InitializeWindow(){
   Get<Button>("WindowMinimize").Click+=delegate{window.WindowState=WindowState.Minimized;};
   Action maximize=delegate{window.WindowState=window.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;};
   Get<Button>("WindowMaximize").Click+=delegate{maximize();};
   Get<Button>("WindowClose").Click+=delegate{window.Close();};
   window.Deactivated+=delegate{CloseQueueFlyout(false,true);};
   window.StateChanged+=delegate{if(window.WindowState==WindowState.Minimized)CloseQueueFlyout(false,true);};
   window.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
    if(e.GetPosition(window).Y>68||AncestorControl(e.OriginalSource as DependencyObject))return;
    if(e.ClickCount==2)maximize();
    else if(e.LeftButton==MouseButtonState.Pressed)window.DragMove();
   };
  }
  void InitializeSurfaces(){
   foreach(string name in new[]{"TrackIsland","PlaybackIsland","VolumeIsland","UtilityIsland","SearchIsland","BackIsland"}) ApplyGlass(Get<Border>(name), name=="TrackIsland"?.80:name=="PlaybackIsland"||name=="VolumeIsland"?.68:.94);

   InitializeQueueFlyout();
   GuardDock();
   Get<Border>("DockCoverArt").Child=TrackArtwork(null,64);
  }
  void GuardDock(){
   var scroll=Get<ScrollViewer>("MainScroll");
   Get<Border>("DockInputGuard").MouseWheel+=delegate(object sender,MouseWheelEventArgs e){var owner=scroll.VerticalScrollBarVisibility==ScrollBarVisibility.Disabled?FindPageScroll(Get<StackPanel>("PageContent")):scroll; if(owner!=null)owner.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice,e.Timestamp,e.Delta){RoutedEvent=Mouse.MouseWheelEvent});e.Handled=true;};
   scroll.GotKeyboardFocus+=delegate(object sender,KeyboardFocusChangedEventArgs e){
    var element=e.NewFocus as FrameworkElement;if(element==null)return;
    scroll.Dispatcher.BeginInvoke(new Action(delegate{
     if(!scroll.IsAncestorOf(element)||!element.IsVisible)return;
     QuietScrollViewer owner=null;DependencyObject ancestor=element;
     while(ancestor!=null){owner=ancestor as QuietScrollViewer;if(owner!=null&&owner.VerticalScrollBarVisibility!=ScrollBarVisibility.Disabled)break;owner=null;ancestor=ancestor is Visual?VisualTreeHelper.GetParent(ancestor):null;}
     if(owner==null)return;
     Rect bounds=element.TransformToAncestor(owner).TransformBounds(new Rect(0,0,element.ActualWidth,element.ActualHeight));
     double bottom=owner.ActualHeight-owner.BottomOverlayInset-56;
     if(bounds.Bottom>bottom){owner.StopSmoothScroll();owner.ScrollToVerticalOffset(owner.VerticalOffset+bounds.Bottom-bottom);}
    }),DispatcherPriority.Loaded);
   };
  }
  static QuietScrollViewer FindPageScroll(DependencyObject item){
   var scroll=item as QuietScrollViewer;if(scroll!=null)return scroll;
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++){var found=FindPageScroll(VisualTreeHelper.GetChild(item,i));if(found!=null)return found;}return null;
  }
  void ShowNow(){if(current==null)return;CloseQueueFlyout(false,true);
   var dock=Get<Border>("TransportGlass");
   if(DependencyPropertyHelper.GetValueSource(dock,FrameworkElement.HeightProperty).IsAnimated){
    SetDockHeight(dock,Get<ToggleButton>("DockLyricsToggle").IsChecked==true?ExpandedDockHeight:compactDockHeight,false);
    dock.UpdateLayout();
   }
   StopPageMotion();AnimateExpansion(1);
  }
  void HideNotice(){noticeTimer.Stop();Get<Border>("NoticePanel").Visibility=Visibility.Collapsed;}
  void Notice(string message){
   noticeTimer.Stop();
   var lines=new List<string>();
   if(unsaved)lines.Add(saveError);
   if(playbackError!=null)lines.Add(playbackError);
   if(lines.Count==0)lines.Add(message);
   Get<TextBlock>("NoticeText").Text=string.Join(Environment.NewLine,lines);
   Get<Border>("NoticePanel").Visibility=Visibility.Visible;
   if(!unsaved&&playbackError==null)noticeTimer.Start();
  }
  void PlaybackError(string message){playbackError=message;Notice("");}
  bool Save(){return SaveWithCover(null);}
  bool SaveWithCover(Action publishCover){
   try{
    if (current != null) { library.LastId = current.Id; if (ready) library.Position = player.Position.TotalSeconds; }
    LibraryStore.WriteWithCover(statePath,library,publishCover);
    if(unsaved){unsaved=false;saveError=null;if(playbackError==null)HideNotice();else Notice("");}
    return true;
   }catch(Exception ex){
    if(!(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is System.Runtime.Serialization.SerializationException))throw;
    saveError=ex is LibraryChangedException
     ?"资料库已在别处更改，停止写入。请先保留本窗口的修改，再重新打开资料库核对。"
     :"尚未保存，请检查资料库的写入权限。";
    unsaved=true;Notice("");return false;
   }
  }
  void Navigation() { UpdateNavigation(); }
  void Navigate(string value){NavigatePage(value,null);}
  void NavigatePage(string value,HomePlaylist detail,bool remember=true,int page=0){
   CloseQueueFlyout(false,true);
   if(Get<Grid>("NowPlaying").Visibility==Visibility.Visible){CloseLyricsTools();AnimateExpansion(0);}
   if(remember && (section!=value||(homeDetail==null?"":homeDetail.Id)!=(detail==null?"":detail.Id))){
    previousPages.Push(Tuple.Create(section,homeDetail==null?"":homeDetail.Id,pageIndex,selectedPlaylistId));
   }
   int direction=SectionIndex(value)>=SectionIndex(section)?1:-1;
   BeginPageMotion(direction);
   section=value;homeDetail=detail;pageIndex=page;
   searchDelay.Stop();
   var box=Get<TextBox>("SearchBox");
   searchUpdating=true;
   try{box.Text=InFavorites?favoritesQuery:section=="资料库"?libraryQuery:"";}finally{searchUpdating=false;}
   Get<QuietScrollViewer>("MainScroll").StopSmoothScroll();Get<ScrollViewer>("MainScroll").ScrollToTop();
   Render();CompletePageMotion(direction,false);
  }
  void Back(){
   if(Get<Grid>("NowPlaying").Visibility==Visibility.Visible){CloseLyricsTools();AnimateExpansion(0);return;}
   if(previousPages.Count==0){if(section!="首页")NavigatePage("首页",null,false);return;}
   var visit=previousPages.Pop();
   var list=library.Playlists.FirstOrDefault(p=>p.Id==visit.Item2);
   selectedPlaylistId=visit.Item4;
   NavigatePage(visit.Item1,list==null?null:LocalPlaylistDetail(list),false,visit.Item3);
  }
  void Render() {
   if(closing)return;
   if(homeDetail!=null){
    var owner=library.Playlists.FirstOrDefault(p=>p.Id==homeDetail.Id);
    homeDetail=owner==null?null:LocalPlaylistDetail(owner);
   }
   UpdateNavigation();RefreshQueueFlyout();
   bool home=IsHomeLanding;
   bool inventory=section=="资料库";
   var host = Get<StackPanel>("PageContent");
   host.Children.Clear();
   var mainScroll=Get<ScrollViewer>("MainScroll");
   mainScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
   Get<Border>("ContentTail").Visibility=Visibility.Visible;
   Get<TextBlock>("SectionHeading").Text = query.Length > 0 ? "搜索结果" : section;
   RefreshSidebarSettings();
   Get<StackPanel>("SongInventoryHeading").Visibility=inventory?Visibility.Visible:Visibility.Collapsed;
   Get<Grid>("FavoritesToolbar").Visibility=InFavorites?Visibility.Visible:Visibility.Collapsed;
   var count=Get<TextBlock>("PlaylistHubCount");
   Get<DockPanel>("PageHeading").Visibility=InPlaylistHub?Visibility.Collapsed:Visibility.Visible;
   count.Text=library.Playlists.Count+" 张 Kusic 歌单";count.Visibility=InPlaylistHub?Visibility.Visible:Visibility.Collapsed;
   if(homeDetail!=null)Get<TextBlock>("SectionHeading").Text=homeDetail.Name;
   var sub=Get<TextBlock>("PageSubtitle");
   sub.Text=home||InPlaylistHub?"":Filtered().Count()+" 首";
   sub.Visibility=sub.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
   if(section=="我的歌单"){RenderPersonalPlaylists(host);return;}
   if(home){RenderHome(host);return;}
   if(inventory || section=="播放队列")PlaylistToolbar(host);
   if(section=="播放队列"){
   var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
   var playAll = Button("播放全部", PlayAllVisibleSongs);
   playAll.Foreground = Ink(AppTheme.Accent); DockPanel.SetDock(playAll, Dock.Right); header.Children.Add(playAll);
   var listTitle = Text(section == "播放队列" ? "当前队列" : "歌曲", 20, "#1D1D1F");
   listTitle.FontWeight=FontWeights.SemiBold;listTitle.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(listTitle);
   host.Children.Add(header);
   }
   RenderSongList(host);
  }

  void DateFavorite(Track track){track.FavoriteAt=track.Favorite?DateTimeOffset.UtcNow.ToUnixTimeMilliseconds():0;}
  void Favorite(){if(current==null)return;current.Favorite=!current.Favorite;DateFavorite(current);Save();UpdatePlayer();Render();}
  void PlayAllVisibleSongs(){PlayList(Filtered().ToList(),0);}
  void PlayList(List<Track> tracks,int index){
   if(index<0||index>=tracks.Count)return;
   var first=tracks[index];
   if(!CanQueuePlay(first)){PlaybackError("找不到本地音频，请重新导入。");return;}
   var selection=tracks.Where(CanQueuePlay).ToList();
   shuffleBag.Clear();playbackHistory.Clear();
   library.NextOverride=null;
   library.Queue=selection.Select(track=>track.Id).ToList();
   OpenFromQueue(first,true,0);
  }
  IEnumerable<Track> OrderedTracks(){
   if(InFavorites)return library.Tracks.OrderByDescending(t=>t.FavoriteAt);
   if(homeDetail!=null)return homeDetail.Tracks;
   return library.Tracks.OrderByDescending(t=>t.AddedAt);
  }
  IEnumerable<Track> Filtered() {
   var term=query;
   return (section == "播放队列" ? QueueTracks() : section=="资料库"&&SelectedPlaylist()!=null?PlaylistTracks(SelectedPlaylist()):OrderedTracks())
    .Where(t=>(!InFavorites||t.Favorite)&&(term.Length==0||(t.Title+" "+t.Artist).IndexOf(term,StringComparison.CurrentCultureIgnoreCase)>=0));
  }
  IEnumerable<Track> QueueTracks() {
   if(library.Queue.Count==0)yield break;
   var tracks=library.Tracks.ToLookup(t=>t.Id,StringComparer.Ordinal);
   foreach(string id in library.Queue){
    var track=tracks[id].FirstOrDefault();
    if(track!=null)yield return track;
   }
  }
  static void AddMenu(ContextMenu menu, string label, Action action) { var item = new MenuItem { Header = label }; item.Click += delegate { action(); }; menu.Items.Add(item); }
  void Enqueue(Track track, bool next) {
   if (current != null && track.Id == current.Id) return;
   if(next) library.NextOverride=track.Id;
   library.Queue.Remove(track.Id); int at = current == null ? -1 : library.Queue.IndexOf(current.Id);
   library.Queue.Insert(next ? at + 1 : library.Queue.Count, track.Id); Save(); RefreshQueueFlyout(); if (section == "播放队列") Render();
  }
  static string Clock(double seconds) { if (double.IsNaN(seconds) || seconds < 0) seconds = 0; return ((int)seconds / 60) + ":" + ((int)seconds % 60).ToString("00"); }
  static FrameworkElement TransportIcon(string name,string color){return FluentIcons.Create(name,color,20);}
  static FrameworkElement OutlineIcon(string name,string color){return FluentIcons.Create(name,color,20);}
  public void Run() { window.Show(); }
 }
 public static class Program {
  [STAThread] public static int Main(string[] args) {
   if(args.Length!=0)return 2;
   bool first;
   using(var instance=new Mutex(true,@"Local\Kusic.LocalEdition.W1.Standalone",out first)){
    if(!first)return 3;
    try{
     FileStream lease;
     try{lease=DesktopPaths.OpenLease();}
     catch(IOException){MessageBox.Show("未能独占资料库。请关闭正在使用同一目录的窗口，并检查目录是否可写。","Kusic",MessageBoxButton.OK,MessageBoxImage.Warning);return 4;}
     using(lease){
      var app=new Application();
      var client=new Client();
      client.Run();app.Run();return 0;
     }
    }catch(Exception){
     MessageBox.Show("未能启动本地播放器。请检查程序目录和本地资料库。旧版资料移动后打不开时，请先放回原位置。","Kusic",MessageBoxButton.OK,MessageBoxImage.Error);
     return 1;
    }finally{instance.ReleaseMutex();}
   }
  }
 }
}
