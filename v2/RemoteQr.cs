using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace ConsoleLauncher;
public sealed class RemoteQr:Grid{
 [StructLayout(LayoutKind.Sequential)]
 struct XState{public uint Packet;public ushort Buttons;public byte Left;public byte Right;public short LX;public short LY;public short RX;public short RY;}
 [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")]
 static extern uint XInputGetState(uint index,out XState state);
 const ushort BtnA=0x1000,BtnB=0x2000;
 static RemoteQr? current;
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(30)};
 readonly Image qr=new(){Width=460,Height=460,Stretch=Stretch.Uniform};
 readonly TextBlock link=new(){FontSize=30,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,20,0,0)};
 readonly TextBlock alt=new(){FontSize=22,Foreground=Ui.B("#9FB3C8"),HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,8,0,0)};
 readonly TextBlock note=new(){FontSize=22,Foreground=Ui.B("#C9D6E2"),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,MaxWidth=1100,Margin=new Thickness(0,18,0,0)};
 ushort before;
 DateTime ignoreUntil=DateTime.MinValue;
 static RemoteQr(){
  EventManager.RegisterClassHandler(typeof(Window),Keyboard.PreviewKeyDownEvent,new KeyEventHandler(OnKey));
 }
 static void OnKey(object sender,KeyEventArgs e){
  var view=current;
  if(view==null||view.Visibility!=Visibility.Visible||e.Handled)return;
  if(e.Key==Key.Escape||e.Key==Key.Enter||e.Key==Key.Back){
   view.Close();
   e.Handled=true;
  }
 }
 public static void Request(){
  var view=current;
  view?.Dispatcher.BeginInvoke(new Action(()=>view.Open()));
 }
 public RemoteQr(){
  current=this;
  Visibility=Visibility.Collapsed;
  Background=Ui.B("#F20B0F15");
  var canvas=new Grid{Width=1920,Height=1080};
  var stack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  stack.Children.Add(new TextBlock{Text="Пульт на телефоне",FontSize=44,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,24)});
  RenderOptions.SetBitmapScalingMode(qr,BitmapScalingMode.NearestNeighbor);
  stack.Children.Add(new Border{Background=Brushes.White,Padding=new Thickness(20),CornerRadius=new CornerRadius(12),HorizontalAlignment=HorizontalAlignment.Center,Child=qr});
  stack.Children.Add(link);
  stack.Children.Add(alt);
  stack.Children.Add(note);
  stack.Children.Add(new TextBlock{Text="B — закрыть",FontSize=22,Foreground=Ui.B("#8F98A0"),HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,24,0,0)});
  canvas.Children.Add(stack);
  Children.Add(new Viewbox{Stretch=Stretch.Uniform,Child=canvas});
  timer.Tick+=(_,_)=>Poll();
 }
 void Open(){
  if(Visibility==Visibility.Visible)return;
  if(!Remote.Enabled)Remote.Enabled=true;
  Gamepad.Blocked=true;
  try{
   var image=new BitmapImage();
   using(var stream=new MemoryStream(Remote.Qr())){
    image.BeginInit();
    image.CacheOption=BitmapCacheOption.OnLoad;
    image.StreamSource=stream;
    image.EndInit();
   }
   image.Freeze();
   qr.Source=image;
  }catch{}
  link.Text=Remote.Url;
  alt.Text="Или по имени: "+Remote.NameUrl;
  note.Text=Remote.Running
   ?"Наведите камеру телефона на QR-код. Телефон должен быть в той же Wi‑Fi сети. Адрес постоянный: добавьте страницу в закладки или на экран «Домой». В Safari на iPhone может появиться предупреждение о сертификате: нажмите «Показать подробности» → «Посетить этот веб-сайт» (это ваш собственный ПК). Если адрес перестанет открываться, у ПК сменился IP — покажите этот экран снова или зафиксируйте IP для ПК в роутере. При первом включении Windows может спросить доступ в сеть — разрешите для частных сетей."
   :"Не удалось запустить пульт: все порты в диапазоне заняты.";
  ignoreUntil=DateTime.Now.AddMilliseconds(500);
  before=0xFFFF;
  Visibility=Visibility.Visible;
  timer.Start();
 }
 void Close(){
  if(Visibility!=Visibility.Visible)return;
  timer.Stop();
  Visibility=Visibility.Collapsed;
  _=Task.Delay(400).ContinueWith(_=>Dispatcher.BeginInvoke(new Action(()=>{if(Visibility!=Visibility.Visible)Gamepad.Blocked=false;})));
 }
 void Poll(){
  var window=Window.GetWindow(this);
  if(window==null||!window.IsActive)return;
  XState state=default;
  bool got=false;
  try{
   for(uint index=0;index<4&&!got;index++){
    if(XInputGetState(index,out var next)==0){state=next;got=true;}
   }
  }catch{timer.Stop();return;}
  if(!got)return;
  ushort buttons=state.Buttons;
  if(before==0xFFFF)before=buttons;
  ushort pressed=(ushort)(buttons&~before);
  before=buttons;
  if(DateTime.Now<ignoreUntil)return;
  if((pressed&(BtnA|BtnB))!=0)Close();
 }
}
