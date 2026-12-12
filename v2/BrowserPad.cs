using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
namespace ConsoleLauncher;
public static class BrowserPad{
 [StructLayout(LayoutKind.Sequential)]
 struct Rect{public int Left,Top,Right,Bottom;}
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Rect rect);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
 static readonly HashSet<string> Names=new(StringComparer.OrdinalIgnoreCase){"chrome","msedge","firefox","opera","brave","vivaldi","iexplore","browser","yandex","waterfox","librewolf","zen","arc","chromium"};
 static DispatcherTimer? timer;
 static IntPtr controlled,suppressed,checkedWindow;
 static bool checkedBrowser;
 public static void Init(){
  timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.5)};
  timer.Tick+=(_,_)=>Tick();
  timer.Start();
 }
 static string? ProcessName(IntPtr window){
  try{
   GetWindowThreadProcessId(window,out var pid);
   if(pid==0||pid==Environment.ProcessId)return null;
   using var process=Process.GetProcessById((int)pid);
   return process.ProcessName;
  }catch{return null;}
 }
 static void Tick(){
  try{
   var window=GetForegroundWindow();
   if(window==IntPtr.Zero)return;
   if(window!=suppressed)suppressed=IntPtr.Zero;
   if(PadMouse.Active)return;
   if(controlled!=IntPtr.Zero){
    if(window==controlled)suppressed=controlled;
    controlled=IntPtr.Zero;
   }
   if(window==suppressed)return;
   if(window!=checkedWindow){
    var name=ProcessName(window);
    checkedWindow=window;
    checkedBrowser=name!=null&&Names.Contains(name);
    if(!checkedBrowser)return;
    CloudSync.Log("браузер в фокусе ("+name+"): контроллер работает как мышь");
   }
   if(!checkedBrowser)return;
   if(!GetWindowRect(window,out var rect))return;
   int cx=(rect.Left+rect.Right)/2,cy=(rect.Top+rect.Bottom)/2;
   controlled=window;
   var handle=window;
   PadMouse.Start(()=>GetForegroundWindow()==handle&&IsWindow(handle),21600,cx,cy,true);
  }catch{}
 }
}
