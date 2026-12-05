using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace ConsoleLauncher;
public sealed class ClipEditor:Grid{
 [StructLayout(LayoutKind.Sequential)]
 struct XState{public uint Packet;public ushort Buttons;public byte Left;public byte Right;public short LX;public short LY;public short RX;public short RY;}
 [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")]
 static extern uint XInputGetState(uint index,out XState state);
 const ushort Up=0x0001,Down=0x0002,Left=0x0004,Right=0x0008,Lb=0x0100,Rb=0x0200,BtnA=0x1000,BtnB=0x2000,BtnX=0x4000,BtnY=0x8000;
 const double TrackWidth=1500;
 public static event Action? Requested;
 public static void Request()=>Requested?.Invoke();
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(16)};
 readonly TextBlock message=new(){FontSize=24,Foreground=Ui.B("#FFE08A"),Margin=new Thickness(80,130,80,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left};
 readonly TextBlock info=new(){FontSize=26,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,Margin=new Thickness(210,935,0,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left};
 readonly TextBlock hint=new(){FontSize=20,Foreground=Ui.B("#9FB3C8"),Margin=new Thickness(80,1005,0,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left};
 readonly StackPanel listPanel=new(){Margin=new Thickness(80,210,0,0),Width=1700,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left};
 readonly Border frameBox=new(){Width=1200,Height=675,Background=Brushes.Black,CornerRadius=new CornerRadius(10),Margin=new Thickness(360,170,0,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,ClipToBounds=true,Visibility=Visibility.Collapsed};
 readonly Image frame=new(){Stretch=Stretch.Uniform};
 readonly Canvas track=new(){Width=TrackWidth,Height=40,Margin=new Thickness(210,880,0,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,Visibility=Visibility.Collapsed};
 readonly Border range=new(){Height=10,Background=Ui.B("#66C0F4"),CornerRadius=new CornerRadius(5)};
 readonly Border head=new(){Width=4,Height=34,Background=Brushes.White,CornerRadius=new CornerRadius(2)};
 readonly Border markA=new(){Width=6,Height=30,Background=Ui.B("#9BE564"),CornerRadius=new CornerRadius(3)};
 readonly Border markB=new(){Width=6,Height=30,Background=Ui.B("#FF7A7A"),CornerRadius=new CornerRadius(3),Visibility=Visibility.Collapsed};
 List<Recording> items=new();
 Recording? current;
 int mode,selected,frameSwitch;
 double position,pointA,pointB=-1,hold;
 bool busy,frameBusy;
 DateTime frameDue=DateTime.MaxValue,last=DateTime.Now,repeatAt=DateTime.MinValue,ignoreUntil=DateTime.MinValue;
 ushort before;
 bool ltBefore,rtBefore;
 public ClipEditor(){
  Visibility=Visibility.Collapsed;
  Background=Ui.B("#F20B0F15");
  var canvas=new Grid{Width=1920,Height=1080};
  canvas.Children.Add(new TextBlock{Text="Записи игр",FontSize=44,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,Margin=new Thickness(80,50,0,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left});
  canvas.Children.Add(message);
  canvas.Children.Add(listPanel);
  frameBox.Child=frame;
  canvas.Children.Add(frameBox);
  track.Children.Add(new Border{Width=TrackWidth,Height=10,Background=Ui.B("#33FFFFFF"),CornerRadius=new CornerRadius(5)});
  Canvas.SetTop(range,0);
  track.Children.Add(range);
  Canvas.SetTop(markA,-10);
  track.Children.Add(markA);
  Canvas.SetTop(markB,-10);
  track.Children.Add(markB);
  Canvas.SetTop(head,-12);
  track.Children.Add(head);
  canvas.Children.Add(track);
  canvas.Children.Add(info);
  canvas.Children.Add(hint);
  Children.Add(new Viewbox{Stretch=Stretch.Uniform,Child=canvas});
  timer.Tick+=(_,_)=>Poll();
  Requested+=()=>Dispatcher.BeginInvoke(new Action(Open));
 }
 static string Fmt(double seconds){
  var span=TimeSpan.FromSeconds(Math.Max(0,seconds));
  return span.TotalHours>=1?((int)span.TotalHours)+":"+span.Minutes.ToString("00")+":"+span.Seconds.ToString("00"):span.Minutes+":"+span.Seconds.ToString("00");
 }
 static double Norm(short value){
  double d=value/32767.0;
  return Math.Abs(d)<.24?0:d;
 }
 async void Open(){
  if(mode!=0)return;
  Gamepad.Blocked=true;
  Visibility=Visibility.Visible;
  mode=1;
  selected=0;
  ignoreUntil=DateTime.Now.AddMilliseconds(600);
  message.Text="Ищу записи…";
  Show();
  last=DateTime.Now;
  timer.Start();
  try{items=await Task.Run(Clips.Scan);}catch{items=new List<Recording>();}
  message.Text=items.Count==0?"Записей не найдено. Включите запись игры в Steam → Настройки → Запись игры.":"";
  Show();
 }
 void CloseAll(){
  mode=0;
  timer.Stop();
  current=null;
  frame.Source=null;
  Visibility=Visibility.Collapsed;
  _=Task.Delay(400).ContinueWith(_=>Dispatcher.BeginInvoke(new Action(()=>{if(mode==0)Gamepad.Blocked=false;})));
 }
 void Show(){
  bool edit=mode==2;
  listPanel.Visibility=edit?Visibility.Collapsed:Visibility.Visible;
  frameBox.Visibility=edit?Visibility.Visible:Visibility.Collapsed;
  track.Visibility=edit?Visibility.Visible:Visibility.Collapsed;
  info.Visibility=edit?Visibility.Visible:Visibility.Collapsed;
  hint.Text=edit?"◄► двигать   ·   LB/RB ±10 с   ·   LT/RT ±60 с   ·   "+Controller.Label("X")+" точка А   ·   "+Controller.Label("Y")+" точка Б   ·   "+Controller.Label("A")+" сохранить   ·   "+Controller.Label("B")+" назад":"▲▼ выбрать   ·   "+Controller.Label("A")+" открыть   ·   "+Controller.Label("B")+" закрыть";
  if(edit)return;
  listPanel.Children.Clear();
  int first=Math.Max(0,Math.Min(selected-4,items.Count-9));
  for(int index=first;index<Math.Min(items.Count,first+9);index++){
   var item=items[index];
   bool on=index==selected;
   var text=new TextBlock{Text=item.Name+"   ·   "+item.Start.ToString("d MMM HH:mm")+"   ·   "+Fmt(item.Length)+"   ·   "+(item.Clip?"клип":"фоновая запись"),FontSize=26,FontWeight=FontWeights.SemiBold,Foreground=on?Ui.B("#0E141B"):Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis};
   listPanel.Children.Add(new Border{Height=64,Margin=new Thickness(0,0,0,8),Padding=new Thickness(24,0,24,0),CornerRadius=new CornerRadius(12),Background=on?Ui.B("#66C0F4"):Ui.B("#26FFFFFF"),Child=text});
   text.VerticalAlignment=VerticalAlignment.Center;
  }
 }
 void Update(){
  if(current==null)return;
  double length=Math.Max(1,current.Length);
  double endPoint=pointB>=0?pointB:length;
  Canvas.SetLeft(head,position/length*TrackWidth-2);
  Canvas.SetLeft(range,pointA/length*TrackWidth);
  range.Width=Math.Max(2,(endPoint-pointA)/length*TrackWidth);
  Canvas.SetLeft(markA,pointA/length*TrackWidth-3);
  markB.Visibility=pointB>=0?Visibility.Visible:Visibility.Collapsed;
  Canvas.SetLeft(markB,endPoint/length*TrackWidth-3);
  info.Text="Сейчас "+Fmt(position)+" / "+Fmt(length)+"     ·     А: "+Fmt(pointA)+"     ·     Б: "+(pointB>=0?Fmt(pointB):"конец")+"     ·     длина "+Fmt(endPoint-pointA);
 }
 async void OpenRecording(Recording item){
  if(busy)return;
  busy=true;
  try{
   if(!Clips.HasFfmpeg){
    message.Text="Загрузка ffmpeg…";
    bool ok=await Clips.EnsureFfmpeg(text=>message.Text=text);
    if(!ok)return;
   }
   message.Text="";
   current=item;
   mode=2;
   position=0;
   pointA=0;
   pointB=-1;
   hold=0;
   frame.Source=null;
   Show();
   Update();
   frameDue=DateTime.Now;
  }finally{busy=false;}
 }
 async void LoadFrame(){
  var item=current;
  if(item==null)return;
  frameBusy=true;
  double target=position;
  var file=Path.Combine(Path.GetTempPath(),"sc_frame_"+(frameSwitch++%2)+".jpg");
  string? path=null;
  try{path=await Clips.Frame(item,target,file);}catch{}
  if(path!=null&&current==item){
   try{
    var image=new BitmapImage();
    image.BeginInit();
    image.CacheOption=BitmapCacheOption.OnLoad;
    image.CreateOptions=BitmapCreateOptions.IgnoreImageCache;
    image.UriSource=new Uri(path);
    image.EndInit();
    image.Freeze();
    frame.Source=image;
   }catch{}
  }
  frameBusy=false;
  if(current==item&&Math.Abs(position-target)>.05)frameDue=DateTime.Now.AddMilliseconds(100);
 }
 async void Save(){
  var item=current;
  if(item==null||busy)return;
  busy=true;
  message.Text="Сохраняю клип…";
  double start=pointA;
  double end=pointB>pointA?pointB:item.Length;
  var result=await Clips.Export(item,start,end);
  message.Text=result.Message;
  busy=false;
 }
 void Poll(){
  var now=DateTime.Now;
  double dt=Math.Min(.05,(now-last).TotalSeconds);
  last=now;
  if(mode==0)return;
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
  ushort pressed=(ushort)(buttons&~before);
  before=buttons;
  bool lt=state.Left>120,rt=state.Right>120;
  bool ltPressed=lt&&!ltBefore,rtPressed=rt&&!rtBefore;
  ltBefore=lt;
  rtBefore=rt;
  if(now<ignoreUntil)return;
  double lx=Norm(state.LX),ly=Norm(state.LY);
  if(mode==1){
   int move=0;
   if((pressed&Up)!=0)move=-1;
   else if((pressed&Down)!=0)move=1;
   else if(Math.Abs(ly)>.6&&now>=repeatAt){move=ly>0?-1:1;repeatAt=now.AddMilliseconds(220);}
   if(move!=0&&items.Count>0){
    selected=(selected+move+items.Count)%items.Count;
    Show();
   }
   if((pressed&BtnA)!=0&&items.Count>0)OpenRecording(items[selected]);
   if((pressed&BtnB)!=0)CloseAll();
   return;
  }
  if(current==null)return;
  double delta=0;
  if((pressed&Left)!=0){delta-=1;repeatAt=now.AddMilliseconds(350);}
  if((pressed&Right)!=0){delta+=1;repeatAt=now.AddMilliseconds(350);}
  if((pressed&Lb)!=0)delta-=10;
  if((pressed&Rb)!=0)delta+=10;
  if(ltPressed)delta-=60;
  if(rtPressed)delta+=60;
  if((pressed&(Left|Right))==0&&(buttons&(Left|Right))!=0&&now>=repeatAt){
   delta+=(buttons&Right)!=0?1:-1;
   repeatAt=now.AddMilliseconds(110);
  }
  if(Math.Abs(lx)>0){
   hold=Math.Min(2,hold+dt);
   delta+=lx*(3+hold*20)*dt;
  }else hold=0;
  if(delta!=0){
   position=Math.Clamp(position+delta,0,current.Length);
   Update();
   frameDue=now.AddMilliseconds(250);
  }
  if((pressed&BtnX)!=0){
   pointA=position;
   if(pointB>=0&&pointB<=pointA)pointB=-1;
   Update();
  }
  if((pressed&BtnY)!=0){
   if(position>pointA){pointB=position;message.Text="";}
   else message.Text="Точка Б должна быть правее точки А";
   Update();
  }
  if((pressed&BtnA)!=0)Save();
  if((pressed&BtnB)!=0&&!busy){
   mode=1;
   current=null;
   frame.Source=null;
   message.Text="";
   Show();
   return;
  }
  if(frameDue<=now&&!frameBusy){
   frameDue=DateTime.MaxValue;
   LoadFrame();
  }
 }
}
