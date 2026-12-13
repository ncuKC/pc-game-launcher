using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
namespace ConsoleLauncher;
public sealed class SaverDownload:Grid{
 const double BarWidth=600;
 readonly MainWindow window;
 readonly FieldInfo? saverField=typeof(MainWindow).GetField("saver",BindingFlags.NonPublic|BindingFlags.Instance);
 readonly TextBlock name=new(){FontSize=30,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=620,Margin=new Thickness(0,6,0,0)};
 readonly TextBlock info=new(){FontSize=22,Foreground=Ui.B("#9FB3C8"),Margin=new Thickness(0,6,0,0)};
 readonly Border fill=new(){Height=6,Width=0,CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Left,Background=Ui.B("#66C0F4")};
 bool shown;
 int token;
 public SaverDownload(MainWindow window){
  this.window=window;
  Visibility=Visibility.Collapsed;
  Opacity=0;
  IsHitTestVisible=false;
  var canvas=new Grid{Width=1920,Height=1080,IsHitTestVisible=false};
  var stack=new StackPanel();
  stack.Children.Add(new TextBlock{Text="З А Г Р У З К А",FontSize=16,FontWeight=FontWeights.SemiBold,Foreground=Ui.B("#66C0F4")});
  stack.Children.Add(name);
  stack.Children.Add(info);
  var track=new Grid{Width=BarWidth,Height=6,Margin=new Thickness(0,16,0,0),HorizontalAlignment=HorizontalAlignment.Left};
  track.Children.Add(new Border{Height=6,CornerRadius=new CornerRadius(3),Background=Ui.B("#33FFFFFF")});
  track.Children.Add(fill);
  stack.Children.Add(track);
  canvas.Children.Add(new Border{HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(80,70,0,0),Padding=new Thickness(28,20,28,24),MinWidth=BarWidth+56,CornerRadius=new CornerRadius(16),Background=Ui.B("#D00B0F15"),BorderBrush=Ui.B("#33FFFFFF"),BorderThickness=new Thickness(1),Child=stack});
  Children.Add(new Viewbox{Stretch=Stretch.Uniform,Child=canvas});
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  timer.Tick+=(_,_)=>{try{Update();}catch{}};
  timer.Start();
 }
 static string Speed(double bytes){
  if(bytes>=1048576)return (bytes/1048576).ToString("0.0")+" МБ/с";
  if(bytes>=1024)return (bytes/1024).ToString("0")+" КБ/с";
  return "";
 }
 void Update(){
  bool saverOn=saverField?.GetValue(window) is true;
  var list=Downloads.Latest;
  bool fresh=(DateTime.Now-Downloads.LatestAt).TotalSeconds<15;
  var item=fresh&&list.Count>0?list.OrderByDescending(entry=>entry.Percent).First():null;
  if(!saverOn||item==null){
   if(shown)Hide();
   return;
  }
  name.Text=item.Name;
  var parts=new List<string>{item.Percent>=0?item.Percent+" %":"подготовка"};
  var speed=Speed(item.Speed);
  if(speed.Length>0)parts.Add(speed);
  if(list.Count>1)parts.Add("ещё "+(list.Count-1));
  info.Text=string.Join("  ·  ",parts);
  double width=item.Percent>=0?BarWidth*item.Percent/100.0:0;
  fill.BeginAnimation(WidthProperty,new DoubleAnimation(width,TimeSpan.FromMilliseconds(500)));
  if(!shown){
   shown=true;
   token++;
   Visibility=Visibility.Visible;
   BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(500)));
  }
 }
 async void Hide(){
  shown=false;
  int mine=++token;
  BeginAnimation(OpacityProperty,new DoubleAnimation(Opacity,0,TimeSpan.FromMilliseconds(400)));
  await Task.Delay(450);
  if(mine==token&&!shown)Visibility=Visibility.Collapsed;
 }
}
