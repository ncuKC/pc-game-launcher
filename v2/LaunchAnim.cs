using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;
using Shapes=System.Windows.Shapes;
namespace ConsoleLauncher;
public sealed class LaunchAnim:Grid{
 const int HoldMilliseconds=1400;
 static LaunchAnim? current;
 readonly Image art=new(){Stretch=Stretch.UniformToFill,Opacity=0,RenderTransformOrigin=new Point(.5,.5)};
 readonly ScaleTransform zoom=new(1,1);
 readonly Shapes.Ellipse glow=new(){Width=1000,Height=1000,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(-380,0,0,-380),Opacity=0,IsHitTestVisible=false,RenderTransformOrigin=new Point(.5,.5),Fill=new RadialGradientBrush(Color.FromArgb(0x66,0x66,0xC0,0xF4),Colors.Transparent)};
 readonly ScaleTransform glowScale=new(.9,.9);
 readonly TextBlock label=new(){Text="З А П У С К",FontSize=22,FontWeight=FontWeights.SemiBold,Foreground=Ui.B("#66C0F4"),Opacity=0};
 readonly TextBlock title=new(){FontSize=78,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,MaxWidth=1200,Margin=new Thickness(0,10,0,0),Opacity=0,Effect=new DropShadowEffect{BlurRadius=28,ShadowDepth=0,Opacity=.85,Color=Colors.Black}};
 readonly TranslateTransform titleShift=new(0,36);
 readonly Border line=new(){Height=4,Width=0,CornerRadius=new CornerRadius(2),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,26,0,0),Background=new LinearGradientBrush(Color.FromRgb(0x66,0xC0,0xF4),Color.FromRgb(0x9B,0xE5,0x64),0)};
 readonly TextBlock status=new(){FontSize=22,Foreground=Ui.B("#9FB3C8"),Margin=new Thickness(0,22,0,0),Opacity=0};
 readonly TranslateTransform sweepShift=new(-500,0);
 int token;
 bool active;
 static LaunchAnim(){
  EventManager.RegisterClassHandler(typeof(Window),Keyboard.PreviewKeyDownEvent,new KeyEventHandler(OnKey));
 }
 static void OnKey(object sender,KeyEventArgs e){
  var view=current;
  if(view!=null&&view.active)e.Handled=true;
 }
 public LaunchAnim(){
  current=this;
  Library.Launching+=OnLaunch;
  Visibility=Visibility.Collapsed;
  Background=Brushes.Black;
  var canvas=new Grid{Width=1920,Height=1080};
  art.RenderTransform=zoom;
  canvas.Children.Add(art);
  canvas.Children.Add(new Border{IsHitTestVisible=false,Width=1400,HorizontalAlignment=HorizontalAlignment.Left,Background=Ui.Gradient(new Point(0,0),new Point(1,0),245,0)});
  canvas.Children.Add(new Border{IsHitTestVisible=false,Height=720,VerticalAlignment=VerticalAlignment.Bottom,Background=Ui.Gradient(new Point(0,0),new Point(0,1),0,250)});
  glow.RenderTransform=glowScale;
  canvas.Children.Add(glow);
  title.RenderTransform=titleShift;
  var stack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(130,0,0,190)};
  stack.Children.Add(label);
  stack.Children.Add(title);
  stack.Children.Add(line);
  stack.Children.Add(status);
  canvas.Children.Add(stack);
  var sweep=new Border{Width=500,Height=4,HorizontalAlignment=HorizontalAlignment.Left,RenderTransform=sweepShift,Background=new LinearGradientBrush(new GradientStopCollection{new GradientStop(Colors.Transparent,0),new GradientStop(Color.FromRgb(0x66,0xC0,0xF4),.5),new GradientStop(Colors.Transparent,1)},new Point(0,0),new Point(1,0))};
  canvas.Children.Add(new Border{Height=4,VerticalAlignment=VerticalAlignment.Bottom,Background=Ui.B("#22FFFFFF"),ClipToBounds=true,Child=sweep});
  Children.Add(new Viewbox{Stretch=Stretch.Uniform,Child=canvas});
 }
 static void OnLaunch(string id){
  var view=current;
  if(view==null||!view.Dispatcher.CheckAccess())return;
  try{view.Run(id);}catch{view.Reset();}
 }
 static string RunningApp(){
  try{
   var raw=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0);
   return raw is int value&&value!=0?value.ToString():"";
  }catch{return "";}
 }
 static void Pause(int milliseconds){
  var frame=new DispatcherFrame();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(milliseconds)};
  timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};
  timer.Start();
  Dispatcher.PushFrame(frame);
 }
 void Reset(){
  active=false;
  Visibility=Visibility.Collapsed;
  Gamepad.Blocked=false;
 }
 void Run(string id){
  if(active)return;
  active=true;
  int mine=++token;
  Gamepad.Blocked=true;
  bool steam=id.Length>0&&id.All(char.IsDigit);
  title.Text=Art.Names.TryGetValue(id,out var name)?name:"";
  status.Text=steam?"Запуск через Steam…":"Запуск…";
  art.BeginAnimation(OpacityProperty,null);
  art.Opacity=0;
  art.Source=null;
  var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
  var sine=new SineEase{EasingMode=EasingMode.EaseInOut};
  var slow=TimeSpan.FromSeconds(16);
  zoom.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(1,1.16,slow));
  zoom.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(1,1.16,slow));
  Visibility=Visibility.Visible;
  BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(260)));
  label.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(420)){BeginTime=TimeSpan.FromMilliseconds(180)});
  title.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(480)){BeginTime=TimeSpan.FromMilliseconds(260)});
  titleShift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(36,0,TimeSpan.FromMilliseconds(640)){BeginTime=TimeSpan.FromMilliseconds(260),EasingFunction=ease});
  line.BeginAnimation(WidthProperty,new DoubleAnimation(0,560,TimeSpan.FromMilliseconds(760)){BeginTime=TimeSpan.FromMilliseconds(380),EasingFunction=ease});
  status.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(420)){BeginTime=TimeSpan.FromMilliseconds(760)});
  glow.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(900)));
  var pulse=new DoubleAnimation(.9,1.12,TimeSpan.FromSeconds(2.4)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=sine};
  glowScale.BeginAnimation(ScaleTransform.ScaleXProperty,pulse);
  glowScale.BeginAnimation(ScaleTransform.ScaleYProperty,pulse);
  sweepShift.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-500,1920,TimeSpan.FromMilliseconds(1500)){RepeatBehavior=RepeatBehavior.Forever,EasingFunction=sine});
  Sound.Play("open");
  _=LoadArt(id,mine);
  _=Finish(id,mine,steam);
  Pause(HoldMilliseconds);
 }
 async Task LoadArt(string id,int mine){
  try{
   var image=await Art.Hero(id);
   if(image==null||mine!=token||!active)return;
   art.Source=image;
   art.BeginAnimation(OpacityProperty,new DoubleAnimation(0,.85,TimeSpan.FromMilliseconds(650)));
  }catch{}
 }
 async Task Finish(string id,int mine,bool steam){
  try{
   await Task.Delay(HoldMilliseconds);
   var limit=DateTime.Now.AddSeconds(steam?25:6);
   while(mine==token&&DateTime.Now<limit){
    await Task.Delay(300);
    if(steam&&RunningApp()==id)break;
   }
   if(mine!=token)return;
   if(steam)await Task.Delay(500);
   BeginAnimation(OpacityProperty,new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(450)));
   await Task.Delay(480);
  }catch{}
  finally{
   if(mine==token)Reset();
  }
 }
}
