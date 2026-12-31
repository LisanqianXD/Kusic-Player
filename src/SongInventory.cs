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
  const int InventoryFavorite=0, InventoryCover=2, InventoryTitle=4, InventoryArtist=6,
   InventoryAlbum=8, InventoryAdded=10, InventorySource=12, InventoryStatus=14, InventoryMore=16;
  static ColumnDefinition ListeningFixedColumn(double width) {
   return new ColumnDefinition {Width = new GridLength(width)};
  }

  static ColumnDefinition ListeningFlexibleColumn(double weight, double minimum, double maximum = double.PositiveInfinity) {
   return new ColumnDefinition {Width = new GridLength(weight, GridUnitType.Star), MinWidth = minimum, MaxWidth = maximum};
  }

  static void PutListeningHistoryCell(Grid row, FrameworkElement cell, int column) {
   cell.VerticalAlignment = VerticalAlignment.Center;
   Grid.SetColumn(cell, column);
   row.Children.Add(cell);
  }

  static TextBlock ListeningHistoryLabel(string value, double size, Brush brush, bool bold = false) {
   return new TextBlock {
    Text = value, FontSize = size, Foreground = brush, TextWrapping = TextWrapping.NoWrap,
    TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
    VerticalAlignment = VerticalAlignment.Center
   };
  }
  static Button ListeningHistoryIconButton(Action clicked) {
   var button = Button("", clicked);
   button.Width = button.Height = 36;
   button.Padding = new Thickness(8);
   return button;
  }

  static void PaintListeningHistoryFavorite(Button button, bool favorite, string outlineColor = null) {
   button.Content = FluentIcons.Create(favorite ? "heart_filled" : "heart", favorite ? AppTheme.Accent : outlineColor ?? "#737078", 20);
   LabelAction(button, (favorite ? "取消收藏 " : "收藏 ") + (string)button.Tag);
  }
  static Grid SongInventoryColumns(double height,bool playlist) {
   var row=new Grid{Margin=new Thickness(8,0,8,0),Height=height};
   row.ColumnDefinitions.Add(ListeningFixedColumn(42));
   row.ColumnDefinitions.Add(ListeningFixedColumn(14));

   // Artwork and song metadata stay together, with tighter gaps inside the group.
   row.ColumnDefinitions.Add(ListeningFixedColumn(44));
   row.ColumnDefinitions.Add(ListeningFlexibleColumn(20,20,24));
   row.ColumnDefinitions.Add(ListeningFlexibleColumn(playlist?144:159,78,playlist?144:216));
   row.ColumnDefinitions.Add(playlist?ListeningFixedColumn(12):ListeningFlexibleColumn(12,12,18));
   row.ColumnDefinitions.Add(ListeningFlexibleColumn(playlist?116:150,70,playlist?116:204));
   row.ColumnDefinitions.Add(playlist?ListeningFixedColumn(12):ListeningFlexibleColumn(12,12,18));
   row.ColumnDefinitions.Add(ListeningFlexibleColumn(playlist?190:145,76,playlist?220:208));

   // Extra width separates the song metadata, date, source and status.
   row.ColumnDefinitions.Add(ListeningFlexibleColumn(48,32));
   row.ColumnDefinitions.Add(playlist?ListeningFixedColumn(0):ListeningFlexibleColumn(102,86,112));
   row.ColumnDefinitions.Add(playlist?ListeningFixedColumn(0):ListeningFlexibleColumn(32,26));
   row.ColumnDefinitions.Add(ListeningFlexibleColumn(90,72,106));
   row.ColumnDefinitions.Add(ListeningFlexibleColumn(28,24));
   row.ColumnDefinitions.Add(ListeningFlexibleColumn(92,88,112));
   row.ColumnDefinitions.Add(ListeningFixedColumn(16));
   row.ColumnDefinitions.Add(ListeningFixedColumn(40));
   return row;
  }

  Border SongInventoryHeader(bool playlist=false) {
   var row=SongInventoryColumns(32,playlist);
   var headings=new[]{"收藏","封面","歌曲名","演唱者","专辑",playlist?null:InFavorites?"收藏时间":"入库时间","来源","状态"};
   for(int index=0;index<headings.Length;index++){
    if(headings[index]==null)continue;
    var label=ListeningHistoryLabel(headings[index],12,ThemePalette.Secondary,true);
    if(index==0)label.HorizontalAlignment=HorizontalAlignment.Center;
    if(index*2==InventoryAdded)label.ToolTip=InFavorites?"加入我的收藏的时间":"曲目进入当前设备资料库的时间";
    PutListeningHistoryCell(row,label,index*2);
   }
   return new Border{Name=playlist?"PlaylistDetailColumnHeader":InFavorites?"FavoritesColumnHeader":"SongInventoryColumnHeader",Child=row,Margin=new Thickness(0,0,0,4),
    BorderBrush=ThemePalette.Line,BorderThickness=new Thickness(0,0,0,1)};
  }

  Border SongInventoryRow(Track track,Grid sharedColumns,HomePlaylist playlist=null,int playlistIndex=0) {
   var row=SongInventoryColumns(58,playlist!=null);
   if(sharedColumns!=null)AlignFavoriteColumns(row,sharedColumns);
   Button favorite=null;
   favorite=ListeningHistoryIconButton(delegate{
    track.Favorite=!track.Favorite;
    DateFavorite(track);
    Save();
    PaintListeningHistoryFavorite(favorite,track.Favorite);
    UpdatePlayer();
    if(InFavorites)Render();
   });
   favorite.Tag=track.Title;
   PaintListeningHistoryFavorite(favorite,track.Favorite);
   PutListeningHistoryCell(row,favorite,InventoryFavorite);

   var cover=TrackArtwork(track,44);
   cover.HorizontalAlignment=HorizontalAlignment.Left;
   PutListeningHistoryCell(row,cover,InventoryCover);

   var title=ListeningHistoryLabel(track.Title,15,current!=null&&current.Id==track.Id?ThemePalette.Accent:ThemePalette.Primary,true);
   title.ToolTip=track.Title;
   title.RenderTransform=new TranslateTransform(0,-1);
   Action playback=playlist==null?(Action)(()=>Open(track,true,0)):()=>PlayList(playlist.Tracks,playlistIndex);
   var play=Button("",delegate{
    playback();
   });
   play.Content=title;
   play.MinHeight=36;
   play.Padding=new Thickness(0);
   play.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   play.VerticalContentAlignment=VerticalAlignment.Center;
   LabelAction(play,"播放 "+track.Title+"，"+track.Artist);
   PutListeningHistoryCell(row,play,InventoryTitle);

   PutListeningHistoryCell(row,SongInventoryLabel(track.Artist),InventoryArtist);
   PutListeningHistoryCell(row,SongInventoryLabel(track.Album),InventoryAlbum);
   if(playlist==null){
    var date=InFavorites?SongInventoryDate(FavoriteTimestamp(track.FavoriteAt),"没有记录收藏日期"):
     SongInventoryDate(track.AddedAt,"没有记录入库日期");
    PutListeningHistoryCell(row,date,InventoryAdded);
   }
   PutListeningHistoryCell(row,SongInventoryLabel("本地"),InventorySource);
   FrameworkElement status=SongInventoryLabel(CanQueuePlay(track)?"可播放":"文件缺失");
   status.Margin=new Thickness(0);
   status.RenderTransform=new TranslateTransform(0,-1);
   PutListeningHistoryCell(row,status,InventoryStatus);

   var menu=SongRowMenu(track);
   Button more=null;
   more=ListeningHistoryIconButton(delegate{
    menu.PlacementTarget=more;
    menu.Placement=PlacementMode.Bottom;
    menu.IsOpen=true;
   });
   more.Content=FluentIcons.Create("more","#737078",20);
   LabelAction(more,track.Title+"，更多操作");
   more.ContextMenu=play.ContextMenu=row.ContextMenu=menu;
   PutListeningHistoryCell(row,more,InventoryMore);
   var surface=new Border{Child=row,Background=Brushes.Transparent,CornerRadius=AppTheme.ControlCorner};
   surface.MouseEnter+=delegate{surface.Background=ThemePalette.Hover;};
   surface.MouseLeave+=delegate{surface.Background=Brushes.Transparent;};
   surface.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
    if(e.ClickCount==2){e.Handled=true;playback();}
   };
   if(playlist!=null)surface.Name="PlaylistDetailSongRow";
   return surface;
  }

  static TextBlock SongInventoryLabel(string text) {
   var label=ListeningHistoryLabel(string.IsNullOrWhiteSpace(text)?"—":text,13,ThemePalette.Secondary);
   label.ToolTip=label.Text;
   label.RenderTransform=new TranslateTransform(0,-1);
   return label;
  }

  static long FavoriteTimestamp(long value){return value>1&&value<=DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()?value:0;}

  static TextBlock SongInventoryDate(long timestamp,string missing) {
   if(timestamp<=0||timestamp>DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()){
    var empty=SongInventoryLabel(null);
    empty.ToolTip=missing;
    return empty;
   }
   var date=DateTimeOffset.FromUnixTimeMilliseconds(timestamp).ToLocalTime();
   var label=SongInventoryLabel(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
   label.ToolTip=date.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
   return label;
  }

  static void AlignFavoriteColumns(Grid row,Grid header){
   Action apply=delegate{
    if(header.ActualWidth<=0)return;
    for(int index=0;index<header.ColumnDefinitions.Count;index++)
     row.ColumnDefinitions[index].Width=new GridLength(header.ColumnDefinitions[index].ActualWidth);
   };
   SizeChangedEventHandler resized=delegate{apply();};
   row.Loaded+=delegate{header.SizeChanged+=resized;apply();};
   row.Unloaded+=delegate{header.SizeChanged-=resized;};
  }
  ContextMenu SongRowMenu(Track track){
   var menu=new ContextMenu();
   AddMenu(menu,"播放",()=>Open(track,true,0));
   AddMenu(menu,"下一首播放",()=>Enqueue(track,true));
   AddMenu(menu,"加入播放队列",()=>Enqueue(track,false));
   AddPlaylistMenu(menu,()=>track);
   CoverMenu(menu,new CoverEdit(library,track));
   EditPlaylistEntry(menu,track);
   if(section=="播放队列")AddMenu(menu,"移出队列",delegate{
    library.Queue.Remove(track.Id);
    if(library.NextOverride==track.Id)library.NextOverride=null;
    shuffleBag.Remove(track.Id);
    Save();Render();
   });
   return menu;
  }
  const int PageLimit=40;
  int pageIndex;
  void RenderSongList(StackPanel host) {
   var tracks=Filtered().ToList();
   if(tracks.Count==0){
    host.Children.Add(Text(query.Length>0?"没有找到匹配的歌曲。":InFavorites?"点按歌曲旁的爱心，即可收藏。":homeDetail!=null?"在歌曲的更多操作中选择「加入 Kusic 歌单」。":section=="播放队列"?"还没有加入歌曲。":"导入本机音乐，就可以开始播放。",15,"#686872"));
    return;
   }
   int pages=(tracks.Count+PageLimit-1)/PageLimit;
   pageIndex=Math.Min(pages-1,Math.Max(0,pageIndex));
   var header=SongInventoryHeader(homeDetail!=null);host.Children.Add(header);
   int first=pageIndex*PageLimit;
   for(int i=first;i<Math.Min(first+PageLimit,tracks.Count);i++)
    host.Children.Add(SongInventoryRow(tracks[i],(Grid)header.Child,homeDetail,i));
   if(pages==1)return;
   var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,12,0,0)};
   var previous=Button("上一页",()=>ChangePage(-1));previous.IsEnabled=pageIndex>0;
   var next=Button("下一页",()=>ChangePage(1));next.IsEnabled=pageIndex+1<pages;
   bar.Children.Add(previous);
   bar.Children.Add(new TextBlock{Text=(pageIndex+1)+" / "+pages,Margin=new Thickness(12,0,12,0),VerticalAlignment=VerticalAlignment.Center});
   bar.Children.Add(next);host.Children.Add(bar);
  }
  void ChangePage(int step){pageIndex+=step;Get<ScrollViewer>("MainScroll").ScrollToTop();Render();SlidePage(step);}
 }
}
