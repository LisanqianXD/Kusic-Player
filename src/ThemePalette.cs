using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Kusic {
 // Shared semantic brushes update existing controls without rebuilding pages.
 // A bound color keeps brushes unfrozen when WPF seals a control template.
 public static class ThemePalette {
  const int DaylightStartHour=8, NightStartHour=18;
  public sealed class ColorSlot:INotifyPropertyChanged {
   Color color;
   public Color Color {get{return color;}set{color=value;if(PropertyChanged!=null)PropertyChanged(this,new PropertyChangedEventArgs("Color"));}}
   public event PropertyChangedEventHandler PropertyChanged;
  }
  static readonly Dictionary<string,ColorSlot> slots=new Dictionary<string,ColorSlot>();
  static readonly Dictionary<string,SolidColorBrush> brushes=new Dictionary<string,SolidColorBrush>();
  static readonly Dictionary<string,string> legacy=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  public static string Mode {get;private set;}
  public static bool Dark {get{return Mode!="light";}}
  static ThemePalette(){
   Register("Primary","#1D1D1F #242326 #242426 #302A32 #30333B #373A42 #38383D #3A3A3C #3E3741 #3E444E #46464C #49424B #4C4853 #FFFFFF #F5F5F7");
   Register("Secondary","#505662 #62626B #62626C #62626A #626773 #65616A #66666F #68636D #68686E #686872 #686D78 #6A6D77 #6B6870 #6B6572 #6D6D73 #6D727C #6E6E73 #716772 #72727A #737078 #73737C #797D87 #85818C #85858F #A7A2B0 #AAA5B3 #BEB8C4 #C4BECE #C5C1CE #CBC6D0 #D3CDD8 #D4CDD7 #DDD8E2");
   Register("Canvas","#FBFBFD #FAF9F7 #FAFAFC #FAFAFD");
   Register("Surface","#F8F9FC #E8F8F9FC #C828292E");
   Register("Raised","#F0F0F5 #F2F2F7 #EEEFF4 #EDEDF3");
   Register("Line","#D3D8E1 #DFE1E8 #E5E4EB #E6E7EC #E7E7ED #E9E8EF #ECECF1");
   Register("Accent",AppTheme.Accent+" "+AppTheme.AccentOnDark+" #1764C0 #1681F5 #91C5FF");
   Register("AccentSoft",AppTheme.AccentSoft+" #E8F1FC #161764C0");
   Register("Success","#16834A");Register("Warning","#FBE2AE");
   Apply("light",false);
  }
  static void Register(string role,string colors){foreach(string color in colors.Split(' '))legacy[color]=role;}
  public static string Normalize(string mode){return mode=="dark"||mode=="auto"||mode=="album"?mode:"light";}
  internal static string ResolveMode(string mode,DateTime localTime){
   mode=Normalize(mode);
   if(mode!="auto")return mode;
   return localTime.Hour>=DaylightStartHour&&localTime.Hour<NightStartHour?"light":"dark";
  }
  internal static DateTime NextAutomaticChange(DateTime localTime){
   var morning=localTime.Date.AddHours(DaylightStartHour);
   var evening=localTime.Date.AddHours(NightStartHour);
   if(localTime<morning)return morning;
   return localTime<evening?evening:morning.AddDays(1);
  }
  static Color Hex(string value){return (Color)ColorConverter.ConvertFromString(value);}
  public static Color ColorOf(string role){return slots[role].Color;}
  public static SolidColorBrush Brush(string role){return brushes[role];}
  public static Brush Ink(string color){string role;if(legacy.TryGetValue(color,out role))return Brush(role);return new SolidColorBrush(Hex(color));}
  public static void BindColor(DependencyObject target,DependencyProperty property,string role){BindingOperations.SetBinding(target,property,new Binding("Color"){Source=slots[role],Mode=BindingMode.OneWay});}
  public static Brush Canvas {get{return Brush("Canvas");}}
  public static Brush Surface {get{return Brush("Surface");}}
  public static Brush Raised {get{return Brush("Raised");}}
  public static Brush Primary {get{return Brush("Primary");}}
  public static Brush Secondary {get{return Brush("Secondary");}}
  public static Brush Muted {get{return Brush("Muted");}}
  public static Brush Line {get{return Brush("Line");}}
  public static Brush Accent {get{return Brush("Accent");}}
  public static Brush AccentSoft {get{return Brush("AccentSoft");}}
  public static Brush Hover {get{return Brush("Hover");}}
  public static Brush Pressed {get{return Brush("Pressed");}}
  public static Brush Slider {get{return Brush("Slider");}}
  public static Brush Track {get{return Brush("Track");}}
  public static Brush Focus {get{return Brush("Focus");}}
  public static Brush Notice {get{return Brush("Notice");}}
  public static Brush OnNotice {get{return Brush("OnNotice");}}
  public static void Apply(string mode,bool animate){Apply(mode,null,animate);}
  internal static void Apply(string mode,Color? cover,bool animate){
   Mode=ResolveMode(mode,DateTime.Now);bool dark=Dark;
   ApplySurfaces(Mode=="album"?cover:null,animate);
   Set("Primary",Hex(dark?"#F2F2F2":"#333333"),animate);Set("Secondary",Hex(dark?"#D0D0D0":"#606060"),animate);Set("Muted",Hex(dark?"#BEBEBE":"#686868"),animate);
   Set("Line",Hex(dark?"#535353":"#D6D6D6"),animate);Set("Accent",Hex(dark?AppTheme.AccentOnDark:"#4A4A4A"),animate);
   Set("AccentSoft",Hex(dark?"#383838":AppTheme.AccentSoft),animate);
   Set("Hover",Hex(dark?"#18FFFFFF":"#14000000"),animate);Set("Pressed",Hex(dark?"#2BFFFFFF":"#28000000"),animate);
   Set("Slider",Hex(dark?"#C7C7C7":"#808080"),animate);Set("Track",Hex(dark?"#6C6C6C":"#D4D4D4"),animate);Set("Focus",Hex(dark?"#D6D6D6":"#4A4A4A"),animate);
   Set("Success",Hex(dark?"#52D68D":"#16834A"),animate);Set("Warning",Hex(dark?"#574527":"#FBE2AE"),animate);
   Set("Notice",Hex(dark?"#F0F0F0":"#2D2D2D"),animate);Set("OnNotice",Hex(dark?"#252525":"#FFFFFF"),animate);Set("Glow",Hex(dark?"#0CFFFFFF":"#24FFFFFF"),animate);
   Set("DiscoveryGold",Hex(dark?"#E7BA86":"#8A4E1D"),animate);
   Set("DiscoverySea",Hex(dark?"#A2CDD0":"#287173"),animate);
  }
  internal static void UpdateCoverColor(Color? cover,bool animate){
   if(Mode=="album")ApplySurfaces(cover,animate);
  }
  static void ApplySurfaces(Color? cover,bool animate){
   bool dark=Dark;
   var film=Hex(dark?"#33222222":"#45F5F5F5");
   var canvas=Hex(dark?"#181818":"#F7F7F7");
   var surface=Hex(dark?"#242424":"#FCFCFC");
   var raised=Hex(dark?"#303030":"#EEEEEE");
   if(cover.HasValue){
    film=Mix(film,cover.Value,.20);
    canvas=Mix(canvas,cover.Value,.22);
    surface=Mix(surface,cover.Value,.18);
    raised=Mix(raised,cover.Value,.14);
    const float maxPanelLuminance=.032f;
    float luminance=.2126f*surface.ScR+.7152f*surface.ScG+.0722f*surface.ScB;
    if(luminance>maxPanelLuminance){
     float shade=maxPanelLuminance/luminance;
     surface=Color.FromScRgb(surface.ScA,surface.ScR*shade,surface.ScG*shade,surface.ScB*shade);
    }
   }
   Set("WorkspaceFilm",film,animate);
   Set("Canvas",canvas,animate);Set("Surface",surface,animate);Set("Raised",raised,animate);
  }
  static Color Mix(Color surface,Color tint,double amount){
   return Color.FromArgb(surface.A,
    (byte)Math.Round(surface.R+(tint.R-surface.R)*amount),
    (byte)Math.Round(surface.G+(tint.G-surface.G)*amount),
    (byte)Math.Round(surface.B+(tint.B-surface.B)*amount));
  }
  static void Set(string role,Color color,bool animate){
   ColorSlot slot;SolidColorBrush brush;
   if(!slots.TryGetValue(role,out slot)){slot=new ColorSlot{Color=color};slots[role]=slot;brush=new SolidColorBrush();BindColor(brush,SolidColorBrush.ColorProperty,role);brushes[role]=brush;return;}
   brush=brushes[role];Color from=brush.Color;brush.BeginAnimation(SolidColorBrush.ColorProperty,null);slot.Color=color;
   if(animate&&MotionSettings.Enabled&&from!=color)brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(from,color,TimeSpan.FromMilliseconds(320)){FillBehavior=FillBehavior.Stop});
  }
 }
}
