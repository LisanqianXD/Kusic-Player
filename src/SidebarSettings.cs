using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace Kusic {
 public partial class Client {
  bool sidebarSettingsOpen;
  int sidebarSettingsGeneration;
  readonly ScaleTransform settingsReveal=new ScaleTransform(1,0);
  DispatcherTimer automaticAppearanceTimer;
  Button settingsOrigin;
  static FrameworkElement SettingsGear(string color){
   var glyph=Geometry.Parse("M10,2 L14,2 L14.6,4.5 L16.3,5.2 L18.5,3.9 L21.1,6.5 L19.8,8.7 L20.5,10.4 L23,11 L23,14 L20.5,14.6 L19.8,16.3 L21.1,18.5 L18.5,21.1 L16.3,19.8 L14.6,20.5 L14,23 L10,23 L9.4,20.5 L7.7,19.8 L5.5,21.1 L2.9,18.5 L4.2,16.3 L3.5,14.6 L1,14 L1,11 L3.5,10.4 L4.2,8.7 L2.9,6.5 L5.5,3.9 L7.7,5.2 L9.4,4.5 Z M15.8,12.5 A3.8,3.8 0 1 1 8.2,12.5 A3.8,3.8 0 1 1 15.8,12.5 Z");
   glyph.Freeze();
   var paper=new Canvas{Width=28,Height=28};
   var path=new System.Windows.Shapes.Path{Data=glyph,Stroke=Ink(color),StrokeLineJoin=PenLineJoin.Round,StrokeThickness=1.65};
   Canvas.SetLeft(path,2);Canvas.SetTop(path,1.5);paper.Children.Add(path);
   return new Viewbox{Width=20,Height=20,Child=paper,IsHitTestVisible=false};
  }
  void InitializeSidebarSettings(){
   var panel=Get<Grid>("SidebarSettingsPanel");
   Get<TextBlock>("SidebarVersion").Text="V"+typeof(Client).Assembly.GetName().Version.ToString(3);
   var face=Get<Border>("SidebarMenuFace");
   face.CornerRadius=new CornerRadius(0,0,AppTheme.MainWindowRadius,AppTheme.MainWindowRadius);
   face.Background=SystemParameters.HighContrast?SystemColors.WindowBrush:ThemePalette.Surface;
   face.BorderBrush=SystemParameters.HighContrast?SystemColors.WindowTextBrush:ThemePalette.Line;
   face.BorderThickness=new Thickness(1,0,1,1);
   if(!SystemParameters.HighContrast)
    panel.Children.Insert(0,WorkspaceShadow(face.CornerRadius,face.Background,12,4,.26,270));
   var clip=new RectangleGeometry{Transform=settingsReveal};panel.Clip=clip;
   var button=Get<Button>("SettingsButton");
   Get<ContentControl>("BrandLogo").Content=FluentIcons.Create("music",AppTheme.Accent,38);
   var heading=Get<Button>("SettingsHeading");
   StyleSidebarRow(heading,"设置","music",false,false);
   var label=(StackPanel)heading.Content;
   var gear=SettingsGear("#68686E");
   gear.Margin=new Thickness(0,0,12,0);
   label.Children.RemoveAt(0);label.Children.Insert(0,gear);
   heading.Click+=delegate{ToggleSidebarSettings(heading);};
   button.Click+=delegate{ToggleSidebarSettings(button);};
   Get<Button>("SidebarSideButton").Click+=delegate{MoveSidebar(!library.SidebarOnRight);};
   view.PreviewMouseDown+=delegate{
    if(sidebarSettingsOpen&&!panel.IsMouseOver&&!button.IsMouseOver&&!heading.IsMouseOver)SetSidebarSettings(false,false);
   };
   Get<Button>("CloseSettingsButton").Click+=delegate{SetSidebarSettings(false);};
   panel.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape){SetSidebarSettings(false);e.Handled=true;}};
   panel.SizeChanged+=delegate{
    clip.Rect=new Rect(-10,0,panel.ActualWidth+20,panel.ActualHeight+12);
   };
   InitializeLocalMusicActions();
   Get<Button>("ThemeButton").Click+=delegate{SetLocalTheme(ThemePalette.Dark?"light":"dark");};
   Get<Button>("AutomaticThemeButton").Click+=delegate{SetLocalTheme(library.ThemeMode=="auto"?ThemePalette.Mode:"auto");};
   automaticAppearanceTimer=new DispatcherTimer(DispatcherPriority.Background,view.Dispatcher);
   automaticAppearanceTimer.Tick+=delegate{RefreshAutomaticAppearance(DateTime.Now);};
   if(window!=null){
    window.Activated+=delegate{RefreshAutomaticAppearance(DateTime.Now);};
    window.Closed+=delegate{automaticAppearanceTimer.Stop();};
   }
   RefreshAutomaticAppearance(DateTime.Now);
   RefreshSidebarSettings();
  }
  void InitializeLocalMusicActions(){
   var heading=Get<Button>("ServicesHeading");
   StyleSidebarRow(heading,"音乐服务","music",false,false);
   var arrow=FluentIcons.Create("down","#68686E",14);
   arrow.Margin=new Thickness(8,0,0,0);arrow.RenderTransformOrigin=new Point(.5,.5);
   ((StackPanel)heading.Content).Children.Add(arrow);
   var actions=Get<QuietScrollViewer>("ServicesScroll");
   heading.Click+=delegate{
    bool show=actions.Visibility!=Visibility.Visible;
    actions.Visibility=show?Visibility.Visible:Visibility.Collapsed;
    arrow.RenderTransform=new RotateTransform(show?180:0);
    AutomationProperties.SetName(heading,show?"收起音乐服务":"展开音乐服务，导入本地音乐或歌词");
   };
   LinkSidebarAction("SidebarImportMusic","ImportButton");
   LinkSidebarAction("SidebarImportLyrics","ImportLyricsButton");
  }
  void LinkSidebarAction(string name,string target){
   var action=Get<Button>(name);var owner=Get<Button>(target);
   action.SetBinding(UIElement.IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=owner});
   action.Click+=delegate{
    if(owner.IsEnabled)owner.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
   };
  }
  void ToggleSidebarSettings(Button source){
   if(!sidebarSettingsOpen)settingsOrigin=source;
   SetSidebarSettings(!sidebarSettingsOpen);
  }
  void SetLocalTheme(string mode){
   library.ThemeMode=mode;
   ThemePalette.Apply(mode,view.IsVisible);
   RefreshAutomaticAppearance(DateTime.Now);
   Save();RefreshSidebarPlaylists();Render();UpdatePlayer();
  }
  void RefreshAutomaticAppearance(DateTime localTime){
   if(library.ThemeMode!="auto"){
    automaticAppearanceTimer.Stop();
    return;
   }
   string effective=ThemePalette.ResolveMode(library.ThemeMode,localTime);
   if(ThemePalette.Mode!=effective){ThemePalette.Apply(effective,view.IsVisible);RefreshSidebarSettings();}
   // Wake at the next change and recheck periodically for clock jumps or resume from sleep.
   var delay=ThemePalette.NextAutomaticChange(localTime)-localTime;
   automaticAppearanceTimer.Interval=TimeSpan.FromMilliseconds(Math.Max(1,Math.Min(30000,delay.TotalMilliseconds)));
   automaticAppearanceTimer.Start();
  }
  void RefreshSidebarSettings(){
   bool automatic=library.ThemeMode=="auto";
   var theme=Get<Button>("ThemeButton");
   theme.Content=ThemePalette.Dark?"外观 · 深色":"外观 · 浅色";
   theme.ToolTip=ThemePalette.Dark?"切换为浅色":"切换为深色";
   AutomationProperties.SetName(theme,theme.Content+"，"+theme.ToolTip);
   var auto=Get<Button>("AutomaticThemeButton");
   auto.Content=automatic?"停止按时段切换":"按时段切换";
   AutomationProperties.SetName(auto,auto.Content+"，上午 8 点至晚上 6 点使用浅色，其他时间使用深色");
   bool right=library.SidebarOnRight;
   var button=Get<Button>("SidebarSideButton");
   string action=right?"移到左侧":"移到右侧";
   button.Content="侧栏"+action;
   System.Windows.Automation.AutomationProperties.SetName(button,"将侧边栏"+action);
  }
  void MoveSidebar(bool right){
   if(library.SidebarOnRight==right)return;
   library.SidebarOnRight=right;ApplySidebarSide(view.IsVisible);RefreshSidebarSettings();
   Save();
  }
  void JoinSettingsHeader(bool joined){
   var header=Get<Border>("BrandCard");
   double radius=AppTheme.MainWindowRadius;
   header.CornerRadius=joined?new CornerRadius(radius,radius,0,0):new CornerRadius(radius);
   header.BorderThickness=new Thickness(1,1,1,joined?0:1);
   // Reserve the original border pixel so the logo keeps its vertical center.
   header.Padding=new Thickness(0,0,0,joined?1:0);
  }
  void SetSidebarSettings(bool open,bool restoreFocus=true){
   var panel=Get<Grid>("SidebarSettingsPanel");var navigation=Get<Grid>("SidebarNavigationArea");var button=Get<Button>("SettingsButton");
   int generation=++sidebarSettingsGeneration;sidebarSettingsOpen=open;
   string label=open?"收起快捷设置，返回导航":"打开快捷设置";
   button.ToolTip=label;System.Windows.Automation.AutomationProperties.SetName(button,label);
   if(open)JoinSettingsHeader(true);
   double from=settingsReveal.ScaleY,to=open?1:0;
   settingsReveal.BeginAnimation(ScaleTransform.ScaleYProperty,null);settingsReveal.ScaleY=to;
   KeyboardNavigation.SetTabNavigation(navigation,open?KeyboardNavigationMode.None:KeyboardNavigationMode.Continue);
   panel.Visibility=Visibility.Visible;
   Get<Grid>("SidebarFooter").IsHitTestVisible=open;
   panel.IsHitTestVisible=open;
   if(open){if(settingsOrigin!=null&&settingsOrigin.IsKeyboardFocused)Get<Button>("ThemeButton").Focus();}
   else if(restoreFocus&&window!=null)(settingsOrigin??button).Focus();
   Action finish=delegate{
    if(generation!=sidebarSettingsGeneration||open)return;
    panel.Visibility=Visibility.Hidden;
    JoinSettingsHeader(false);
   };
   double distance=Math.Abs(to-from);
   if(!view.IsVisible||!MotionSettings.Enabled||distance<.001){finish();return;}
   var reveal=MotionSettings.To(from,to,(open?.32:.24)*Math.Max(.4,distance),false);
   reveal.Completed+=delegate{finish();};
   settingsReveal.BeginAnimation(ScaleTransform.ScaleYProperty,reveal,HandoffBehavior.SnapshotAndReplace);
  }
 }
}
