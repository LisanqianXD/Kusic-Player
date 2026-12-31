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

namespace Kusic {
 public partial class Client {
  const int RecommendedColumns = 4, WideRecommendedColumns = 5, MaxRecommendedColumns = 6;
  const int PersonalColumns = 6, WidePersonalColumns = 8, MaxPersonalColumns = 16;
  const double MaxRecommendedCover = 360, MaxPersonalCover = 216, HomeCardGap = 12;
  sealed class HomePlaylist {
   public string Id,Name,Source,Description;
   public bool Personal;
   public int? Count;
   public List<Track> Tracks;
  }
  HomePlaylist homeDetail;
  bool IsHomeLanding {get{return section=="首页" && query.Length==0 && homeDetail==null;}}
  static TextBlock HomeLabel(string value,double size,bool strong=false){
   var label=Text(value,size,strong?"#242426":"#686872");label.FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal;
   label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;return label;
  }
  static void LabelAction(Button button,string name){AutomationProperties.SetName(button,name);button.ToolTip=name;}
  void UpdateHomeGreeting(DateTime now){
   Get<TextBlock>("SectionHeading").Text=now.Hour>=5 && now.Hour<11?"早上好":now.Hour>=11 && now.Hour<14?"中午好":now.Hour>=14 && now.Hour<18?"下午好":"晚上好";
  }
  TextBlock HomeSection(string name){
   var heading=HomeLabel(name,20,true);heading.Margin=new Thickness(0,0,0,10);return heading;
  }
  UniformGrid HomeShelf(int columns,double bottomMargin){
   // The half gutters between neighbors add up to one gap. Cancel the outer halves at both edges.
   return new UniformGrid{Columns=columns,UseLayoutRounding=false,Margin=new Thickness(-HomeCardGap/2,0,-HomeCardGap/2,bottomMargin)};
  }
  static int RecommendedShelfColumns(double width,int previous) {
   // Keep a little hysteresis while resizing around the column breakpoints.
   return width>=(previous==MaxRecommendedColumns?1840:1900)?MaxRecommendedColumns:
    width>=(previous>=WideRecommendedColumns?1264:1328)?WideRecommendedColumns:RecommendedColumns;
  }
  static int PersonalShelfColumns(double width) {
   if (width<1328) return PersonalColumns;
   return Math.Min(MaxPersonalColumns,Math.Max(WidePersonalColumns,(int)((width+HomeCardGap)/MaxPersonalCover)));
  }
  static void FitHomeShelf(UniformGrid shelf,double width,int columns,double coverLimit) {
   shelf.Columns=columns;
   if(width<=0||double.IsNaN(width)||double.IsInfinity(width))return;
   shelf.HorizontalAlignment=HorizontalAlignment.Left;
   shelf.Width=Math.Min(width+HomeCardGap,columns*(coverLimit+HomeCardGap));
  }
  static void LayoutPersonalShelf(UniformGrid shelf,double width) {
   FitHomeShelf(shelf,width,PersonalShelfColumns(width),MaxPersonalCover);
  }
  double AvailableHomeShelfWidth(){return Math.Max(240,view.ActualWidth-274);}
  void RenderHome(StackPanel host){
   UpdateHomeGreeting(DateTime.Now);
   host.Children.Add(HomeSection("我的歌单"));
   var shelf=HomeShelf(PersonalColumns,24);
   LayoutPersonalShelf(shelf,host.ActualWidth>0?host.ActualWidth:AvailableHomeShelfWidth());
   SizeChangedEventHandler resize=delegate{LayoutPersonalShelf(shelf,host.ActualWidth);};
   shelf.Loaded+=delegate{host.SizeChanged+=resize;LayoutPersonalShelf(shelf,host.ActualWidth);};
   shelf.Unloaded+=delegate{host.SizeChanged-=resize;};
   foreach(var p in library.Playlists.Take(PersonalColumns-1))shelf.Children.Add(HomeCard(LocalPlaylistDetail(p),true));
   shelf.Children.Add(NewPlaylistCard());
   host.Children.Add(shelf);
   if(library.Playlists.Count>=PersonalColumns)host.Children.Add(Button("查看全部歌单",()=>Navigate("我的歌单")));
   host.Children.Add(HomeSection("最近添加"));
   RenderSongList(host);
  }
  void RenderHomeDetail(StackPanel host){
   var actions=new WrapPanel{Margin=new Thickness(0,0,0,16)};
   string id=homeDetail.Id;
   actions.Children.Add(Button("播放全部",PlayAllVisibleSongs));
   var edit=PlaylistCoverEdit(homeDetail);
   if(edit!=null){
    actions.Children.Add(Button("更换封面",()=>SelectCover(edit)));
    if(!string.IsNullOrEmpty(edit.Old))actions.Children.Add(Button("恢复原封面",()=>CommitCover(edit,null)));
   }
   actions.Children.Add(Button("重命名",()=>RenamePlaylist(id)));
   actions.Children.Add(Button("删除歌单",()=>ConfirmDeletePlaylist(id)));
   host.Children.Add(actions);
   RenderSongList(host);
  }
  void ViewHomeList(HomePlaylist list){NavigatePage("我的歌单",list);}
  static BitmapSource CoverBitmap(string path,double size) {
   using(var input=File.OpenRead(DesktopPaths.LocalFile(path))){
    var frame=InspectCover(input,Path.GetExtension(path).ToLowerInvariant());
    int width=frame.PixelWidth,height=frame.PixelHeight;
    double scale=Math.Min(1,Math.Min(1800.0/Math.Max(width,height),size*1.5/Math.Min(width,height)));
    input.Position=0;
    var bitmap=new BitmapImage();
    bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
    bitmap.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
    if(width>=height)bitmap.DecodePixelWidth=Math.Max(1,(int)Math.Round(width*scale));
    else bitmap.DecodePixelHeight=Math.Max(1,(int)Math.Round(height*scale));
    bitmap.StreamSource=input;bitmap.EndInit();bitmap.Freeze();return bitmap;
   }
  }
  static Border CoverTile(string path,double size,double decodeSize){
   if(string.IsNullOrEmpty(path))return null;
   try{return new Border{Width=size,Height=size,Background=new ImageBrush(CoverBitmap(path,decodeSize)){Stretch=Stretch.UniformToFill},CornerRadius=new CornerRadius(AppTheme.ArtworkRadius(size))};}
   catch(Exception ex){
    if(!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidDataException ||
      ex is NotSupportedException || ex is FormatException || ex is OverflowException || ex is InvalidOperationException ||
      ex is System.Runtime.InteropServices.COMException))throw;
    return null;
   }
  }
  FrameworkElement TrackArtwork(Track track,double size,double? decodeSize=null) {
   var custom=CoverTile(MediaDetails.Cover(track),size,decodeSize??size);
   if(custom!=null)return custom;
   var panel=new Grid {Width=300,Height=300,Background=new LinearGradientBrush(Color.FromRgb(61,61,61),Color.FromRgb(31,31,31),70)};
   var note=new System.Windows.Shapes.Path {Data=Geometry.Parse("M8,3 L20,1 L20,17 C20,22 12,23 12,18 C12,15 15,14 17,15 L17,7 L8,9 L8,20 C8,25 0,26 0,21 C0,18 3,17 5,18 L5,5 Z"),Fill=Ink("#BABABA"),Width=65,Height=75,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};panel.Children.Add(note);
   var holder=new Border{Width=size,Height=size,CornerRadius=new CornerRadius(AppTheme.ArtworkRadius(size)),
    Child=new Viewbox{Child=panel}};
   return holder;
  }
  FrameworkElement HomeArt(HomePlaylist list,double size) {
   var custom=CoverTile(PersonalCoverPath(library,list.Id),size,size);
   if(custom!=null)return custom;
   // Bound file probes even for a long playlist without art.
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var art=new List<Track>();
   foreach(var item in list.Tracks.Take(32)){
    string path=MediaDetails.Cover(item);
    if(path!=null && seen.Add(path))art.Add(item);
    if(art.Count==4)break;
   }
   double radius=AppTheme.ArtworkRadius(size);
   if(art.Count==0){
    return new Border{Width=size,Height=size,CornerRadius=new CornerRadius(radius),Background=ThemePalette.Raised,
     Child=FluentIcons.Create("music","#62626B",size*.34)};
   }
   var grid=new UniformGrid{Rows=art.Count<4?1:2,Columns=art.Count<4?1:2,Width=size,Height=size,
    Clip=new RectangleGeometry(new Rect(0,0,size,size),radius,radius)};
   int count=art.Count<4?1:4;
   foreach(var track in art.Take(count)){
    var tile=TrackArtwork(track,count==1?size:size/2);
    if(count>1 && tile is Border)((Border)tile).CornerRadius=new CornerRadius(0);
    grid.Children.Add(tile);
   }
   return grid;
  }
  Button HomePlayButton(HomePlaylist list,bool compact){
   string action="播放整张歌单 "+list.Name;
   var play=Button("",()=>PlayList(list.Tracks,0));play.Padding=new Thickness(0);
   play.Width=play.Height=compact?34:38;play.Content=new Border{CornerRadius=new CornerRadius(20),
    Background=compact?ThemePalette.AccentSoft:ThemePalette.Surface,Width=compact?30:34,Height=compact?30:34,Child=FluentIcons.Create("play",AppTheme.Accent,compact?16:18)};
   play.IsEnabled=list.Tracks==null || list.Tracks.Any(CanQueuePlay);LabelAction(play,action);return play;
  }
  FrameworkElement HomeCard(HomePlaylist list,bool compact){
   var shell=new Grid{Margin=new Thickness(HomeCardGap/2,0,HomeCardGap/2,compact?8:2)};
   var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   var title=HomeLabel(list.Name,compact?14:15,true);info.Children.Add(title);
   string caption=list.Source+(list.Count.HasValue?" · "+list.Count+" 首":"");
   var source=HomeLabel(caption,12);source.Margin=new Thickness(0,3,0,0);info.Children.Add(source);
   var open=Button("",()=> ViewHomeList(list));open.Padding=new Thickness(0);open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   LabelAction(open,"查看歌单 "+list.Name);
   var play=HomePlayButton(list,compact);
    shell.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});shell.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
    var image=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.Both,Child=HomeArt(list,compact?MaxPersonalCover:MaxRecommendedCover)};
    var artButton=Button("",()=> ViewHomeList(list));artButton.Content=image;artButton.Padding=new Thickness(0);artButton.HorizontalContentAlignment=HorizontalAlignment.Stretch;LabelAction(artButton,"查看歌单封面 "+list.Name);
    shell.Children.Add(artButton);play.VerticalAlignment=VerticalAlignment.Bottom;play.HorizontalAlignment=HorizontalAlignment.Right;play.Margin=new Thickness(0,0,7,7);shell.Children.Add(play);
    open.Content=info;open.Margin=new Thickness(0,7,0,0);Grid.SetRow(open,1);shell.Children.Add(open);
   var menu=new ContextMenu();
   CoverMenu(menu,PlaylistCoverEdit(list));artButton.ContextMenu=open.ContextMenu=menu;
   AddMenu(menu,"重命名",()=>RenamePlaylist(list.Id));
   AddMenu(menu,"删除歌单",()=>ConfirmDeletePlaylist(list.Id));shell.ContextMenu=menu;
   return shell;
  }
 }
}
