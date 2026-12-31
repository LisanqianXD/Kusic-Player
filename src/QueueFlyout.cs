using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Kusic {
 public partial class Client {
  sealed class MusicListBox : ListBox {
   readonly Func<Track,FrameworkElement> create;
   public MusicListBox(Func<Track,FrameworkElement> factory){create=factory;}
   protected override void PrepareContainerForItemOverride(DependencyObject container,object item){
    base.PrepareContainerForItemOverride(container,item);
    ((ListBoxItem)container).Content=create((Track)item);
   }
   protected override void ClearContainerForItemOverride(DependencyObject container,object item){
    ((ListBoxItem)container).Content=null;
    base.ClearContainerForItemOverride(container,item);
   }
  }
  void ConfigureIcon(Button button,string icon,string label){
   button.Content=UtilityIcon(icon,"#505662");button.Width=36;button.Height=36;button.Padding=new Thickness(8);
   button.ToolTip=label;System.Windows.Automation.AutomationProperties.SetName(button,label);
  }
  static FrameworkElement UtilityIcon(string name,string color){
   string path=null;
   if(name=="cancel")path="M6,6 L18,18 M6,18 L18,6";
   if(name=="queue-next")path="M3,6 H20 M3,12 H12 M3,18 H9 M17,13 L21,17 L17,21 M13,17 H21";
   if(path==null)return FluentIcons.Create(name,color,20);
   var geometry=Geometry.Parse(path);geometry.Freeze();var canvas=new Canvas{Width=24,Height=24,IsHitTestVisible=false};
   canvas.Children.Add(new System.Windows.Shapes.Path{Data=geometry,Stroke=Ink(color),StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round});
   return new Viewbox{Width=20,Height=20,Child=canvas,IsHitTestVisible=false};
  }
  Border queueIsland;
  Grid queueBody;
  MusicListBox queueFlyoutList;
  TextBlock queueFlyoutCount,queueFlyoutEmpty;
  bool queueFlyoutOpen,focusQueueRowOnOpen;
  string queueFlyoutSignature;

  void InitializeQueueFlyout(){
   var trigger=Get<Button>("QueueButton");
   var label=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
   label.Children.Add(UtilityIcon("queue","#505662"));
   queueFlyoutCount=Text("0 首",13,"#6A6D77");
   queueFlyoutCount.Margin=new Thickness(8,0,0,0);
   queueFlyoutCount.VerticalAlignment=VerticalAlignment.Center;
   label.Children.Add(queueFlyoutCount);
   trigger.Width=AppTheme.QueueBarWidth-2;
   trigger.Content=label;
   var content=new Grid{Margin=new Thickness(12)};content.RowDefinitions.Add(new RowDefinition{Height=new GridLength(42)});content.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
   var header=new DockPanel{Margin=new Thickness(2,0,0,6)};var all=Button("查看全部",delegate{Navigate("播放队列");});all.Foreground=Ink(AppTheme.Accent);all.Padding=new Thickness(8,4,8,4);DockPanel.SetDock(all,Dock.Right);header.Children.Add(all);
   var heading=Text("正在播放与待播",14,"#373A42");heading.FontWeight=FontWeights.SemiBold;heading.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(heading);content.Children.Add(header);
   queueFlyoutList=new MusicListBox(QueueFlyoutRow){Background=Brushes.Transparent,BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,FocusVisualStyle=null};
   AutomationProperties.SetName(queueFlyoutList,"播放队列中的歌曲");
   var template=new ControlTemplate(typeof(ListBox));var scroll=new FrameworkElementFactory(typeof(QuietScrollViewer),"PART_ScrollViewer");scroll.SetValue(UIElement.FocusableProperty,false);scroll.SetValue(FrameworkElement.FocusVisualStyleProperty,null);scroll.SetValue(ScrollViewer.CanContentScrollProperty,true);scroll.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,ScrollBarVisibility.Auto);scroll.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,ScrollBarVisibility.Disabled);scroll.SetValue(Control.PaddingProperty,new Thickness(0,0,8,0));scroll.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));template.VisualTree=scroll;queueFlyoutList.Template=template;
   queueFlyoutList.ItemsPanel=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));VirtualizingPanel.SetIsVirtualizing(queueFlyoutList,true);VirtualizingPanel.SetVirtualizationMode(queueFlyoutList,VirtualizationMode.Recycling);queueFlyoutList.SetValue(VirtualizingPanel.ScrollUnitProperty,ScrollUnit.Pixel);
   var style=new Style(typeof(ListBoxItem));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(0)));style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));style.Setters.Add(new Setter(Control.FocusVisualStyleProperty,view.FindResource("KeyboardFocus")));
   var itemTemplate=new ControlTemplate(typeof(ListBoxItem));var row=new FrameworkElementFactory(typeof(Border),"Row");row.SetValue(Border.CornerRadiusProperty,AppTheme.ControlCorner);row.SetValue(Border.BackgroundProperty,Brushes.Transparent);row.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));itemTemplate.VisualTree=row;style.Setters.Add(new Setter(Control.TemplateProperty,itemTemplate));queueFlyoutList.ItemContainerStyle=style;
   queueFlyoutList.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter&&!(Keyboard.FocusedElement is ButtonBase)&&queueFlyoutList.SelectedItem is Track){Open((Track)queueFlyoutList.SelectedItem,true,0);e.Handled=true;}};
   Grid.SetRow(queueFlyoutList,1);content.Children.Add(queueFlyoutList);
   queueFlyoutEmpty=Text("队列还是空的\n选择歌曲播放，或加入待播队列",14,"#6A6D77");queueFlyoutEmpty.TextAlignment=TextAlignment.Center;queueFlyoutEmpty.VerticalAlignment=VerticalAlignment.Center;queueFlyoutEmpty.Margin=new Thickness(16);Grid.SetRow(queueFlyoutEmpty,1);content.Children.Add(queueFlyoutEmpty);
   queueIsland=Get<Border>("UtilityIsland");
   queueBody=Get<Grid>("QueueBody");
   queueBody.Children.Add(content);
   Get<Grid>("AppRoot").SizeChanged+=delegate{if(queueFlyoutOpen)SizeQueueIsland(true);};
   view.PreviewMouseDown+=delegate{if(queueFlyoutOpen&&!queueIsland.IsMouseOver)CloseQueueFlyout(false);};
   view.PreviewGotKeyboardFocus+=delegate(object sender,KeyboardFocusChangedEventArgs e){var target=e.NewFocus as DependencyObject;if(queueFlyoutOpen&&target!=null&&!queueIsland.IsAncestorOf(target))CloseQueueFlyout(false);};
   trigger.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
    if(e.Key!=Key.Down)return;
    if(!queueFlyoutOpen)ToggleQueueFlyout();
    focusQueueRowOnOpen=true;
    FocusSelectedQueueRow();
    e.Handled=true;
   };
   RefreshQueueFlyout();
  }
  void FocusSelectedQueueRow(){
   if(!focusQueueRowOnOpen || !queueFlyoutOpen || !Get<Button>("QueueButton").IsKeyboardFocusWithin)return;
   var track=queueFlyoutList.SelectedItem as Track??queueFlyoutList.Items.Cast<Track>().FirstOrDefault();
   if(track==null){focusQueueRowOnOpen=false;return;}
   queueFlyoutList.ScrollIntoView(track);
   queueFlyoutList.UpdateLayout();
   var item=queueFlyoutList.ItemContainerGenerator.ContainerFromItem(track) as ListBoxItem;
   if(item!=null && item.Focus())focusQueueRowOnOpen=false;
  }
  FrameworkElement QueueFlyoutRow(Track track){
   bool active=current!=null&&current.Id==track.Id;
   var row=new Grid{Height=64,Margin=new Thickness(4,0,0,0)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(42)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(30)});
   var art=TrackArtwork(track,34);art.VerticalAlignment=VerticalAlignment.Center;art.HorizontalAlignment=HorizontalAlignment.Left;row.Children.Add(art);
   var texts=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var name=Text(track.Title,13,active?AppTheme.Accent:"#30333B");name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;texts.Children.Add(name);
   var artist=Text((active?"正在播放 · ":"")+track.Artist,11,"#686D78");artist.TextWrapping=TextWrapping.NoWrap;artist.TextTrimming=TextTrimming.CharacterEllipsis;artist.Margin=new Thickness(0,4,0,0);texts.Children.Add(artist);
   var play=Button("",delegate{Open(track,true,0);});play.Content=texts;play.Padding=new Thickness(2,4,2,4);play.HorizontalContentAlignment=HorizontalAlignment.Stretch;play.ToolTip=track.Title+" · "+track.Artist;AutomationProperties.SetName(play,"播放 "+track.Title);Grid.SetColumn(play,1);row.Children.Add(play);
   row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(30)});
   var next=Button("",delegate{Enqueue(track,true);});ConfigureIcon(next,"queue-next","下一首播放");next.Width=28;next.Height=32;next.Padding=new Thickness(4);next.IsEnabled=!active;Grid.SetColumn(next,2);row.Children.Add(next);
   var remove=Button("",delegate{RemoveFromQueueFlyout(track);});remove.Width=28;remove.Height=32;remove.Padding=new Thickness(8);remove.Content=new Path{Data=Geometry.Parse("M0,0 L10,10 M10,0 L0,10"),Width=10,Height=10,Stroke=Ink("#797D87"),StrokeThickness=1.2};remove.IsEnabled=!active;remove.ToolTip=active?"当前正在播放":"从队列移除";AutomationProperties.SetName(remove,"从队列移除 "+track.Title);Grid.SetColumn(remove,3);row.Children.Add(remove);
   return new Border{CornerRadius=AppTheme.ControlCorner,Background=active?Ink(AppTheme.AccentSoft):Brushes.Transparent,Child=row};
  }
  void RemoveFromQueueFlyout(Track track){
   if(current!=null&&current.Id==track.Id)return;
   library.Queue.Remove(track.Id);if(library.NextOverride==track.Id)library.NextOverride=null;shuffleBag.Remove(track.Id);Save();RefreshQueueFlyout();if(section=="播放队列")Render();
  }
  void RefreshQueueFlyout(){
   
   if(queueIsland==null)return;
   bool includeCurrent=current!=null&&!library.Queue.Contains(current.Id);
   int count=library.Queue.Count+(includeCurrent?1:0);
   queueFlyoutCount.Text=count+" 首";var trigger=Get<Button>("QueueButton");trigger.ToolTip=queueFlyoutOpen?"收起播放队列（Esc）":"向下展开播放队列";AutomationProperties.SetName(trigger,(queueFlyoutOpen?"收起":"展开")+"播放队列，"+count+" 首");
   if(!queueFlyoutOpen)return;
   string signature=string.Join("|",library.Queue)+"#"+(current==null?"":current.Id);if(signature==queueFlyoutSignature)return;queueFlyoutSignature=signature;
   var lookup=library.Tracks.ToLookup(t=>t.Id);var tracks=library.Queue.Select(id=>lookup[id].FirstOrDefault()).Where(t=>t!=null).ToList();
   if(includeCurrent)tracks.Insert(0,current);
   var selected=queueFlyoutList.SelectedItem as Track;queueFlyoutList.ItemsSource=tracks;queueFlyoutList.SelectedItem=tracks.FirstOrDefault(t=>selected!=null&&t.Id==selected.Id)??tracks.FirstOrDefault(t=>current!=null&&t.Id==current.Id);
   queueFlyoutEmpty.Visibility=tracks.Count==0?Visibility.Visible:Visibility.Collapsed;queueFlyoutList.Visibility=tracks.Count==0?Visibility.Collapsed:Visibility.Visible;
  }
  void ToggleQueueFlyout(){
   if(queueFlyoutOpen){CloseQueueFlyout(true);return;}
   queueFlyoutOpen=true;RefreshQueueFlyout();
   queueBody.Visibility=Visibility.Visible;queueBody.IsEnabled=true;
   SizeQueueIsland(false);
   var active=queueFlyoutList.Items.Cast<Track>().FirstOrDefault(t=>current!=null&&t.Id==current.Id);
   if(active!=null){queueFlyoutList.SelectedItem=active;queueFlyoutList.ScrollIntoView(active);}
  }
  void CloseQueueFlyout(bool restoreFocus,bool immediate=false){
   if(queueIsland==null)return;
   if(!queueFlyoutOpen&&!immediate)return;
   queueFlyoutOpen=false;focusQueueRowOnOpen=false;queueBody.IsEnabled=false;RefreshQueueFlyout();
   SizeQueueIsland(immediate);
   if(restoreFocus)Get<Button>("QueueButton").Focus();
  }
  void SizeQueueIsland(bool immediate){
   var root=Get<Grid>("AppRoot");
   double width=queueFlyoutOpen?Math.Min(330,root.ActualWidth-40):AppTheme.QueueBarWidth;
   double height=queueFlyoutOpen?Math.Min(412,root.ActualHeight-queueIsland.TranslatePoint(new Point(),root).Y-168):AppTheme.QueueBarHeight;
   bool animate=!immediate&&MotionSettings.Enabled;
   ResizeQueueEdge(FrameworkElement.WidthProperty,width,animate);
   ResizeQueueEdge(FrameworkElement.HeightProperty,height,animate);
   if(!animate&&!queueFlyoutOpen)queueBody.Visibility=Visibility.Collapsed;
  }
  void ResizeQueueEdge(DependencyProperty edge,double target,bool animate){
   double from=(double)queueIsland.GetValue(edge);
   queueIsland.BeginAnimation(edge,null);queueIsland.SetValue(edge,target);
   if(!animate)return;
   var motion=MotionSettings.To(from,target,queueFlyoutOpen?.29:.22,false);
   if(edge==FrameworkElement.HeightProperty)
    motion.Completed+=delegate{if(!queueFlyoutOpen)queueBody.Visibility=Visibility.Collapsed;else FocusSelectedQueueRow();};
   queueIsland.BeginAnimation(edge,motion);
  }
 }
}
