using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Shapes=System.Windows.Shapes;
namespace ConsoleLauncher;
public sealed class RestartNotice:Window{
 public RestartNotice(){
  WindowStyle=WindowStyle.None;
  ResizeMode=ResizeMode.NoResize;
  WindowState=WindowState.Maximized;
  Topmost=true;
  ShowInTaskbar=false;
  Cursor=Cursors.None;
  Background=Ui.B("#100C03");
  var root=new Grid{Width=1920,Height=1080,Background=Ui.B("#100C03")};
  var glowScale=new ScaleTransform(.85,.85);
  root.Children.Add(new Shapes.Ellipse{Width=1200,Height=1200,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Fill=new RadialGradientBrush(Color.FromArgb(0x70,0xFF,0xC1,0x07),Colors.Transparent),RenderTransformOrigin=new Point(.5,.5),RenderTransform=glowScale});
  var pulse=new DoubleAnimation(.85,1.08,TimeSpan.FromSeconds(2.2)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
  glowScale.BeginAnimation(ScaleTransform.ScaleXProperty,pulse);
  glowScale.BeginAnimation(ScaleTransform.ScaleYProperty,pulse);
  root.Children.Add(new TextBlock{Text="\u26a0",FontSize=150,Foreground=Ui.B("#FFC107"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,-230,0,0)});
  root.Children.Add(new TextBlock{Text="Лаунчер завершился с ошибкой и был перезапущен",FontSize=56,FontWeight=FontWeights.Light,Foreground=Ui.B("#FFE082"),TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,MaxWidth=1500,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,40,0,0)});
  root.Children.Add(new TextBlock{Text="Продолжаем работу…",FontSize=24,Foreground=Ui.B("#C9B26A"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,250,0,0)});
  var bar=new TranslateTransform(-150,0);
  var track=new Border{Width=420,Height=4,CornerRadius=new CornerRadius(2),Background=Ui.B("#33FFC107"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,340,0,0),ClipToBounds=true};
  track.Child=new Border{Width=150,Height=4,CornerRadius=new CornerRadius(2),Background=Ui.B("#FFC107"),HorizontalAlignment=HorizontalAlignment.Left,RenderTransform=bar};
  bar.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-150,420,TimeSpan.FromMilliseconds(1300)){RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
  root.Children.Add(track);
  Content=new Viewbox{Stretch=Stretch.Uniform,Child=root};
  Loaded+=(_,_)=>{
   var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(4500)};
   timer.Tick+=(_,_)=>{
    timer.Stop();
    var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(500));
    fade.Completed+=(_,_)=>Close();
    BeginAnimation(OpacityProperty,fade);
   };
   timer.Start();
  };
  Closed+=(_,_)=>{
   try{Application.Current?.MainWindow?.Activate();}catch{}
  };
 }
}
