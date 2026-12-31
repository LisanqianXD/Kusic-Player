using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;


namespace Kusic {
    public partial class Client {
  static readonly string[] ModeNames={"顺序播放","随机播放","单曲循环","列表循环"};
  static readonly string[] ModeDescriptions={"播放到队列末尾停止","随机播放，上一首返回实际历史","播完后重复当前歌曲；手动切歌仍生效","播放到队列末尾后从头继续"};
  readonly Stack<string> playbackHistory=new Stack<string>();
  readonly List<string> shuffleBag=new List<string>();
  bool returningHistory;
  string renderedArtKey;
  LyricSheet lyrics=new LyricSheet();
  readonly List<TextBlock> lyricLabels=new List<TextBlock>();
  int activeLyric=-2;
  DateTime manualLyricsUntil;
  FrameworkElement lyricsToolsReturnFocus;
        string lyricNotice;
        void InitializePlaybackButtons(){
   Get<Button>("PlayButton").Click += delegate { Toggle(); };
   Get<Button>("PreviousButton").Click += delegate { Next(-1); };
   Get<Button>("NextButton").Click += delegate { Next(1); };
   Get<Button>("FavoriteButton").Click += delegate { Favorite(); };
   Get<Button>("ModeButton").Click += delegate { ShowModeMenu(Get<Button>("ModeButton")); };
   Get<Button>("ArtButton").Click += delegate { ShowNow(); };
   Get<Button>("LargePlay").Click += delegate { Toggle(); };
   Get<Button>("LargePrevious").Click += delegate { Next(-1); };
   Get<Button>("LargeNext").Click += delegate { Next(1); };
   Get<Button>("LargeFavorite").Click+=delegate {Favorite();};
  }
  void InitializePlayback(){
   InitializePlaybackButtons();
   InitializeAudioOutput();
   InitializeNativeTimeline();
   InitializePlaybackTransition();
   player.MediaOpened += delegate {
                if(closing||current==null||player.Source==null)return;
    ApplyNativeOutput();
    ready = true;
    if(pendingSeek>0&&player.NaturalDuration.HasTimeSpan){
     double duration=player.NaturalDuration.TimeSpan.TotalSeconds;
     SeekNativePlayback(Math.Min(pendingSeek,Math.Max(0,duration-.1)));
     // A saved position at the exact end is clamped for the decoder when reopening paused.
     if(!wanted&&pendingSeek>=duration)completedQueueTrack=current;
    }
    pendingSeek = 0;
    if (wanted) { PlayNative(); playing = true; }
    UpdatePlayer();
   };
            player.MediaEnded+=delegate {if(!closing&&ready&&playing&&!NativeTimelineHeld)PlaybackCompleted();};
            player.MediaFailed+=delegate {if(!closing&&current!=null)LocalPlaybackFailed();};
            RegisterFeatureControls();
            timer.Interval=TimeSpan.FromMilliseconds(350);
            timer.Tick+=delegate {
                if(closing)return;
                if(!nativeTimelineTimer.IsEnabled&&playing)RenderNativeTimeline();
                if(playing&&++ticks%15==0)Save();
            };
            timer.Start();
            LoadLyrics();
            UpdatePlayer();
        }
        void ClosePlayback(){
            timer.Stop();
            StopMotion();
            ResetNativeTimeline();
            if(ready)library.Position=player.Position.TotalSeconds;
            ready=playing=wanted=false;
            player.Close();
        }
        void SeekNativePlayback(double seconds){
            if(!CanRenderNativeTimeline())return;
            completedQueueTrack=null;
            player.Position=TimeSpan.FromSeconds(Math.Max(0,Math.Min(seconds,player.NaturalDuration.TimeSpan.TotalSeconds)));
        }
        bool CanQueuePlay(Track track){return track!=null&&DesktopPaths.Available(track.FilePath);}
        void OpenFromQueue(Track item,bool autoplay,double position,int direction=1,bool wrap=true){
            Open(item,autoplay,position);
        }
        void Open(Track item,bool autoplay,double position){
            if(!CanQueuePlay(item)){PlaybackError("找不到本地音频，请重新导入。");return;}
            OpenLocalTrack(item,autoplay,position);
        }
        void OpenLocalTrack(Track item,bool autoplay,double position){
            string actualPath;
            try{actualPath=DesktopPaths.LocalFile(item.FilePath);}
            catch(IOException){PlaybackError("无法读取此本地文件。");return;}
            ResetNativeTimeline();
            completedQueueTrack=null;
   if (!library.Queue.Contains(item.Id)) library.Queue.Add(item.Id);
   player.Stop(); player.Close(); ready = playing = false;
   RememberTrackChange(item);
   current = item; wanted = autoplay; pendingSeek = position; library.Position = position;
   try { OpenNativeFile(actualPath); }
            catch(Exception){LocalPlaybackFailed();}
   LoadLyrics();
   UpdatePlayer(); Render(); Save();
  }
  void Toggle() {
   if(current!=null&&current==completedQueueTrack){
    if(CanRenderNativeTimeline()&&player.Source!=null){
     completedQueueTrack=null;
     ResetNativeTimeline();
     playing=wanted=true;
     StartNativeAtPreparedPosition(0);
     UpdatePlayer();Save();
    }else Open(current,true,0);
    return;
   }
   if (current == null) { if (library.Tracks.Count > 0) Open(library.Tracks[0], true, 0); return; }
   if(!ready){
                if(player.Source==null){Open(current,true,library.Position);return;}
    wanted=!wanted;playing=false;UpdatePlayer();return;
   }
   if (playing) {  player.Pause(); playing = wanted = false; }
   else { PlayNative(); playing = wanted = true; }
   UpdatePlayer(); Save();
  }
  void Next(int direction) {
   if(direction<0 && ready && player.Position.TotalSeconds>3) {SeekNativePlayback(0);library.Position=0;Save();UpdateLyricPosition();return;}
   Advance(direction,false);
  }
        void LocalPlaybackFailed(){
            ResetNativeTimeline();
            ready=playing=wanted=false;
            player.Close();
            UpdatePlayer();
            PlaybackError("无法播放本地音频，请检查文件和格式。");
        }
  void SetMode(int mode) {library.Mode=Math.Max(0,Math.Min(3,mode));shuffleBag.Clear();UpdatePlayer();Save();}
  void ShowModeMenu(Button owner) {
   if(owner.ContextMenu!=null&&owner.ContextMenu.IsOpen){owner.ContextMenu.IsOpen=false;return;}
   var menu=new ContextMenu {Resources=window.Resources,Style=(Style)window.FindResource("PlaybackModeMenu"),PlacementTarget=owner,Placement=PlacementMode.Custom};
   // Popup bounds include 8 DIP of shadow padding; the visible card sits 8 DIP
   // above the trigger with the icon column centered on the trigger's icon.
   menu.CustomPopupPlacementCallback=delegate(Size popup,Size target,Point offset){
    return new[]{new CustomPopupPlacement(new Point((target.Width-popup.Width)/2,-popup.Height),PopupPrimaryAxis.Vertical)};
   };
   System.Windows.Automation.AutomationProperties.SetName(menu,"播放模式");
   for(int i=0;i<ModeNames.Length;i++) {
    int mode=i;bool selected=library.Mode==mode;
    var item=new MenuItem {Style=(Style)window.FindResource("PlaybackModeItem"),IsCheckable=true,IsChecked=selected,
     Header=ModeIcon(mode,selected?AppTheme.Accent:"#505662"),ToolTip=ModeNames[i]+"："+ModeDescriptions[i]};
    System.Windows.Automation.AutomationProperties.SetName(item,ModeNames[i]);
    ToolTipService.SetPlacement(item,PlacementMode.Right);
    ToolTipService.SetInitialShowDelay(item,450);
    item.Click+=delegate {SetMode(mode);};menu.Items.Add(item);
   }
   owner.ContextMenu=menu;menu.IsOpen=true;
  }
  FrameworkElement ModeIcon(int mode,string color){return FluentIcons.Create(mode==0?"sequence":mode==1?"shuffle":mode==2?"repeat_one":"repeat",color,20);}
  void UpdateModeControls() {
   int mode=Math.Max(0,Math.Min(3,library.Mode));
   foreach(string name in new[]{"ModeButton","LargeModeButton"}) {
    var button=Get<Button>(name);string color=mode==0?(name=="ModeButton"?"#68636D":ThemePalette.Secondary.ToString()):AppTheme.Accent;
    button.Content=ModeIcon(mode,color);
    button.ToolTip=ModeNames[mode]+"："+ModeDescriptions[mode];System.Windows.Automation.AutomationProperties.SetName(button,"播放模式："+ModeNames[mode]+"，点击选择");
   }
  }
  void RememberTrackChange(Track next) {
   if(current!=null&&current.Id!=next.Id&&!returningHistory)playbackHistory.Push(current.Id);
   shuffleBag.Remove(next.Id);
  }
  Track completedQueueTrack;
  void PlaybackCompleted() {
            if(library.Mode==2&&current!=null){SeekNativePlayback(0);PlayNative();playing=wanted=true;UpdatePlayer();Save();return;}
   Advance(1,true);
  }
  void Advance(int direction,bool automatic) {
   bool autoplay=automatic||playing||wanted;
   var available=QueueTracks().Where(CanQueuePlay).ToList();
   if(available.Count==0){
    player.Pause();playing=wanted=false;
    if(automatic)completedQueueTrack=current;
    UpdatePlayer();
    if(!automatic)PlaybackError("队列中没有可播放的歌曲。");
    return;
   }
   int at=current==null?-1:available.FindIndex(t=>t.Id==current.Id);
   var forced=direction>0?available.FirstOrDefault(t=>t.Id==library.NextOverride):null;
   if(forced!=null){library.NextOverride=null;OpenFromQueue(forced,autoplay,0,direction);return;}
   if(automatic&&library.Mode==0&&at==available.Count-1){
    player.Pause();playing=wanted=false;
    completedQueueTrack=current;
    UpdatePlayer();Save();return;
   }
   if(library.Mode==1&&direction<0) {
    while(playbackHistory.Count>0){string id=playbackHistory.Pop();var previous=available.FirstOrDefault(t=>t.Id==id);if(previous==null)continue;returningHistory=true;try{OpenFromQueue(previous,autoplay,0,direction);}finally{returningHistory=false;}return;}
   }
   if(library.Mode==1&&direction>0) {
    shuffleBag.RemoveAll(id=>!available.Any(t=>t.Id==id)||current!=null&&id==current.Id);
    if(shuffleBag.Count==0)shuffleBag.AddRange(available.Where(t=>current==null||t.Id!=current.Id).OrderBy(t=>random.Next()).Select(t=>t.Id));
    if(shuffleBag.Count>0){string id=shuffleBag[0];shuffleBag.RemoveAt(0);OpenFromQueue(available.First(t=>t.Id==id),autoplay,0,direction);return;}
   }
   if(at<0&&direction<0)at=0;int next=(at+direction+available.Count)%available.Count;OpenFromQueue(available[next],autoplay,0,direction,!automatic||library.Mode!=0);
  }
  void UpdatePlayer() {
            bool active=playing||wanted;
            string playIcon=active?"pause":"play",playLabel=active?"暂停":"播放";
            foreach(string name in new[]{"PlayButton","LargePlay","NextButton","PreviousButton","LargeNext","LargePrevious"})
                Get<Button>(name).IsEnabled=current!=null||library.Tracks.Count>0;
            foreach(string name in new[]{"FavoriteButton","LargeFavorite","ArtButton"})
                Get<Button>(name).IsEnabled=current!=null;
            Get<ToggleButton>("DockLyricsToggle").IsEnabled=current!=null&&lyrics.Lines.Count>0;
            Get<ToggleButton>("DockLyricsViewButton").IsEnabled=current!=null;
            Get<ToggleButton>("MiniButton").IsEnabled=current!=null||miniPlayer!=null;
            if(miniPlayer!=null)miniPlayer.Surface.SetPlayback(playIcon,playLabel,false,current);
            RefreshLocalQuality();
            foreach(var slider in PlaybackSliders()){
                slider.IsEnabled=CanRenderNativeTimeline();
                if(!ready)slider.Value=0;
            }
            if(!ready){Get<TextBlock>("ElapsedText").Text=Get<TextBlock>("DurationText").Text="0:00";}
            else RenderNativeTimeline();
   Get<Button>("PlayButton").Content = TransportIcon(playIcon,"#38383D");
   Get<Button>("PreviousButton").Content = TransportIcon("previous", "#49424B");
   Get<Button>("NextButton").Content = TransportIcon("next", "#49424B");
   Get<Button>("LargePlay").Content = TransportIcon(playIcon,ThemePalette.Primary.ToString());
   Get<Button>("LargePrevious").Content = TransportIcon("previous", ThemePalette.Primary.ToString()); Get<Button>("LargeNext").Content = TransportIcon("next", ThemePalette.Primary.ToString());
   UpdateModeControls();
   foreach(string button in new[]{"PlayButton","LargePrevious","LargeNext","LargePlay"}){string name=button=="LargePrevious"?"上一首":button=="LargeNext"?"下一首":playLabel;System.Windows.Automation.AutomationProperties.SetName(Get<Button>(button),name);Get<Button>(button).ToolTip=name;}
            if(current==null)return;
   Get<TextBlock>("CurrentTitle").Text = current.Title; Get<TextBlock>("CurrentArtist").Text = current.Artist;
   foreach(string name in new[]{"CurrentTitle","LargeTitle"})Get<TextBlock>(name).ToolTip=current.Title;
   foreach(string name in new[]{"CurrentArtist","LargeArtist"})Get<TextBlock>(name).ToolTip=current.Artist;
   Get<TextBlock>("LargeTitle").Text = current.Title; Get<TextBlock>("LargeArtist").Text = current.Artist;
   var album=Get<TextBlock>("LargeAlbum");
            string albumLabel=current.Album??"";
   album.Text=albumLabel;album.ToolTip=albumLabel;album.Visibility=albumLabel.Length>0?Visibility.Visible:Visibility.Collapsed;
   System.Windows.Automation.AutomationProperties.SetName(album,albumLabel==current.Album?"专辑 "+albumLabel:albumLabel);
            Get<TextBlock>("ArtworkSource").Text="本地音乐";
   var dockFavorite=Get<Button>("FavoriteButton");
   dockFavorite.Content=FluentIcons.Create(current.Favorite?"heart_filled":"heart","#FFFFFFFF",18);
            dockFavorite.ToolTip=current.Favorite?"取消收藏":"收藏当前歌曲";
            System.Windows.Automation.AutomationProperties.SetName(dockFavorite,(string)dockFavorite.ToolTip);
   Get<Button>("LargeFavorite").Content=FluentIcons.Create(current.Favorite?"heart_filled":"heart",current.Favorite?AppTheme.Accent:"#6D6D73",24);
   Get<Button>("LargeFavorite").ToolTip=current.Favorite?"取消收藏":"收藏当前歌曲";
   System.Windows.Automation.AutomationProperties.SetName(Get<Button>("LargeFavorite"),current.Favorite?"取消收藏":"收藏当前歌曲");
            QueueDockWidthRefresh();
            string artKey=current.Id+"|"+MediaDetails.Cover(current);
   if (renderedArtKey != artKey) {
    renderedArtKey = artKey;
                var item=current;
    Get<Border>("DockCoverArt").Child=TrackArtwork(item,64);Get<Border>("LargeArt").Child=TrackArtwork(item,360,900);
                if(floatingCover!=null)CreateFloatingCover();
                RefreshMiniArt();
            }
        }
    }
}