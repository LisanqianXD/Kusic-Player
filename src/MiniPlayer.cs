using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace Kusic {
 public partial class Client {
  MiniPlayerWindow miniPlayer;

  void InitializeMiniPlayer() {
   Get<ToggleButton>("MiniButton").Click+=delegate {ToggleMiniPlayer();};
   if(window!=null)window.Closed+=delegate {if(miniPlayer!=null)miniPlayer.Close();};
  }

  void ToggleMiniPlayer() {
   if(closing||window==null||current==null)return;
   if(miniPlayer!=null){miniPlayer.Close();return;}
   var source=Get<PointSlider>("ProgressSlider");
   var compact=new MiniPlayerWindow(this,source);
   AttachNativeTimelineSlider(compact.Progress);
   compact.Progress.ValueChanged+=delegate {if(!updating)dockLyricSeek=true;};
   miniPlayer=compact;
   compact.Closed+=delegate {
    miniPlayer=null;
    CancelNativeScrub(compact.Progress);
    UpdateMiniPlayerToggle();
   };
   RefreshMiniArt();
   UpdatePlayer();
   compact.Show();
   UpdateMiniPlayerToggle();
  }

  void UpdateMiniPlayerToggle() {
   bool open=miniPlayer!=null;
   var button=Get<ToggleButton>("MiniButton");
   string caption=open?"关闭迷你播放器":"打开迷你播放器";
   button.IsChecked=open;
   button.ToolTip=caption;
   AutomationProperties.SetName(button,caption);
  }

  IEnumerable<PointSlider> PlaybackSliders() {
   yield return Get<PointSlider>("ProgressSlider");
   yield return Get<PointSlider>("LargeProgress");
   if(miniPlayer!=null)yield return miniPlayer.Progress;
  }

  void RefreshMiniArt(){
   if(miniPlayer!=null)miniPlayer.Surface.SetArtwork(current==null?null:TrackArtwork(current,64));
  }
  sealed class MiniPlayerWindow : Window {
   internal readonly MiniSurface Surface;
   internal PointSlider Progress {get{return Surface.Progress;}}
   internal MiniPlayerWindow(Client client,PointSlider source) {
    Title="Kusic 迷你播放器";
    FontFamily=client.window.FontFamily;
    FontSize=client.window.FontSize;
    Width=472;Height=140;
    ShowInTaskbar=false;ShowActivated=false;Owner=client.window;
    WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
    WindowStartupLocation=WindowStartupLocation.CenterOwner;
    AllowsTransparency=true;Background=Brushes.Transparent;
    UseLayoutRounding=true;

    Content=Surface=new MiniSurface(client,source,Close);
    InputFeedback.Attach(this);
    Surface.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
     if(e.LeftButton!=MouseButtonState.Pressed||AncestorControl(e.OriginalSource as DependencyObject))return;
     DragMove();
     e.Handled=true;
    };
    PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
     if(e.Key!=Key.Escape)return;
     Close();
     e.Handled=true;
    };
   }
  }

  sealed class MiniSurface : ContentControl {
   readonly Style buttonStyle;
   readonly Button play,favorite;
   readonly Border artwork;
   internal readonly PointSlider Progress;

   internal MiniSurface(Client client,PointSlider source,Action closeMini) {
    HorizontalContentAlignment=HorizontalAlignment.Stretch;
    VerticalContentAlignment=VerticalAlignment.Stretch;
    buttonStyle=(Style)client.view.FindResource(typeof(Button));
    var surface=new Grid();
    surface.Children.Add(new Border {
     Background=SystemParameters.HighContrast?SystemColors.WindowBrush:ThemePalette.Surface,
     BorderBrush=ThemePalette.Line,BorderThickness=new Thickness(1),CornerRadius=AppTheme.PanelCorner,
     Opacity=SystemParameters.HighContrast?1:.94
    });
    var body=new Grid{Margin=new Thickness(20,12,18,12)};
    body.RowDefinitions.Add(new RowDefinition());
    body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(32)});
    surface.Children.Add(body);

    var header=new Grid();
    header.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(64)});
    header.ColumnDefinitions.Add(new ColumnDefinition());
    header.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2.65,GridUnitType.Star)});
    body.Children.Add(header);
    artwork=new Border {
     Name="MiniArtwork",Width=64,Height=64,CornerRadius=new CornerRadius(AppTheme.ThumbnailRadius),
     VerticalAlignment=VerticalAlignment.Center
    };
    header.Children.Add(artwork);
    var metadata=new StackPanel{Margin=new Thickness(16,0,4,0),VerticalAlignment=VerticalAlignment.Center};
    metadata.Children.Add(FollowText(client.Get<TextBlock>("CurrentTitle"),"MiniTitle",14,ThemePalette.Primary,true));
    var artist=FollowText(client.Get<TextBlock>("CurrentArtist"),"MiniArtist",13,ThemePalette.Secondary);
    artist.Margin=new Thickness(0,3,0,0);
    metadata.Children.Add(artist);
    Grid.SetColumn(metadata,1);header.Children.Add(metadata);

    var actions=new UniformGrid{Rows=1,Columns=4};
    Grid.SetColumn(actions,2);header.Children.Add(actions);
    favorite=ControlButton("MiniFavorite","收藏当前歌曲",null,client.Favorite);
    actions.Children.Add(favorite);
    actions.Children.Add(ControlButton("MiniPrevious","上一首",TransportIcon("previous","#49424B"),()=>client.Next(-1)));
    play=ControlButton("MiniPlay","播放",null,client.Toggle);
    actions.Children.Add(play);
    actions.Children.Add(ControlButton("MiniNext","下一首",TransportIcon("next","#49424B"),()=>client.Next(1)));

    var controls=new DockPanel{LastChildFill=true};
    Grid.SetRow(controls,1);body.Children.Add(controls);
    var clock=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
    clock.Children.Add(FollowText(client.Get<TextBlock>("ElapsedText"),"MiniElapsed",11,ThemePalette.Secondary));
    clock.Children.Add(new TextBlock{Text=" / ",FontSize=11,Foreground=ThemePalette.Secondary});
    clock.Children.Add(FollowText(client.Get<TextBlock>("DurationText"),"MiniDuration",11,ThemePalette.Secondary));
    var status=FollowText(client.Get<TextBlock>("DockPlaybackStatus"),"MiniPlaybackStatus",11,ThemePalette.Secondary);
    status.SetBinding(VisibilityProperty,new Binding("Visibility"){Source=client.Get<TextBlock>("DockPlaybackStatus")});
    clock.SetBinding(VisibilityProperty,new Binding("Visibility"){Source=client.Get<StackPanel>("DockPlaybackClock")});
    var clockRegion=new Grid{VerticalAlignment=VerticalAlignment.Center,MaxWidth=100};
    clockRegion.Children.Add(clock);clockRegion.Children.Add(status);
    DockPanel.SetDock(clockRegion,Dock.Left);controls.Children.Add(clockRegion);
    Progress=new PointSlider {
     Name="MiniProgress",Style=(Style)client.view.FindResource(typeof(PointSlider)),
     Minimum=source.Minimum,Maximum=source.Maximum,Value=source.Value,
     Margin=new Thickness(8,0,4,0)
    };
    Progress.SetBinding(IsEnabledProperty,new Binding("IsEnabled"){Source=source});
    AutomationProperties.SetName(Progress,"播放进度");
    controls.Children.Add(Progress);

    var close=ControlButton("MiniClose","关闭迷你播放器",UtilityIcon("cancel","#505662"),closeMini);
    close.Width=28;close.Height=26;
    close.HorizontalAlignment=HorizontalAlignment.Right;
    close.VerticalAlignment=VerticalAlignment.Top;
    close.Margin=new Thickness(0,4,7,0);
    surface.Children.Add(close);
    Content=surface;
   }

   Button ControlButton(string name,string caption,FrameworkElement icon,Action action) {
    var button=new Button {
     Name=name,Style=buttonStyle,Content=icon,Padding=new Thickness(0),
     Width=38,Height=38,VerticalAlignment=VerticalAlignment.Center
    };
    LabelButton(button,caption);
    button.Click+=delegate {action();};
    return button;
   }

   static void LabelButton(Button button,string caption) {
    button.ToolTip=caption;
    AutomationProperties.SetName(button,caption);
   }

   static TextBlock FollowText(TextBlock source,string name,double size,Brush color,bool bold=false) {
    var text=new TextBlock {
     Name=name,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
     Foreground=color,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis
    };
    text.SetBinding(TextBlock.TextProperty,new Binding("Text"){Source=source});
    text.SetBinding(ToolTipProperty,new Binding("Text"){Source=source});
    return text;
   }

   internal void SetPlayback(string playIcon,string playLabel,bool cancelAutoplay,Track track) {
    play.Content=cancelAutoplay?UtilityIcon("cancel","#38383D"):TransportIcon(playIcon,"#38383D");
    LabelButton(play,playLabel);
    play.IsEnabled=track!=null;
    bool selected=track!=null&&track.Favorite;
    favorite.IsEnabled=track!=null;
    favorite.Content=FluentIcons.Create(selected?"heart_filled":"heart",selected?AppTheme.Accent:"#6D6D73",26);
    LabelButton(favorite,selected?"取消收藏":"收藏当前歌曲");
   }

   internal void SetArtwork(FrameworkElement cover) {artwork.Child=cover;}
  }
 }
}
