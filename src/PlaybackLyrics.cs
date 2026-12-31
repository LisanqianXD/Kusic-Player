using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using System.Linq;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace Kusic {
    public partial class Client {
  void RegisterFeatureControls() {
   var translation=Get<ToggleButton>("DockTranslationButton");
   translation.Click+=delegate {SetLyricsTranslation(translation.IsChecked==true);};
   Get<Button>("LyricsTranslationButton").Click+=delegate {SetLyricsTranslation(!dockTranslationActive);};
   Get<Button>("LargeModeButton").Click+=delegate {ShowModeMenu(Get<Button>("LargeModeButton"));};
   Get<Button>("ImportLyricsButton").Click+=delegate {ImportLyrics();};
   Get<Button>("LyricsEarlierButton").Click+=delegate {AdjustLyrics(.5);};
   Get<Button>("LyricsLaterButton").Click+=delegate {AdjustLyrics(-.5);};
   Get<Button>("LyricsResetButton").Click+=delegate {if(current!=null&&lyrics.Lines.Count>0){current.LyricsOffset=0;Save();FollowCurrentLyrics();}};
            Get<Button>("FollowLyricsButton").Click+=delegate {FollowCurrentLyrics();CloseLyricsTools(true);};
            var viewport=Get<ScrollViewer>("LyricsScroll");
            viewport.PreviewMouseWheel+=delegate {manualLyricsUntil=DateTime.UtcNow.AddSeconds(6);};
            viewport.PreviewMouseRightButtonUp+=delegate(object sender,MouseButtonEventArgs e){
                OpenLyricsTools(viewport);e.Handled=true;
            };
            viewport.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                Key key=e.Key==Key.System?e.SystemKey:e.Key;
                if(key!=Key.Apps&&(key!=Key.F10||Keyboard.Modifiers!=ModifierKeys.Shift))return;
                OpenLyricsTools(viewport);e.Handled=true;
            };
        }
        void OpenLyricsTools(FrameworkElement origin){
            lyricsToolsReturnFocus=origin;
            Get<Expander>("LyricsTools").IsExpanded=true;
            Get<Button>("ImportLyricsButton").Focus();
        }
  bool CloseLyricsTools(bool restoreFocus=false) {
   var tools=Get<Expander>("LyricsTools");
   if(!tools.IsExpanded)return false;
   tools.IsExpanded=false;
   var previous=lyricsToolsReturnFocus;
   lyricsToolsReturnFocus=null;
   if(restoreFocus&&(previous==null||!previous.Focus()))Get<ScrollViewer>("LyricsScroll").Focus();
   return true;
  }
        void FollowCurrentLyrics(){
            manualLyricsUntil=DateTime.MinValue;
            activeLyric=-2;
            UpdateLyricPosition();
        }
        void ImportLyrics(){
            var target=current;
            if(target==null)return;
            var picker=new OpenFileDialog{Title="导入这首歌的时间轴歌词",Filter="LRC 歌词|*.lrc"};
            if(picker.ShowDialog(window)!=true||target!=current)return;
            try{
                string path=DesktopPaths.SelectedFile(picker.FileName);
                if(!string.Equals(Path.GetExtension(path),".lrc",StringComparison.OrdinalIgnoreCase)||
                    new FileInfo(path).Length>1024*1024)throw new InvalidDataException();
                string content=File.ReadAllText(path);
                if(LyricSheet.Parse(content).Lines.Count==0){Notice("未找到带时间标记的歌词。");return;}
                MediaDetails.SetDraft(target,content);
                LoadLyrics();Save();CloseLyricsTools(true);
            }catch(Exception){Notice("歌词无法导入，请检查 LRC 文件。");}
        }
  void LoadLyrics() {
   lyricNotice=null;
   try {
    var text=current==null?null:MediaDetails.Text(current);
    string original=text==null?null:text.draft??text.original;
    string translation=text==null||text.draft!=null?null:text.translation;
    if(current!=null&&string.IsNullOrWhiteSpace(original)&&string.IsNullOrWhiteSpace(translation))
                    original=MediaDetails.EffectiveLrc(current);
    lyrics=LyricSheet.ParsePlayback(original,translation);
   }catch{lyrics=new LyricSheet();lyricNotice="歌词读取失败，可以重新导入 LRC。";}
            manualLyricsUntil=DateTime.MinValue;
   var host=Get<StackPanel>("LyricsRows");host.Children.Clear();lyricLabels.Clear();activeLyric=-2;
   loadedLyricTrackId=current==null?null:current.Id;
   RefreshDockTranslationButton();
   QueueDockWidthRefresh();
   bool timed=current!=null&&lyrics.Lines.Count>0;
   var expand=Get<ToggleButton>("DockLyricsToggle");
   expand.IsEnabled=timed;
   if(!timed&&expand.IsChecked==true)expand.IsChecked=false;
   foreach(string name in new[]{"FollowLyricsButton","LyricsEarlierButton","LyricsLaterButton","LyricsResetButton"})
    Get<Button>(name).IsEnabled=timed;
            Get<Button>("ImportLyricsButton").IsEnabled=current!=null;

   foreach(var row in lyrics.Lines) {
    var line=row;var label=Text("",22,"#AAA5B3");label.LineHeight=34;label.Margin=new Thickness(0,9,0,9);lyricLabels.Add(label);
                var button=Button("", delegate {
     if(current==null)return;
     var track=current;
     double position=Math.Max(0,line.Time-lyrics.Offset-track.LyricsOffset);
                    if(ready){dockLyricSeek=true;SeekNativePlayback(position);}
     else return;
     if(current!=track)return;
     manualLyricsUntil=DateTime.MinValue;activeLyric=-2;UpdateLyricPosition();
    });button.Content=label;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=new Thickness(0);SetExpandedLyric(button,label,line);host.Children.Add(button);
   }
   if(lyrics.Lines.Count==0){
                var hint=Text("导入已有的 LRC 歌词文件。",15,"#C4BECE");
                hint.Foreground=ThemePalette.Secondary;hint.TextWrapping=TextWrapping.Wrap;hint.LineHeight=24;
                hint.Margin=new Thickness(0,20,0,0);host.Children.Add(hint);
            }
            UpdateLyricPosition();
        }
  LyricSheet dockLyricSheet;
  Track dockLyricTrack;
  int dockLyricIndex=-1;
  bool dockLyricSeek;
  readonly TranslateTransform dockLyricSlide=new TranslateTransform(), outgoingDockLyricSlide=new TranslateTransform();
  TextBlock outgoingDockLyric;
  string loadedLyricTrackId;
  bool dockTranslationEnabled,dockTranslationActive;
  void SetLyricsTranslation(bool enabled){
   if(!Get<ToggleButton>("DockTranslationButton").IsEnabled)return;
   dockTranslationEnabled=enabled;
   RefreshDockTranslationButton();
   var rows=Get<StackPanel>("LyricsRows");
   for(int i=0;i<lyricLabels.Count;i++)
    SetExpandedLyric((Button)rows.Children[i],lyricLabels[i],lyrics.Lines[i]);
   RenderDockLyric(dockLyricIndex,true);
   QueueDockWidthRefresh();
   activeLyric=-2;
   UpdateLyricPosition();
  }
  void SetExpandedLyric(Button button,TextBlock label,LyricLine line){
   string text=dockTranslationActive?line.Text:line.OriginalText;
   label.Text=string.IsNullOrWhiteSpace(text)?"· · ·":text;
   AutomationProperties.SetName(button,string.IsNullOrWhiteSpace(text)?"跳到间奏":"跳到歌词 "+text);
  }
  void RefreshDockTranslationButton(){
   var button=Get<ToggleButton>("DockTranslationButton");
   bool available=lyrics.Lines.Any(line=>!string.IsNullOrWhiteSpace(line.Translation));
   bool enabled=available&&dockTranslationEnabled;
   button.IsEnabled=available;
   button.IsChecked=enabled;
   string label=enabled?"隐藏歌词翻译":"显示歌词翻译";
   button.ToolTip=available?label:"这首歌暂无译文";
   AutomationProperties.SetName(button,available?label:"歌词翻译");
   var large=Get<Button>("LyricsTranslationButton");
   large.IsEnabled=available;
   large.Content=available?label:"这首歌暂无译文";
   AutomationProperties.SetName(large,(string)large.Content);
   if(dockTranslationActive==enabled)return;
   dockTranslationActive=enabled;
   measuredDockLyrics=null;
  }
  void UpdateDockLyric(int index){RenderDockLyric(index,false);}
  void RenderDockLyric(int index,bool rebuild){
   bool seeking=dockLyricSeek;
   dockLyricSeek=false;
   bool sameTrack=ReferenceEquals(dockLyricTrack,current)&&ReferenceEquals(dockLyricSheet,lyrics);
   if(!rebuild&&sameTrack&&dockLyricIndex==index)return;
   bool expanded=Get<ToggleButton>("DockLyricsToggle").IsChecked==true;
   bool hasTimedLyrics=current!=null&&current.Id==loadedLyricTrackId&&lyrics.Lines.Count>0;
   var line=hasTimedLyrics&&index>=0&&index<lyrics.Lines.Count?lyrics.Lines[index]:null;
   string text=!hasTimedLyrics?"暂无歌词":index<0?"前奏 · · ·":
    line==null||string.IsNullOrWhiteSpace(line.OriginalText)?"间奏 · · ·":SingleLineLyric(line.OriginalText);
   string first="",earlier="",next="",later="";
   if(hasTimedLyrics){
    int previous=AdjacentDockLyric(index,-1);
    int following=AdjacentDockLyric(index,1);
    earlier=DockLyricAt(previous);
    next=DockLyricAt(following);
    if(previous>=0)first=DockLyricAt(AdjacentDockLyric(previous,-1));
    if(following>=0)later=DockLyricAt(AdjacentDockLyric(following,1));
   }
   string translation=!dockTranslationActive||line==null||string.IsNullOrWhiteSpace(line.Translation)?"":SingleLineLyric(line.Translation);
   var firstRow=Get<TextBlock>("DockLyricFirst");
   var earlierRow=Get<TextBlock>("DockLyricEarlier");
   var currentRow=Get<TextBlock>("DockLyricCurrent");
   var nextRow=Get<TextBlock>("DockLyricNext");
   var laterRow=Get<TextBlock>("DockLyricLater");
   bool advance=sameTrack&&index>=0&&index==dockLyricIndex+1&&nextRow.Text==text;
   double progress=DockExpansionProgress(Get<Border>("TransportGlass").Height);
   bool animate=!rebuild&&!seeking&&sameTrack&&!dockTranslationActive&&MotionSettings.Enabled&&
    (expanded?progress>=1:progress<=0);
   var viewport=Get<Canvas>("DockLyrics");
   var rows=Get<Grid>("DockLyricRows");
   // The new group's first four rows overlap the old group's last four, including empty end slots.
   bool slide=expanded&&animate&&advance&&earlierRow.Text==first&&currentRow.Text==earlier&&laterRow.Text==next&&
    Math.Abs(viewport.Height-rows.Height)<.1&&!seeking&&
    !Get<PointSlider>("ProgressSlider").PointerDragging&&!Get<PointSlider>("LargeProgress").PointerDragging;
   double previousShift=dockLyricSlide.Y;
   string previousTop=firstRow.Text;
   dockLyricSlide.BeginAnimation(TranslateTransform.YProperty,null);
   outgoingDockLyricSlide.BeginAnimation(TranslateTransform.YProperty,null);
   outgoingDockLyric.BeginAnimation(UIElement.OpacityProperty,null);
   dockLyricTrack=current;dockLyricSheet=lyrics;dockLyricIndex=index;
   firstRow.Text=first;
   earlierRow.Text=earlier;
   laterRow.Text=later;
   var translationRow=Get<TextBlock>("DockLyricTranslation");
   translationRow.Text=translation;
   translationRow.Visibility=translation.Length>0?Visibility.Visible:Visibility.Collapsed;
   UpdateDockLyricViewport(progress);
   SetDockLyric(currentRow,Get<TextBlock>("DockLyricPrevious"),text,!expanded&&animate,advance,false);
   SetDockLyric(nextRow,Get<TextBlock>("DockLyricNextPrevious"),next,!expanded&&animate,advance,advance);
   if(!slide)return;
   const double duration=.29;
   outgoingDockLyric.Text=previousTop;
   outgoingDockLyric.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,1,TimeSpan.FromSeconds(duration)){FillBehavior=FillBehavior.Stop});
   outgoingDockLyricSlide.BeginAnimation(TranslateTransform.YProperty,MotionSettings.To(previousShift,-DockLyricPitch,duration,false));
   dockLyricSlide.BeginAnimation(TranslateTransform.YProperty,MotionSettings.To(DockLyricPitch+previousShift,0,duration,false));
  }
  int AdjacentDockLyric(int index,int direction){
   for(int i=index+direction;i>=0&&i<lyrics.Lines.Count;i+=direction){
    if(!string.IsNullOrWhiteSpace(lyrics.Lines[i].OriginalText))return i;
   }
   return -1;
  }
  string DockLyricAt(int index){
   return index>=0?SingleLineLyric(lyrics.Lines[index].OriginalText):"";
  }
  static string SingleLineLyric(string text){return text.Replace('\r',' ').Replace('\n',' ');}
  static TranslateTransform LyricTranslation(TextBlock text){
   var shift=text.RenderTransform as TranslateTransform;
   if(shift==null||shift.IsFrozen){shift=shift==null?new TranslateTransform():shift.Clone();text.RenderTransform=shift;}return shift;
  }
  static void SetDockLyric(TextBlock front,TextBlock back,string text,bool animate,bool advance,bool suppressOutgoing){
   var incoming=LyricTranslation(front);var outgoing=LyricTranslation(back);double oldY=incoming.Y,oldOpacity=front.Opacity;
   incoming.BeginAnimation(TranslateTransform.YProperty,null);outgoing.BeginAnimation(TranslateTransform.YProperty,null);incoming.Y=outgoing.Y=0;
   back.BeginAnimation(UIElement.OpacityProperty,null);front.BeginAnimation(UIElement.OpacityProperty,null);
   back.Text=front.Text;front.Text=text;front.ToolTip=text;back.Opacity=0;front.Opacity=1;
   if(!animate)return;
   // Promote the preview line into the current line's position. Do not leave a
   // duplicate preview underneath it during the handoff; seeks use a short fade.
   incoming.BeginAnimation(TranslateTransform.YProperty,MotionSettings.To(advance?22:5,0,advance?.34:.22,false));
   if(!suppressOutgoing){outgoing.BeginAnimation(TranslateTransform.YProperty,MotionSettings.To(oldY,advance?-22:-5,.25,false));back.BeginAnimation(UIElement.OpacityProperty,MotionSettings.To(oldOpacity,0,.22,false));}
   front.BeginAnimation(UIElement.OpacityProperty,MotionSettings.To(advance?.35:0,1,.30,false));
  }
  void AdjustLyrics(double offset) {if(current==null||lyrics.Lines.Count==0)return;current.LyricsOffset+=offset;Save();FollowCurrentLyrics();}
  void UpdateLyricPosition() {
   UpdateLyricPosition(ready?player.Position.TotalSeconds:library.Position);
  }
  void UpdateLyricPosition(double position) {
            if(current==null){Get<TextBlock>("LyricsStatus").Text="暂无歌词";UpdateDockLyric(-1);return;}
            string status=lyrics.Lines.Count==0?"暂无歌词":"时间轴歌词";
   if(Math.Abs(current.LyricsOffset)>.01)status+=" · "+(current.LyricsOffset>0?"提前 ":"延后 ")+Math.Abs(current.LyricsOffset).ToString("0.0")+" 秒";
            Get<TextBlock>("LyricsStatus").Text=lyricNotice??status;
   int index=lyrics.At(position+current.LyricsOffset);
   UpdateDockLyric(index);
   if(index!=activeLyric){
    activeLyric=index;
    for(int i=0;i<lyricLabels.Count;i++){lyricLabels[i].Foreground=i==index?ThemePalette.Primary:ThemePalette.Secondary;lyricLabels[i].FontWeight=i==index?FontWeights.Medium:FontWeights.Normal;}
   }else return;
   if(index<0||index>=lyricLabels.Count||DateTime.UtcNow<manualLyricsUntil)return;
   var scroll=Get<ScrollViewer>("LyricsScroll");
   scroll.UpdateLayout();
   double y=lyricLabels[index].TranslatePoint(new Point(),Get<StackPanel>("LyricsRows")).Y;
   double target=Math.Max(0,Math.Min(scroll.ScrollableHeight,y-scroll.ViewportHeight*.35));
            scroll.ScrollToVerticalOffset(target);
  }
    }
}