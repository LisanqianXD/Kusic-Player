using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Kusic {
 public partial class Client {
  // Run after the original local checks have imported and selected their fixture.
  void ExerciseLyrics(Track track){
   var pane=Get<Grid>("NowPlaying");
   Assert(track!=null&&current==track&&!ready&&!playing&&player==null&&window==null&&
      pane.Visibility==Visibility.Hidden,"lyrics-fixture-only");
   var oldText=track.MediaText;
   double oldOffset=track.LyricsOffset,oldPosition=library.Position;
   bool oldPreference=dockTranslationEnabled;
   var dock=Get<ToggleButton>("DockTranslationButton");
   var expand=Get<ToggleButton>("DockLyricsToggle");
   var toggle=Get<Button>("LyricsTranslationButton");
   var currentRow=Get<TextBlock>("DockLyricCurrent");
   var translation=Get<TextBlock>("DockLyricTranslation");
   var next=Get<TextBlock>("DockLyricNext");
   var rows=Get<StackPanel>("LyricsRows");
   var tools=Get<Expander>("LyricsTools");
   bool? wasExpanded=expand.IsChecked;
   bool toolsOpen=tools.IsExpanded;
   try {
    Assert(!dockTranslationEnabled,"lyrics-original-switch-default");
    library.Position=1.8;
    track.MediaText=new VersionText();
    MediaDetails.SetDraft(track,"[offset:+100]\n[00:01.00]原甲\n[00:01.00]译甲\n[00:02.00]原乙\n[00:02.00]译乙\n[00:03.00]原丙");
    LoadLyrics(); Layout();
    Assert(lyrics.Lines.Count==3&&currentRow.Text=="原甲"&&next.Text=="原乙","lyrics-group-same-time");
    Assert(dock.IsEnabled&&toggle.IsEnabled&&dock.IsChecked==false&&translation.Visibility==Visibility.Collapsed&&
       lyricLabels[0].Text=="原甲","lyrics-before-toggle");
    dock.IsChecked=true;
    dock.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    Layout();
    var viewport=Get<Canvas>("DockLyrics");
    var translatedBounds=translation.TransformToAncestor(viewport).TransformBounds(new Rect(translation.RenderSize));
    Assert(dockTranslationActive&&translation.Text=="译甲"&&translation.Visibility==Visibility.Visible&&
      currentRow.Text=="原甲"&&Get<Grid>("DockLyricNextSlot").Opacity==0,"lyrics-compact-two-rows");
    Assert(translatedBounds.Top>=0&&translatedBounds.Bottom<=viewport.ActualHeight+.1&&
      translatedBounds.Width>0&&translatedBounds.Height>0&&
      currentRow.TranslatePoint(new Point(0,currentRow.ActualHeight),viewport).Y<=translatedBounds.Top+.1,
      "lyrics-compact-translation-fits");
    Assert(AutomationProperties.GetName(dock)=="隐藏歌词翻译"&&(string)toggle.Content=="隐藏歌词翻译",
      "lyrics-toggle-labels");
    track.LyricsOffset=.5;UpdateLyricPosition(library.Position);Layout();
    Assert(activeLyric==1&&currentRow.Text=="原乙"&&translation.Text=="译乙"&&
      Get<TextBlock>("LyricsStatus").Text.Contains("提前"),"lyrics-offset-both");
    track.LyricsOffset=0;UpdateLyricPosition(library.Position);
    Assert(activeLyric==0&&currentRow.Text=="原甲"&&translation.Text=="译甲","lyrics-reverse-offset");
    Click(Get<Button>("ArtButton"));Layout();SettleTransition();Layout();
    var first=(Button)rows.Children[0];var label=(TextBlock)first.Content;
    var scroll=Get<ScrollViewer>("LyricsScroll");
    var bounds=label.TransformToAncestor(scroll).TransformBounds(new Rect(label.RenderSize));
    Assert(pane.Visibility==Visibility.Visible&&label.Text=="原甲\n译甲"&&
      label.FontWeight==FontWeights.Medium&&AutomationProperties.GetName(first).Contains("译甲"),
      "lyrics-expanded-bilingual");
    Assert(bounds.Height>label.LineHeight&&bounds.Width>0&&bounds.Top>=-.1&&
      bounds.Bottom<=scroll.ActualHeight+.1&&bounds.Right<=scroll.ActualWidth+.1,"lyrics-expanded-two-lines-fit");
    tools.IsExpanded=true;Layout();
    Click(toggle);Layout();
    Assert(!dockTranslationActive&&dock.IsChecked==false&&translation.Text==""&&label.Text=="原甲"&&
      !AutomationProperties.GetName(first).Contains("译甲")&&Get<Grid>("DockLyricNextSlot").Opacity==1,
      "lyrics-expanded-switch-off");
    Click(toggle);Layout();
    Assert(dockTranslationActive&&label.Text=="原甲\n译甲"&&dock.IsChecked==true,"lyrics-expanded-switch-on");
    Click(Get<Button>("FollowLyricsButton"));Layout();
    Assert(!tools.IsExpanded&&activeLyric==0,"lyrics-follow-button");
    library.Position=3.1;UpdateLyricPosition(library.Position);Layout();
    Assert(activeLyric==2&&translation.Text==""&&translation.Visibility==Visibility.Collapsed&&
      lyricLabels[2].Text=="原丙"&&lyricLabels[2].FontWeight==FontWeights.Medium,"lyrics-no-stale-translation");
    Click(Get<Button>("LargeArtButton"));SettleTransition();Layout();
    library.Position=0;UpdateLyricPosition(library.Position);Layout();
    Assert(currentRow.Text=="前奏 · · ·"&&translation.Text==""&&next.Text=="原甲","lyrics-before-first-cue");
    track.MediaText=new VersionText{original="[00:01]原一\n[00:03]原二\n[00:05]原三",
      translation="[offset:+200]\n[00:01.350]译一\n[00:03.351]译二\n[00:05.20]原三"};
    library.Position=1.1; LoadLyrics();Layout();
    Assert(dockTranslationActive&&translation.Text=="译一"&&lyricLabels[0].Text=="原一\n译一"&&
      lyricLabels[1].Text=="原二"&&lyricLabels[2].Text=="原三","lyrics-separate-150ms-tolerance");
    track.MediaText=new VersionText{original="[00:00]单行"};
    LoadLyrics();Layout();
    Assert(!dock.IsEnabled&&!toggle.IsEnabled&&dock.IsChecked==false&&translation.Text==""&&
      currentRow.Text=="单行"&&lyricLabels[0].Text=="单行"&&expand.IsEnabled,"lyrics-no-translation");
    track.MediaText=new VersionText();LoadLyrics();Layout();
    Assert(currentRow.Text=="暂无歌词"&&!dock.IsEnabled&&!toggle.IsEnabled&&!expand.IsEnabled&&
      !Get<Button>("FollowLyricsButton").IsEnabled&&!Get<Button>("LyricsEarlierButton").IsEnabled&&
      !Get<Button>("LyricsLaterButton").IsEnabled&&!Get<Button>("LyricsResetButton").IsEnabled&&
      Get<Button>("ImportLyricsButton").IsEnabled,"lyrics-empty-controls");
    track.MediaText=new VersionText{draft="[00:99]无效\n[０１:０５]无效\n[01:٠٥]无效\n[00:00.１２]无效"};
    LoadLyrics();
    Assert(lyrics.Lines.Count==0&&!dock.IsEnabled&&!expand.IsEnabled&&translation.Text==""&&
      currentRow.Text=="暂无歌词","lyrics-invalid-cues-stay-disabled");
   } finally {
    if(pane.Visibility==Visibility.Visible){Back();SettleTransition();}
    track.MediaText=oldText;track.LyricsOffset=oldOffset;library.Position=oldPosition;
    dockTranslationEnabled=oldPreference;
    LoadLyrics();expand.IsChecked=wasExpanded;tools.IsExpanded=toolsOpen;Layout();
   }
   Assert(current==track&&track.MediaText==oldText&&library.Position==oldPosition&&
     track.LyricsOffset==oldOffset&&dockTranslationEnabled==oldPreference&&player==null&&!playing,
     "lyrics-restore-fixture");
  }
 }
}