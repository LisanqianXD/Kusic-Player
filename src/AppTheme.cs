using System.Windows;
using System.Windows.Media;

namespace Kusic {
 // Shared accent palette for native code and XAML resources.
 public static class AppTheme {
  public const double WorkspaceInset = 10, MainWindowRadius = 6;
  public const double WorkspaceRadius = MainWindowRadius + WorkspaceInset;
  public const double IslandGap = 20, SidebarWidth = 160;
  public const double QueueBarWidth = 104, QueueBarHeight = 46;
  public const double ExpandedPlayerHeaderHeight = 68;
  public const double DockCardWidth = 500, DockCoverSize = 64, ExpandedDockCoverSize = 76;
  public const double SidebarChildFontSize = 13, SidebarChildHeight = 40;
  public static Thickness SidebarMargin { get { return new Thickness(IslandGap,IslandGap,0,IslandGap); } }
  public static Thickness DockMargin { get { return new Thickness(IslandGap,0,IslandGap,IslandGap); } }
  public static Thickness ExpandedPlayerMargin { get { return new Thickness(IslandGap); } }
  public static Thickness ContentMargin { get { return new Thickness(IslandGap+20,20,IslandGap+6,20); } }
  public static GridLength IslandGutter { get { return new GridLength(IslandGap); } }
  public const double PanelRadius = 16, WindowRadius = PanelRadius + IslandGap, ControlRadius = 10, ThumbnailRadius = 6;
  public static CornerRadius InsetCorner(CornerRadius radius,double inset){return new CornerRadius(System.Math.Max(0,radius.TopLeft-inset),System.Math.Max(0,radius.TopRight-inset),System.Math.Max(0,radius.BottomRight-inset),System.Math.Max(0,radius.BottomLeft-inset));}
  public static CornerRadius WindowCorner { get { return new CornerRadius(WindowRadius); } }
  public static CornerRadius PanelCorner { get { return new CornerRadius(PanelRadius); } }
  public static CornerRadius ControlCorner { get { return new CornerRadius(ControlRadius); } }
  public static CornerRadius FocusCorner { get { return new CornerRadius(ControlRadius + 2); } }
  public static double ArtworkRadius(double size) { return size <= 64 ? ThumbnailRadius : size <= 120 ? ControlRadius : PanelRadius; }
  public static Color ShadowColor { get { return Color.FromRgb(34,34,34); } }
  public const double AmbientShadowBlur = 22, AmbientShadowDepth = 0, AmbientShadowOpacity = .18;
  public const double ContactShadowBlur = 6, ContactShadowDepth = 2, ContactShadowOpacity = .12;
  public const string Accent = "#272727";
  public const string AccentSoft = "#E9E9E9";
  public const string AccentOnDark = "#E4E4E4";
 }
}
