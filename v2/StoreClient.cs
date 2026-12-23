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
 static void Note(string text){
  try{
   Directory.CreateDirectory(Library.Root);
   var file=Path.Combine(Library.Root,"stores.log");
   if(File.Exists(file)&&new FileInfo(file).Length>100000)File.Delete(file);
   File.AppendAllText(file,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  клиент: "+text+"\n");
  }catch{}
 }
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
 static void Finish(IntPtr window,string why){
  Note("завершение: "+why);
  try{PadMouse.Stop();}catch(Exception ex){Note("PadMouse.Stop: "+ex.Message);}
  try{if(window!=IntPtr.Zero&&IsWindow(window))ShowWindow(window,6);}catch(Exception ex){Note("сворачивание: "+ex.Message);}
  try{CloudSync.Release?.Invoke();}catch(Exception ex){Note("Release: "+ex.Message);}
  Note("готово");
 }
 public static void Open(Game game){
  Run(game,game.Launch,true);
 }
 public static void Manage(Game game,string url){
  Run(game,url,false);
 }
 static async void Run(Game game,string url,bool install){
  IntPtr window=IntPtr.Zero;
  string why="конец цикла";
  try{
   var names=game.Store=="GOG"?new[]{"GalaxyClient"}:new[]{"EpicGamesLauncher","EpicWebHelper"};
   if(url.Length==0){Finish(window,"нет адреса");return;}
   if(!install)CloudSync.Extend?.Invoke(900);
   Note((install?"открываю ":"управление: ")+game.Name);
   Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
   for(int i=0;i<80&&window==IntPtr.Zero;i++){
    await Task.Delay(500);
    window=Biggest(names);
   }
   if(window==IntPtr.Zero){Finish(window,"окно магазина не найдено");return;}
   Note("окно найдено");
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
   Note("мышь на геймпаде включена");
   var until=DateTime.Now.AddMinutes(install?15:10);
   int tick=0;
   while(DateTime.Now<until&&IsWindow(window)&&PadMouse.Active){
    await Task.Delay(1500);
    if(++tick%3==0){
     bool present=await Task.Run(()=>Stores.Scan().Any(item=>item.Id==game.Id));
     if(install&&present){why="игра установлена";break;}
     if(!install&&!present){why="игра удалена";break;}
    }
   }
   if(!PadMouse.Active)why="мышь отключена (Y или окно закрыто)";
  }catch(Exception ex){why="ошибка: "+ex.GetType().Name+": "+ex.Message;}
  Finish(window,why);
 }
}
