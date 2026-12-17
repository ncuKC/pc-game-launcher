using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
namespace ConsoleLauncher;
public static class StoreClient{
 delegate bool EnumProc(IntPtr window,IntPtr param);
 [StructLayout(LayoutKind.Sequential)]
 struct Rect{public int Left,Top,Right,Bottom;}
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback,IntPtr param);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Rect rect);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
 [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr window);
 [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 static IntPtr Biggest(string[] names){
  IntPtr best=IntPtr.Zero;
  long area=0;
  var cache=new Dictionary<uint,bool>();
  EnumWindows((window,_)=>{
   try{
    if(!IsWindowVisible(window))return true;
    if(!GetWindowRect(window,out var rect))return true;
    long size=(long)(rect.Right-rect.Left)*(rect.Bottom-rect.Top);
    if(rect.Right-rect.Left<500||rect.Bottom-rect.Top<350)return true;
    GetWindowThreadProcessId(window,out var pid);
    if(pid==0||pid==Environment.ProcessId)return true;
    if(!cache.TryGetValue(pid,out var match)){
     try{
      using var process=Process.GetProcessById((int)pid);
      match=names.Any(name=>process.ProcessName.StartsWith(name,StringComparison.OrdinalIgnoreCase));
     }catch{match=false;}
     cache[pid]=match;
    }
    if(match&&size>area){area=size;best=window;}
   }catch{}
   return true;
  },IntPtr.Zero);
  return best;
 }
 static void Focus(IntPtr window){
  try{
   keybd_event(0x87,0,0,UIntPtr.Zero);
   keybd_event(0x87,0,2,UIntPtr.Zero);
   ShowWindow(window,9);
   BringWindowToTop(window);
   SetForegroundWindow(window);
  }catch{}
 }
 static void Finish(IntPtr window){
  try{PadMouse.Stop();}catch{}
  try{if(window!=IntPtr.Zero&&IsWindow(window))ShowWindow(window,6);}catch{}
  try{CloudSync.Release?.Invoke();}catch{}
 }
 public static async void Open(Game game){
  IntPtr window=IntPtr.Zero;
  try{
   var names=game.Store=="GOG"?new[]{"GalaxyClient"}:new[]{"EpicGamesLauncher","EpicWebHelper"};
   if(game.Launch.Length==0){Finish(window);return;}
   CloudSync.Log("клиент магазина: открываю "+game.Name);
   Process.Start(new ProcessStartInfo(game.Launch){UseShellExecute=true});
   for(int i=0;i<80&&window==IntPtr.Zero;i++){
    await Task.Delay(500);
    window=Biggest(names);
   }
   if(window==IntPtr.Zero){Finish(window);return;}
   await Task.Delay(1500);
   Focus(window);
   await Task.Delay(300);
   int cx=640,cy=360;
   if(GetWindowRect(window,out var rect)){
    cx=(rect.Left+rect.Right)/2;
    cy=(rect.Top+rect.Bottom)/2;
   }
   var handle=window;
   PadMouse.Start(()=>IsWindow(handle),900,cx,cy);
   var until=DateTime.Now.AddMinutes(15);
   int tick=0;
   while(DateTime.Now<until&&IsWindow(window)&&PadMouse.Active){
    await Task.Delay(1500);
    if(++tick%3==0&&await Task.Run(()=>Stores.Scan().Any(item=>item.Id==game.Id)))break;
   }
  }catch{}
  Finish(window);
 }
}
