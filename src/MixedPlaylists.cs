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
  string selectedPlaylistId="";
  KusicPlaylist SelectedPlaylist(){return library.Playlists.FirstOrDefault(p=>p.Id==selectedPlaylistId);}
  IEnumerable<Track> PlaylistTracks(KusicPlaylist list) {
   var tracks = library.Tracks.ToDictionary(t=>t.Id, StringComparer.Ordinal);
   return list.TrackIds.Where(tracks.ContainsKey).Select(id=>tracks[id]);
  }
  HomePlaylist LocalPlaylistDetail(KusicPlaylist list){
   return new HomePlaylist{Id=list.Id,Name=list.Name,Source="Kusic",Personal=true,
    Tracks=PlaylistTracks(list).ToList(),Count=list.TrackIds.Count,Description="你在 Kusic 整理的歌单，按保存的顺序排列。"};
  }
  readonly Dictionary<string,Button> sidebarPlaylistButtons=new Dictionary<string,Button>();
  Button activePlaylistButton;
  const double PlaylistHubRowGap=20;
  bool InPlaylistHub {get{return section=="我的歌单"&&homeDetail==null;}}
  void RenderPersonalPlaylists(StackPanel host){
   if(homeDetail!=null){RenderHomeDetail(host);return;}
   var shelf=HomeShelf(RecommendedColumns,8);
   shelf.Name="MyPlaylistHubGrid";
   LayoutPlaylistHub(shelf,host.ActualWidth>0?host.ActualWidth:AvailableHomeShelfWidth());
   SizeChangedEventHandler resize=delegate{LayoutPlaylistHub(shelf,host.ActualWidth);};
   shelf.Loaded+=delegate{host.SizeChanged+=resize;LayoutPlaylistHub(shelf,host.ActualWidth);};
   shelf.Unloaded+=delegate{host.SizeChanged-=resize;};
   foreach(var list in library.Playlists){
    var tile=HomeCard(LocalPlaylistDetail(list),false);
    tile.Margin=new Thickness(HomeCardGap/2,0,HomeCardGap/2,PlaylistHubRowGap);
    shelf.Children.Add(tile);
   }
   shelf.Children.Add(NewPlaylistCard());
   host.Children.Add(shelf);
  }

  static void LayoutPlaylistHub(UniformGrid shelf,double width){
   if(width<=0||double.IsNaN(width)||double.IsInfinity(width))return;
   int columns=RecommendedShelfColumns(width,shelf.Columns);
   int roomFor=(int)Math.Ceiling((width+HomeCardGap)/(MaxRecommendedCover+HomeCardGap));
   if(roomFor>MaxRecommendedColumns)columns=roomFor;
   FitHomeShelf(shelf,width,columns,MaxRecommendedCover);
  }

  Button NewPlaylistCard(){
   var face=new Border{
    Width=MaxRecommendedCover,Height=MaxRecommendedCover,CornerRadius=AppTheme.PanelCorner,
    Background=ThemePalette.Raised,BorderBrush=ThemePalette.Line,BorderThickness=new Thickness(1),
    Child=FluentIcons.Create("plus",AppTheme.Accent,72)
   };
   var create=Button("",()=>MakePlaylist(new string[0]));
   create.Name="NewPlaylistTile";
   create.Content=new Viewbox{Name="NewPlaylistCover",Stretch=Stretch.Uniform,Child=face};
   create.Padding=new Thickness(0);
   create.Margin=new Thickness(HomeCardGap/2,0,HomeCardGap/2,PlaylistHubRowGap);
   create.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   create.VerticalContentAlignment=VerticalAlignment.Top;
   LabelAction(create,"新建歌单");
   return create;
  }
  void RefreshSidebarPlaylists(){
   var host=Get<StackPanel>("SidebarPlaylists");
   host.Children.Clear();sidebarPlaylistButtons.Clear();activePlaylistButton=null;
   foreach(var list in library.Playlists){
    var button=SidebarPlaylistButton(list.Name,delegate{
     var detail=LocalPlaylistDetail(list);
    ViewHomeList(detail);
    });
    sidebarPlaylistButtons[list.Id]=button;
    host.Children.Add(button);
   }
   if(host.Children.Count==0){
    var create=Button("新建歌单",()=>MakePlaylist(new string[0]));
    create.Height=AppTheme.SidebarChildHeight;create.FontSize=AppTheme.SidebarChildFontSize;create.HorizontalContentAlignment=HorizontalAlignment.Left;create.Padding=new Thickness(10,0,10,0);create.Foreground=ThemePalette.Accent;host.Children.Add(create);
   }
   UpdateSidebarPlaylistSelection();
  }
  Button SidebarPlaylistButton(string name,Action open){
   var button=Button("",open);
   button.Height=AppTheme.SidebarChildHeight;button.FontSize=AppTheme.SidebarChildFontSize;button.Padding=new Thickness(10,0,18,0);
   button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   LabelAction(button,name);
   var title=new TextBlock{Text=name,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=ThemePalette.Primary};
   button.Content=title;
   return button;
  }
  void UpdateSidebarPlaylistSelection(){
   Button selected=null;
   if((section=="首页" || section=="我的歌单") && homeDetail!=null && homeDetail.Personal && homeDetail.Source=="Kusic")
    sidebarPlaylistButtons.TryGetValue(homeDetail.Id,out selected);
   if(selected==activePlaylistButton)return;
   if(activePlaylistButton!=null)PaintSidebarPlaylist(activePlaylistButton,false);
   activePlaylistButton=selected;
   if(selected==null)return;
   PaintSidebarPlaylist(selected,true);
   selected.Dispatcher.BeginInvoke(new Action(delegate{if(activePlaylistButton==selected)selected.BringIntoView();}),System.Windows.Threading.DispatcherPriority.Loaded);
  }
  static void PaintSidebarPlaylist(Button button,bool selected){
   button.Background=selected?ThemePalette.AccentSoft:Brushes.Transparent;
   var name=(TextBlock)button.Content;
   name.Foreground=selected?ThemePalette.Accent:ThemePalette.Primary;
   name.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
  }
  static bool IsPersonalDetail(HomePlaylist detail,string id){
   return detail!=null && detail.Personal && detail.Source=="Kusic" && detail.Id==id;
  }
  void ConfirmDeletePlaylist(string id){
   var ownerLibrary=library;
   var list=library.Playlists.FirstOrDefault(p=>p.Id==id);
   if(list==null)return;
   if(MessageBox.Show(window,"删除歌单「"+list.Name+"」？此操作不可撤销，音乐文件仍会保留。","删除歌单",
      MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
   if(library!=ownerLibrary)return;
   list=library.Playlists.FirstOrDefault(p=>p.Id==id);
   if(list==null)return;
   library.Playlists.Remove(list);
   if(library.PlaylistCovers!=null)library.PlaylistCovers.Remove("Kusic|"+id);
   if(selectedPlaylistId==id)selectedPlaylistId="";
   if(IsPersonalDetail(homeDetail,id))homeDetail=null;
   Save();RefreshSidebarPlaylists();Render();
  }
  string PlaylistName(string initial,Window owner=null,string title="Kusic 歌单"){
   var dialog=new Window{Title=title,Owner=owner??window,Width=380,Height=200,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Resources=window.Resources,FontFamily=window.FontFamily};
   var panel=new StackPanel{Margin=new Thickness(20)};panel.Children.Add(Text("歌单名称",16,"#242426"));var input=new TextBox{Text=initial??"",MaxLength=80,Margin=new Thickness(0,14,0,14),Padding=new Thickness(10)};System.Windows.Automation.AutomationProperties.SetName(input,"歌单名称");panel.Children.Add(input);
   var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
   var cancel=Button("取消",()=>dialog.Close());cancel.IsCancel=true;actions.Children.Add(cancel);
   var save=Button("保存",delegate{if(!string.IsNullOrWhiteSpace(input.Text))dialog.DialogResult=true;});
   save.IsDefault=true;save.Foreground=Ink(AppTheme.Accent);actions.Children.Add(save);
   panel.Children.Add(actions);dialog.Content=panel;dialog.Background=ThemePalette.Surface;
   dialog.Loaded+=delegate{input.Focus();input.SelectAll();};
   return dialog.ShowDialog()==true?input.Text.Trim():null;
  }
  void RenamePlaylist(string id){
   var ownerLibrary=library;
   var list=library.Playlists.FirstOrDefault(p=>p.Id==id);
   if(list==null)return;
   string original=list.Name;
   string name=PlaylistName(original,title:"重命名歌单");
   if(name==null||ownerLibrary!=library)return;
   list=library.Playlists.FirstOrDefault(p=>p.Id==id);
   if(list==null||list.Name==name)return;
   list.Name=name;
   if(IsPersonalDetail(homeDetail,id))homeDetail.Name=name;
   Save();RefreshSidebarPlaylists();
   Render();
  }
  void MakePlaylist(IEnumerable<string> tracks,bool select=true) {
   var owner=library;
   string name=PlaylistName("新建歌单");
   if(name==null||owner!=library)return;
   var list=new KusicPlaylist{Id=Guid.NewGuid().ToString("N"),Name=name,TrackIds=tracks.Distinct().ToList()};
   library.Playlists.Add(list);
   if(select&&section=="资料库")selectedPlaylistId=list.Id;
   bool saved=Save();RefreshSidebarPlaylists();Render();
   if(saved)Notice("已保存歌单「"+name+"」");
  }
  void PlaylistToolbar(StackPanel host){
   var row=new WrapPanel{Margin=new Thickness(0,0,0,18)};
   if(section=="资料库"){
    var selector=new ComboBox{MinWidth=180,MaxWidth=300,Height=36,Margin=new Thickness(0,0,12,0),VerticalContentAlignment=VerticalAlignment.Center};selector.Items.Add(new ComboBoxItem{Content="全部歌曲",Tag=""});
    foreach(var p in library.Playlists)selector.Items.Add(new ComboBoxItem{Content=p.Name+" · "+p.TrackIds.Count+" 首",Tag=p.Id});selector.SelectedIndex=Math.Max(0,library.Playlists.FindIndex(p=>p.Id==selectedPlaylistId)+1);
    selector.SelectionChanged+=delegate{selectedPlaylistId=(string)((ComboBoxItem)selector.SelectedItem).Tag;pageIndex=0;Render();};row.Children.Add(selector);
    row.Children.Add(Button("新建歌单",delegate{MakePlaylist(new string[0]);}));
    var list=SelectedPlaylist();if(list!=null){row.Children.Add(Button("重命名",()=>RenamePlaylist(list.Id)));row.Children.Add(Button("删除歌单",()=>ConfirmDeletePlaylist(list.Id)));}
   }
   row.Children.Add(Button("当前队列存为歌单",delegate{MakePlaylist(library.Queue);}));host.Children.Add(row);
  }
  void AddPlaylistMenu(ContextMenu menu,Func<Track> getTrack){
   var parent=new MenuItem{Header="加入 Kusic 歌单"};
   foreach(var p in library.Playlists) {
    var selected=p;var entry=new MenuItem{Header=p.Name};
    entry.Click+=delegate{
     var t=getTrack();
     if(selected.TrackIds.Contains(t.Id)){Notice("已在「"+selected.Name+"」中");return;}
     selected.TrackIds.Add(t.Id);
     if(Save())Notice("已加入「"+selected.Name+"」");
     Render();
    };
    parent.Items.Add(entry);
   }
   var create=new MenuItem{Header="新建歌单…"};create.Click+=delegate{var t=getTrack();MakePlaylist(new[]{t.Id});};parent.Items.Add(create);menu.Items.Add(parent);
  }
  void EditPlaylistEntry(ContextMenu menu,Track item){
   var list=homeDetail!=null ? library.Playlists.FirstOrDefault(p=>p.Id==homeDetail.Id) : section=="资料库"?SelectedPlaylist():null;
   if(list==null)return;
   AddMenu(menu,"从歌单移除",delegate{list.TrackIds.Remove(item.Id);Save();Render();});
  }
 }
}
