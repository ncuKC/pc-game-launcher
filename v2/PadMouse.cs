using System.Runtime.InteropServices;
using System.Windows.Threading;
namespace ConsoleLauncher;
public static class PadMouse{
 [StructLayout(LayoutKind.Sequential)]
 struct XState{public uint Packet;public ushort Buttons;public byte Left;public byte Right;public short LX;public short LY;public short RX;public short RY;}
 [StructLayout(LayoutKind.Sequential)]
 struct Point{public int X;public int Y;}
 [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")] static extern uint XInputGetState(uint index,out XState state);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern void mouse_event(uint flags,int dx,int dy,int data,UIntPtr extra);
 [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")] static extern bool SpiGet(uint action,uint param,ref int value,uint flags);
 [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")] static extern bool SpiSet(uint action,uint param,IntPtr value,uint flags);
 const uint LeftDown=0x0002,LeftUp=0x0004,Wheel=0x0800,Move=0x0001;
 const uint GetVanish=0x1020,SetVanish=0x1021;
 const ushort Up=0x0001,Down=0x0002,Left=0x0004,Right=0x0008,BtnA=0x1000,BtnB=0x2000,BtnX=0x4000,BtnY=0x8000,BtnLb=0x0100,BtnRb=0x0200,BtnBack=0x0020;
 const double Speed=1100;
 static DispatcherTimer? timer;
 static Func<bool>? stay;
 static DateTime until,last;
 static ushort previous;
 static bool held,vanishSaved,browserKeys;
 static int vanishWas;
 static double fx,fy,wheel;
 public static bool Active=>stay!=null;
 static (double,double) Stick(short x,short y,int dead){
  double ax=x,ay=y;
  double magnitude=Math.Sqrt(ax*ax+ay*ay);
  if(magnitude<dead)return (0,0);
  double norm=Math.Min(1,(magnitude-dead)/(32767.0-dead));
  double curve=Math.Pow(norm,1.6);
  return (ax/magnitude*curve,ay/magnitude*curve);
 }
 static void Jiggle(){
  try{
   mouse_event(Move,1,0,0,UIntPtr.Zero);
   mouse_event(Move,-1,0,0,UIntPtr.Zero);
  }catch{}
 }
 static void Tap(byte key){
  keybd_event(key,0,0,UIntPtr.Zero);
  keybd_event(key,0,2,UIntPtr.Zero);
  Jiggle();
 }
 static void Combo(byte key){
  keybd_event(0x12,0,0,UIntPtr.Zero);
  keybd_event(key,0,0,UIntPtr.Zero);
  keybd_event(key,0,2,UIntPtr.Zero);
  keybd_event(0x12,0,2,UIntPtr.Zero);
 }
 public static void Start(Func<bool> keep,int seconds,int centerX,int centerY,bool browser=false){
  Stop();
  stay=keep;
  browserKeys=browser;
  until=DateTime.Now.AddSeconds(seconds);
  last=DateTime.Now;
  previous=0xFFFF;
  fx=fy=wheel=0;
  try{
   if(!vanishSaved){
    vanishWas=0;
    SpiGet(GetVanish,0,ref vanishWas,0);
    vanishSaved=true;
    SpiSet(SetVanish,0,IntPtr.Zero,0);
   }
  }catch{}
  try{SetCursorPos(centerX,centerY);}catch{}
  Jiggle();
  timer??=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
  timer.Tick-=Tick;
  timer.Tick+=Tick;
  timer.Start();
  CloudSync.Log("PadMouse: старт ("+seconds+" с)");
 }
 public static void Stop(){
  if(held){
   try{mouse_event(LeftUp,0,0,0,UIntPtr.Zero);}catch{}
   held=false;
  }
  if(vanishSaved){
   try{SpiSet(SetVanish,0,(IntPtr)(vanishWas!=0?1:0),0);}catch{}
   vanishSaved=false;
  }
  stay=null;
  browserKeys=false;
  timer?.Stop();
 }
 static void StopWhy(string reason){
  CloudSync.Log("PadMouse: стоп, причина: "+reason);
  Stop();
 }
 static void Tick(object? sender,EventArgs e){
  var keep=stay;
  if(keep==null){timer?.Stop();return;}
  bool alive;
  try{alive=keep();}catch{alive=false;}
  if(!alive){StopWhy("окно закрыто или установка готова");return;}
  if(DateTime.Now>until){StopWhy("истёк таймер");return;}
  XState state=default;
  bool got=false;
  try{
   for(uint i=0;i<4&&!got;i++){
    if(XInputGetState(i,out var next)==0){state=next;got=true;}
   }
  }catch{StopWhy("ошибка XInput");return;}
  if(!got)return;
  var now=DateTime.Now;
  double dt=Math.Min(.05,(now-last).TotalSeconds);
  last=now;
  var (lx,ly)=Stick(state.LX,state.LY,7849);
  var (rx,ry)=Stick(state.RX,state.RY,8689);
  double speed=Speed;
  if(state.Left>120)speed*=.35;
  if(state.Right>120)speed*=1.8;
  fx+=lx*speed*dt;
  fy+=-ly*speed*dt;
  int mx=(int)fx,my=(int)fy;
  if(mx!=0||my!=0){
   fx-=mx;
   fy-=my;
   if(GetCursorPos(out var point))SetCursorPos(point.X+mx,point.Y+my);
   Jiggle();
  }
  wheel+=ry*1400*dt;
  int notches=(int)(wheel/120)*120;
  if(notches!=0){
   wheel-=notches;
   mouse_event(Wheel,0,0,notches,UIntPtr.Zero);
  }
  ushort buttons=state.Buttons;
  if(previous==0xFFFF)previous=buttons;
  ushort pressed=(ushort)(buttons&~previous);
  ushort released=(ushort)(previous&~buttons);
  if((pressed&BtnA)!=0){mouse_event(LeftDown,0,0,0,UIntPtr.Zero);held=true;}
  if((released&BtnA)!=0&&held){mouse_event(LeftUp,0,0,0,UIntPtr.Zero);held=false;}
  if((pressed&BtnB)!=0)Tap(0x1B);
  if((pressed&BtnX)!=0)Tap(0x0D);
  if((pressed&Up)!=0)Tap(0x26);
  if((pressed&Down)!=0)Tap(0x28);
  if((pressed&Left)!=0)Tap(0x25);
  if((pressed&Right)!=0)Tap(0x27);
  if(browserKeys){
   if((pressed&BtnLb)!=0)Combo(0x25);
   if((pressed&BtnRb)!=0)Combo(0x27);
   if((pressed&BtnBack)!=0){previous=buttons;Combo(0x73);return;}
  }
  if((pressed&BtnY)!=0){previous=buttons;StopWhy("нажата Y");return;}
  previous=buttons;
 }
}
