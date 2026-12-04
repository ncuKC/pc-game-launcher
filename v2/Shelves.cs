using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
namespace ConsoleLauncher;
public sealed class Shelves:Grid{
 const int Columns=5;
 const double ShortShelf=430,TallShelf=660;
 static string Short(string store)=>store switch{"Epic Games"=>"EPIC","Свои"=>"СВОИ",_=>store.ToUpperInvariant()};
 public static readonly DependencyProperty PosProperty=DependencyProperty.Register("Pos",typeof(double),typeof(Shelves),new PropertyMetadata(0.0,(d,e)=>((Shelves)d).vertical.ScrollToVerticalOffset((double)e.NewValue)));
 public double Pos{get=>(double)GetValue(PosProperty);set=>SetValue(PosProperty,value);}
 sealed class Tile:Border{
  public Game Game{get;}
  readonly ScaleTransform scale=new(1,1);
  readonly double rest;
  readonly Image face=new(){Stretch=Stretch.UniformToFill};
  readonly TextBlock label;
  bool loaded;
  public Tile(Game game,bool big){
   Game=game;
   rest=game.Installed?.85:.5;
   Width=big?392:280;Height=big?220:158;Margin=new Thickness(0,21,28,21);
   CornerRadius=new CornerRadius(6);
   BorderThickness=new Thickness(3);BorderBrush=Brushes.Transparent;
   Background=Ui.B("#1A2432");Opacity=rest;
   RenderTransformOrigin=new Point(.5,.5);RenderTransform=scale;
   var holder=new Grid{ClipToBounds=true};
   Child=holder;
   holder.Children.Add(face);
   label=new TextBlock{Text=game.Name,FontSize=big?24:18,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(10,0,10,10),Visibility=Visibility.Collapsed};
   holder.Children.Add(label);
   holder.Children.Add(new Border{Background=Ui.B("#B3000000"),CornerRadius=new CornerRadius(3),Padding=new Thickness(6,2,6,2),Margin=new Thickness(8),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Child=new TextBlock{Text=big?"ПОСЛЕДНЯЯ · "+Short(game.Store):Short(game.Store),FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White}});
   if(!game.Installed){
    holder.Children.Add(new Border{Background=Ui.B("#CC1B2838"),CornerRadius=new CornerRadius(3),Padding=new Thickness(6,2,6,2),Margin=new Thickness(8),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Child=new TextBlock{Text="НЕ УСТАНОВЛЕНО",FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=Ui.B("#9FB3C8")}});
   }
  }
  public async void LoadArt(){
   if(loaded)return;
   loaded=true;
   face.Source=await Art.Wide(Game.Id);
   if(face.Source==null)label.Visibility=Visibility.Visible;
  }
  public void SetFocus(bool on){
   double size=on?1.12:1;
   Panel.SetZIndex(this,on?10:0);
   BorderBrush=on?Brushes.White:Brushes.Transparent;
   var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
   var span=TimeSpan.FromMilliseconds(160);
   scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(size,span){EasingFunction=ease});
   scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(size,span){EasingFunction=ease});
   BeginAnimation(OpacityProperty,new DoubleAnimation(on?1:rest,span));
  }
 }
 readonly StackPanel host=new(){Margin=new Thickness(0,0,0,270)};
 readonly ScrollViewer vertical=new(){Height=ShortShelf,VerticalAlignment=VerticalAlignment.Bottom,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};
 readonly StackPanel tabs=new(){Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,56,44,0)};
 readonly TextBlock caption=new(){FontSize=16,FontWeight=FontWeights.SemiBold,Foreground=Ui.B("#66C0F4"),Margin=new Thickness(0,0,0,8)};
 readonly Image logo=new(){Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left,MaxWidth=620,MaxHeight=150,Visibility=Visibility.Collapsed};
 readonly TextBlock title=new(){FontSize=48,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=1200,HorizontalAlignment=HorizontalAlignment.Left,Visibility=Visibility.Collapsed};
 readonly TextBlock meta=new(){FontSize=20,Foreground=Ui.B("#C6D4DF"),MinHeight=26,Margin=new Thickness(0,8,0,0)};
 readonly List<List<Tile>> lines=new();
 readonly List<double> tops=new();
 readonly List<int> lineSection=new();
 readonly List<string> sectionNames=new();
 readonly List<int> sectionCounts=new();
 Tile? active;
 int ri,ci,heroVersion;
 double shelfHeight=ShortShelf;
 public bool FixedRows;
 public string EmptyHint="Измените поиск или фильтр.";
 public event Action<Game>? Focused;
 public event Action<Game>? Opened;
 public Game? Current=>active?.Game;
 public Shelves(){
  RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
  RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  var info=new StackPanel{Margin=new Thickness(44,0,0,12),VerticalAlignment=VerticalAlignment.Bottom};
  info.Children.Add(caption);
  info.Children.Add(logo);
  info.Children.Add(title);
  info.Children.Add(meta);
  Children.Add(info);
  Children.Add(tabs);
  Grid.SetRow(vertical,1);
  vertical.Content=host;
  Children.Add(vertical);
 }
 async void ShowHero(Game game){
  int mine=++heroVersion;
  title.Text=game.Name;
  logo.Visibility=Visibility.Collapsed;
  title.Visibility=Visibility.Collapsed;
  var image=await Art.Logo(game.Id);
  if(mine!=heroVersion)return;
  if(image!=null){
   logo.Source=image;
   logo.Visibility=Visibility.Visible;
  }else title.Visibility=Visibility.Visible;
 }
 void UpdateTabs(){
  tabs.Children.Clear();
  if(sectionNames.Count<2)return;
  int current=lineSection[ri];
  for(int i=0;i<sectionNames.Count;i++){
   bool on=i==current;
   string arrow=i>current?"\u25bc  ":i<current?"\u25b2  ":"";
   var text=new TextBlock{Text=arrow+sectionNames[i]+"  "+sectionCounts[i],FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=on?Ui.B("#0E141B"):Ui.B("#C6D4DF")};
   tabs.Children.Add(new Border{CornerRadius=new CornerRadius(16),Padding=new Thickness(16,6,16,6),Margin=new Thickness(10,0,0,0),Background=on?Ui.B("#66C0F4"):Ui.B("#40000000"),Child=text});
  }
 }
 public void SetRows(IEnumerable<(string Title,List<Game> Games)> data){
  host.Children.Clear();lines.Clear();tops.Clear();lineSection.Clear();sectionNames.Clear();sectionCounts.Clear();tabs.Children.Clear();active=null;ri=ci=0;
  double y=0;
  foreach(var (name,games) in data){
   if(games.Count==0)continue;
   int section=sectionNames.Count;
   sectionNames.Add(name);
   sectionCounts.Add(games.Count);
   bool featured=name=="Установленные"&&games[0].LastPlayed>0&&games[0].LastPlayed>=games.Max(item=>item.LastPlayed);
   for(int start=0;start<games.Count;start+=Columns){
    bool first=featured&&start==0;
    var list=new List<Tile>();
    double height=first?262:200;
    var strip=new StackPanel{Orientation=Orientation.Horizontal,Height=height,Margin=new Thickness(44,0,0,34)};
    int index=0;
    foreach(var game in games.Skip(start).Take(Columns)){var tile=new Tile(game,first&&index==0);list.Add(tile);strip.Children.Add(tile);index++;}
    tops.Add(y);
    if(start==0){
     host.Children.Add(new TextBlock{Text=name+"  \u00b7  "+games.Count,FontSize=22,FontWeight=FontWeights.Bold,Foreground=Ui.B(name=="Установленные"?"#9BE564":"#9FB3C8"),Height=36,Margin=new Thickness(44,0,0,0)});
     y+=36;
    }
    host.Children.Add(strip);
    y+=height+34;
    lines.Add(list);
    lineSection.Add(section);
   }
  }
  if(lines.Count==0){
   heroVersion++;
   caption.Text="";
   logo.Visibility=Visibility.Collapsed;
   title.Text="Ничего не найдено";
   title.Visibility=Visibility.Visible;
   meta.Text=EmptyHint;
   return;
  }
  Place(false);
 }
 void Place(bool notify){
  if(lines.Count==0)return;
  ri=Math.Clamp(ri,0,lines.Count-1);
  ci=Math.Clamp(ci,0,lines[ri].Count-1);
  active?.SetFocus(false);
  active=lines[ri][ci];
  active.SetFocus(true);
  for(int r=Math.Max(0,ri-1);r<=Math.Min(lines.Count-1,ri+2);r++){
   foreach(var tile in lines[r])tile.LoadArt();
  }
  var game=active.Game;
  caption.Text=(game.Installed?"УСТАНОВЛЕНО":"В КОЛЛЕКЦИИ")+" \u00b7 "+game.Store.ToUpperInvariant();
  ShowHero(game);
  meta.Text=game.LastPlayed>0?(game.Installed?"Последняя активность: ":"Добавлена или запускалась: ")+DateTimeOffset.FromUnixTimeSeconds(game.LastPlayed).LocalDateTime.ToString("d MMMM yyyy"):"";
  UpdateTabs();
  Scroll(notify);
  if(!notify)Dispatcher.BeginInvoke(new Action(()=>Scroll(false)),DispatcherPriority.Loaded);
  Focused?.Invoke(game);
 }
 void Scroll(bool animate){
  if(lines.Count==0||ri>=tops.Count)return;
  double target=tops[ri];
  double height=sectionNames[lineSection[ri]]=="Не установленные"?TallShelf:ShortShelf;
  var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
  var span=TimeSpan.FromMilliseconds(340);
  if(animate){
   if(Math.Abs(shelfHeight-height)>1){
    double from=vertical.ActualHeight>1?vertical.ActualHeight:shelfHeight;
    vertical.BeginAnimation(HeightProperty,new DoubleAnimation(from,height,span){EasingFunction=ease});
    shelfHeight=height;
   }
   BeginAnimation(PosProperty,new DoubleAnimation(vertical.VerticalOffset,target,span){EasingFunction=ease});
  }else{
   vertical.BeginAnimation(HeightProperty,null);
   vertical.Height=height;
   shelfHeight=height;
   BeginAnimation(PosProperty,null);
   vertical.ScrollToVerticalOffset(target);
  }
 }
 public void Move(int dx,int dy){
  if(lines.Count==0)return;
  int n=lines.Count;
  int r=ri,c=ci;
  if(dy!=0){
   r=((ri+dy)%n+n)%n;
   c=Math.Min(ci,lines[r].Count-1);
  }else{
   c=ci+dx;
   if(c>=lines[ri].Count){r=(ri+1)%n;c=0;}
   else if(c<0){r=(ri-1+n)%n;c=lines[r].Count-1;}
  }
  if(r==ri&&c==ci)return;
  ri=r;ci=c;
  Place(true);
 }
 public bool Select(string id){
  for(int r=0;r<lines.Count;r++){
   for(int c=0;c<lines[r].Count;c++){
    if(lines[r][c].Game.Id==id){
     ri=r;ci=c;
     Place(true);
     return true;
    }
   }
  }
  return false;
 }
 public void Open(){if(active!=null)Opened?.Invoke(active.Game);}
}
