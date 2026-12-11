using System.Collections.Concurrent;
using System.Runtime.InteropServices;
namespace ConsoleLauncher;
public sealed class Gamepad:IDisposable{
 const string Dll="SDL3.dll";
 const int RepeatDelayMs=400,RepeatIntervalMs=110;
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)]static extern bool SDL_SetHint([MarshalAs(UnmanagedType.LPUTF8Str)]string name,[MarshalAs(UnmanagedType.LPUTF8Str)]string value);
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)]static extern bool SDL_Init(uint flags);
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]static extern void SDL_Quit();
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]static extern void SDL_PumpEvents();
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr SDL_GetGamepads(out int count);
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]static extern void SDL_free(IntPtr ptr);
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr SDL_OpenGamepad(uint id);
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]static extern void SDL_CloseGamepad(IntPtr pad);
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)]static extern bool SDL_GamepadConnected(IntPtr pad);
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)]static extern bool SDL_GetGamepadButton(IntPtr pad,int button);
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]static extern short SDL_GetGamepadAxis(IntPtr pad,int axis);
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)]static extern bool SDL_PollEvent(IntPtr ev);
 [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]static extern int SDL_GetGamepadButtonLabel(IntPtr gamepad,int button);public string ButtonLabel(int code){int label=pad==IntPtr.Zero?0:SDL_GetGamepadButtonLabel(pad,code);return label switch{1=>"A",2=>"B",3=>"X",4=>"Y",5=>"×",6=>"○",7=>"□",8=>"△",_=>new[]{"A","B","X","Y"}[Math.Clamp(code,0,3)]};}IntPtr pad;bool ready;bool ltBefore,rtBefore;bool wasActive;long mutedUntil;readonly bool[] before=new bool[26];readonly long[] repeatAt=new long[26];long next;
 public double LeftX,LeftY,RightX,RightY;public bool SuppressLeftStick;public static bool Blocked;
 public static event Action<int>? Pressed;
 static readonly ConcurrentQueue<int> Injected=new();
 public static void Inject(int code){if(Injected.Count<50)Injected.Enqueue(code);}
 static double Norm(int v){double d=v/32767.0;return Math.Abs(d)<.2?0:d;}
 public Gamepad(){try{try{SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS","1");}catch(EntryPointNotFoundException){}ready=SDL_Init(0x00002000);}catch(DllNotFoundException){}catch(BadImageFormatException){}}
 public bool ComboHeld()=>ready&&pad!=IntPtr.Zero&&SDL_GetGamepadButton(pad,PadButton.Back)&&SDL_GetGamepadButton(pad,PadButton.Start);
 public IEnumerable<int> Tick(bool active){
  var result=new List<int>(TickCore(active));
  while(Injected.TryDequeue(out var code)){if(active&&!Blocked)result.Add(code);}
  if(Pressed!=null&&result.Count>0){foreach(var code in result.ToArray()){try{Pressed.Invoke(code);}catch{}}}
  return result;
 }
 IEnumerable<int> TickCore(bool active){
  LeftX=LeftY=RightX=RightY=0;
  var pressed=new List<int>();if(!ready)return pressed;
  SDL_PumpEvents();var ev=Marshal.AllocHGlobal(128);try{while(SDL_PollEvent(ev)){}}finally{Marshal.FreeHGlobal(ev);}
  if(pad!=IntPtr.Zero&&!SDL_GamepadConnected(pad)){SDL_CloseGamepad(pad);pad=IntPtr.Zero;Array.Clear(before);Array.Clear(repeatAt);ltBefore=rtBefore=false;mutedUntil=Environment.TickCount64+1500;}
  if(pad==IntPtr.Zero){var ids=SDL_GetGamepads(out int count);try{if(count>0&&ids!=IntPtr.Zero){pad=SDL_OpenGamepad(unchecked((uint)Marshal.ReadInt32(ids)));if(pad!=IntPtr.Zero)mutedUntil=Environment.TickCount64+1500;}}finally{if(ids!=IntPtr.Zero)SDL_free(ids);}}
  if(pad==IntPtr.Zero)return pressed;
  long tick=Environment.TickCount64;
  if(active&&!wasActive)mutedUntil=Math.Max(mutedUntil,tick+800);
  wasActive=active;
  if(tick<mutedUntil)active=false;
  if(Blocked)active=false;
  for(int i=0;i<26;i++){bool down=SDL_GetGamepadButton(pad,i);if(active&&down&&!before[i]){pressed.Add(i);repeatAt[i]=tick+RepeatDelayMs;}else if(active&&down&&PadButton.IsDirection(i)&&tick>=repeatAt[i]){pressed.Add(i);repeatAt[i]=tick+RepeatIntervalMs;}before[i]=down;}
  bool lt=SDL_GetGamepadAxis(pad,4)>14000,rt=SDL_GetGamepadAxis(pad,5)>14000;
  if(active&&lt&&!ltBefore)pressed.Add(PadButton.LeftTrigger);if(active&&rt&&!rtBefore)pressed.Add(PadButton.RightTrigger);
  ltBefore=lt;rtBefore=rt;
  if(active){LeftX=Norm(SDL_GetGamepadAxis(pad,0));LeftY=Norm(SDL_GetGamepadAxis(pad,1));RightX=Norm(SDL_GetGamepadAxis(pad,2));RightY=Norm(SDL_GetGamepadAxis(pad,3));}
  long now=Environment.TickCount64;
  if(active&&now>=next&&!SuppressLeftStick){int x=SDL_GetGamepadAxis(pad,0),y=SDL_GetGamepadAxis(pad,1);int dir=Math.Abs(x)>Math.Abs(y)?(x>12000?PadButton.DpadRight:x< -12000?PadButton.DpadLeft:-1):(y>12000?PadButton.DpadDown:y< -12000?PadButton.DpadUp:-1);if(dir>=0){pressed.Add(dir);next=now+180;}}
  if(active){int rightY=SDL_GetGamepadAxis(pad,3);if(rightY < -12000)pressed.Add(PadButton.ScrollUp);else if(rightY > 12000)pressed.Add(PadButton.ScrollDown);}
  return pressed;}
 public void Dispose(){if(!ready)return;if(pad!=IntPtr.Zero)SDL_CloseGamepad(pad);SDL_Quit();ready=false;}
}
