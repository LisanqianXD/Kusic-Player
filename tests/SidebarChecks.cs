using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Kusic {
 public partial class Client {
  void ExerciseSidebar(){
   Assert(window==null && player==null && current==null && !sidebarSettingsOpen,"sidebar-fixture");
   var panel=Get<Grid>("SidebarSettingsPanel");
   var nav=Get<Grid>("SidebarNavigationArea");
   var brand=Get<Button>("SettingsButton");
   var logo=Get<ContentControl>("BrandLogo");
   var settings=Get<Button>("SettingsHeading");
   var side=Get<Button>("SidebarSideButton");
   var music=Get<Button>("ServicesHeading");
   var local=Get<QuietScrollViewer>("ServicesScroll");
   var import=Get<Button>("ImportButton");
   var sidebarImport=Get<Button>("SidebarImportMusic");
   var sidebarLyrics=Get<Button>("SidebarImportLyrics");
   var theme=Get<Button>("ThemeButton");
   var automatic=Get<Button>("AutomaticThemeButton");
   var oldMode=library.ThemeMode;bool oldDark=ThemePalette.Dark,oldSide=library.SidebarOnRight;
   string oldSection=section;
   Layout();
   Assert(logo.Width==38 && logo.Height==38 && logo.Content is Viewbox,"sidebar-vector-note");
   var gear=((StackPanel)settings.Content).Children[0] as Viewbox;
   Assert(gear!=null && gear.Width==20 && gear.Child is Canvas,"sidebar-vector-gear");
   Assert(panel.Visibility==Visibility.Hidden && local.Visibility==Visibility.Collapsed,"sidebar-start-closed");
   Click(music);Layout();
   Assert(local.Visibility==Visibility.Visible && sidebarImport.IsEnabled && !sidebarLyrics.IsEnabled,"sidebar-local-music-empty");
   import.IsEnabled=false;
   Assert(!sidebarImport.IsEnabled,"sidebar-import-follows-busy");
   import.IsEnabled=true;
   Assert(sidebarImport.IsEnabled && !sidebarLyrics.IsEnabled,"sidebar-import-restored");
   Click(music);Layout();
   Assert(local.Visibility==Visibility.Collapsed && section==oldSection,"sidebar-local-collapse");
   Click(brand);Layout();
   Assert(sidebarSettingsOpen && panel.Visibility==Visibility.Visible && panel.IsHitTestVisible,"sidebar-open-from-brand");
   Assert(KeyboardNavigation.GetTabNavigation(nav)==KeyboardNavigationMode.None &&
    KeyboardNavigation.GetTabNavigation(panel)==KeyboardNavigationMode.Cycle,"sidebar-tab-scope");
   Assert(panel.ActualHeight>0 && Get<Border>("BrandCard").CornerRadius.BottomLeft==0,"sidebar-attached-sheet");
   Click(theme);Layout();
   Assert(ThemePalette.Dark!=oldDark && !unsaved && section==oldSection,"sidebar-theme-direct");
   Click(automatic);
   Assert(library.ThemeMode=="auto" && automaticAppearanceTimer.IsEnabled,"sidebar-clock-start");
   DateTime day=new DateTime(2026,12,31);
   RefreshAutomaticAppearance(day.AddHours(8).AddSeconds(-1));
   Assert(ThemePalette.Dark,"sidebar-before-eight");
   RefreshAutomaticAppearance(day.AddHours(8));
   Assert(!ThemePalette.Dark && theme.Content.ToString().Contains("浅色"),"sidebar-eight");
   RefreshAutomaticAppearance(day.AddHours(18));
   Assert(ThemePalette.Dark && theme.Content.ToString().Contains("深色"),"sidebar-eighteen");
   Click(automatic);
   Assert(library.ThemeMode=="dark" && !automaticAppearanceTimer.IsEnabled,"sidebar-clock-stop");
   Click(side);Layout();
   var sidebar=Get<Border>("SidebarGlass");
   Assert(library.SidebarOnRight!=oldSide && Grid.GetColumn(sidebar)==(oldSide?0:2) &&
    Grid.GetColumn(mainPane)==(oldSide?2:0) && !unsaved,"sidebar-opposite-edge");
   Assert(AutomationProperties.GetName(side).Contains(oldSide?"右侧":"左侧"),"sidebar-return-label");
   Click(side);Layout();
   Assert(library.SidebarOnRight==oldSide && Grid.GetColumn(sidebar)==(oldSide?2:0),"sidebar-original-edge");
   SetLocalTheme(oldMode);
   Click(Get<Button>("CloseSettingsButton"));Layout();
   Assert(!sidebarSettingsOpen && !panel.IsHitTestVisible &&
    KeyboardNavigation.GetTabNavigation(nav)==KeyboardNavigationMode.Continue,"sidebar-close-button");
   Click(settings);Layout();
   Assert(sidebarSettingsOpen && panel.Visibility==Visibility.Visible && settingsOrigin==settings,"sidebar-open-from-gear");
   Click(brand);Layout();
   Assert(!sidebarSettingsOpen && panel.Visibility==Visibility.Hidden && Get<Border>("BrandCard").CornerRadius.BottomLeft==AppTheme.MainWindowRadius,"sidebar-close-from-brand");
   Assert(library.ThemeMode==oldMode && ThemePalette.Dark==oldDark && section==oldSection &&
    !unsaved && player==null && current==null && !playing && !wanted,"sidebar-state-restored");
  }
 }
}
