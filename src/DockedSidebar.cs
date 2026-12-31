using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Kusic {
 public partial class Client {
  const double SidebarGap=AppTheme.WorkspaceInset;
  readonly Grid mainPane=new Grid();
  readonly TranslateTransform mainPaneShift=new TranslateTransform();
  Brush workspaceFace;

  void InitializeDockedSidebar(){
   var main=Get<Grid>("AppRoot");
   var sidebar=Get<Border>("SidebarGlass");
   main.Children.Remove(sidebar);
   view.Content=null;

   var corners=new CornerRadius(AppTheme.MainWindowRadius);
   var shell=new Grid{Name="WorkspaceShell"};
   var film=new Border{
    Name="WorkspaceFilm",CornerRadius=new CornerRadius(AppTheme.WorkspaceRadius),
    Background=SystemParameters.HighContrast?SystemColors.WindowBrush:ThemePalette.Brush("WorkspaceFilm"),
    BorderBrush=SystemParameters.HighContrast?SystemColors.WindowTextBrush:Ink("#42FFFFFF"),
    BorderThickness=new Thickness(1),IsHitTestVisible=false
   };
   shell.Children.Add(film);

   var panels=new Grid{Margin=new Thickness(AppTheme.WorkspaceInset)};
   panels.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(AppTheme.SidebarWidth)});
   panels.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(SidebarGap)});
   panels.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
   shell.Children.Add(panels);

   // Place both surfaces on the same top and bottom edges.
   workspaceFace=SystemParameters.HighContrast?SystemColors.WindowBrush:CreateWorkspaceFace();
   mainPane.RenderTransform=mainPaneShift;
   panels.Children.Add(mainPane);
   mainPane.Children.Add(CreateWorkspacePanel(corners));
   mainPane.Children.Add(main);
   Grid.SetColumn(sidebar,0);
   Grid.SetRow(sidebar,0);
   Grid.SetRowSpan(sidebar,1);
   sidebar.Margin=new Thickness(0);
   panels.Children.Add(sidebar);
   ApplySidebarSide(false);

   view.Content=shell;
   view.RegisterName("WorkspaceShell",shell);
   view.RegisterName("WorkspaceFilm",film);
  }

  void ApplySidebarSide(bool animate){
   var sidebar=Get<Border>("SidebarGlass");
   var panels=(Grid)sidebar.Parent;
   bool right=library.SidebarOnRight;
   int sideColumn=right?2:0,contentColumn=2-sideColumn;
   panels.ColumnDefinitions[sideColumn].Width=new GridLength(AppTheme.SidebarWidth);
   panels.ColumnDefinitions[contentColumn].Width=new GridLength(1,GridUnitType.Star);
   Grid.SetColumn(mainPane,contentColumn);
   Grid.SetColumn(sidebar,sideColumn);
   if(animate && MotionSettings.Enabled){
    double offset=(right?1:-1)*(AppTheme.SidebarWidth+SidebarGap)+mainPaneShift.X;
    mainPaneShift.BeginAnimation(TranslateTransform.XProperty,null);
    mainPaneShift.X=offset;
    MotionSettings.Animate(mainPaneShift,TranslateTransform.XProperty,0,.24,false);
   }
  }

  static Border WorkspaceShadow(CornerRadius corners,Brush fill,double blur,double depth,double opacity,double direction){
   var shadow=new DropShadowEffect{Color=Colors.Black,Direction=direction,BlurRadius=blur,ShadowDepth=depth,Opacity=opacity};
   shadow.Freeze();
   return new Border{Background=fill,CornerRadius=corners,IsHitTestVisible=false,Effect=shadow};
  }

  static Brush CreateWorkspaceFace(){
   var face=new SolidColorBrush{Opacity=.975};
   BindingOperations.SetBinding(face,SolidColorBrush.ColorProperty,new Binding("Color"){Source=ThemePalette.Surface});
   return face;
  }

  Border CreateWorkspacePanel(CornerRadius corners){
   var panel=new Border{Background=workspaceFace,CornerRadius=corners,BorderThickness=new Thickness(1),IsHitTestVisible=false,
    BorderBrush=SystemParameters.HighContrast?SystemColors.WindowTextBrush:ThemePalette.Line};
   if(!SystemParameters.HighContrast){
    var shadow=new DropShadowEffect{Color=Colors.Black,Direction=270,BlurRadius=8,ShadowDepth=1,Opacity=.16};
    shadow.Freeze();panel.Effect=shadow;
   }
   return panel;
  }

  void ApplyDockedSidebarMaterial(){
   var layout=Get<Grid>("SidebarLayout");
   foreach(var card in new[]{Get<Border>("BrandCard"),Get<Border>("SidebarBodyCard")}){
    card.CornerRadius=new CornerRadius(AppTheme.MainWindowRadius);
    card.BorderThickness=new Thickness(1);
    var panel=CreateWorkspacePanel(card.CornerRadius);
    panel.SetBinding(Border.CornerRadiusProperty,new Binding("CornerRadius"){Source=card});
    panel.SetBinding(Border.BorderThicknessProperty,new Binding("BorderThickness"){Source=card});
    Grid.SetRow(panel,Grid.GetRow(card));
    layout.Children.Insert(0,panel);
   }
  }
 }
}
