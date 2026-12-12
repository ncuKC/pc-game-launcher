using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using Microsoft.Win32;
namespace ConsoleLauncher;
public static class CloudSync{
 delegate bool EnumProc(IntPtr window,IntPtr param);
 [StructLayout(LayoutKind.Sequential)]
 struct Rect{public int Left,Top,Right,Bottom;}
 [StructLayout(LayoutKind.Sequential)]
 struct Pt{public int X,Y;}
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
 [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 [DllImport("user32.dll")] static extern void mouse_event(uint flags,int dx,int dy,int data,UIntPtr extra);
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out Pt point);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback,IntPtr param);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
 [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr window);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Rect rect);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder text,int count);
 [DllImport("user32.dll")] static extern bool AttachThreadInput(uint from,uint to,bool attach);
 [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 const long BusyFlags=256|512|1024|262144|524288|1048576|2097152|4194304;
 public static Action<int>? Extend;
 public static Action? Release;
 static IntPtr pointed;
 sealed class Keeper:IDisposable{
  readonly CancellationTokenSource source=new();
  public Keeper(){
   _=Task.Run(async()=>{
    while(!source.IsCancellationRequested){
     try{Extend?.Invoke(25);}catch{}
     try{await Task.Delay(400,source.Token);}catch{break;}
    }
   });
  }
  public void Dispose(){
   try{source.Cancel();}catch{}
  }
 }
 static Keeper Away()=>new Keeper();
 public static void Log(string text){
  try{
   Directory.CreateDirectory(Library.Root);
   var file=Path.Combine(Library.Root,"install.log");
   if(File.Exists(file)&&new FileInfo(file).Length>120000)File.Delete(file);
   File.AppendAllText(file,DateTime.Now.ToString("HH:mm:ss")+"  "+text+"\n");
  }catch{}
 }
 static string Describe(IntPtr window){
  try{
   var text=new StringBuilder(256);
   GetWindowText(window,text,256);
   GetWindowRect(window,out var rect);
   GetWindowThreadProcessId(window,out var pid);
   string name="?";
   try{using var process=Process.GetProcessById((int)pid);name=process.ProcessName;}catch{}
   return "\""+text+"\" "+(rect.Right-rect.Left)+"x"+(rect.Bottom-rect.Top)+" ["+name+"]";
  }catch{return "?";}
 }
 static bool IsSteamProcess(uint pid){
  try{
   using var process=Process.GetProcessById((int)pid);
   return process.ProcessName.StartsWith("steam",StringComparison.OrdinalIgnoreCase);
  }catch{return false;}
 }
 static IntPtr SteamWindow(){
  try{
   var window=GetForegroundWindow();
   GetWindowThreadProcessId(window,out var pid);
   if(pid==0||pid==Environment.ProcessId)return IntPtr.Zero;
   return IsSteamProcess(pid)?window:IntPtr.Zero;
  }catch{return IntPtr.Zero;}
 }
 static List<IntPtr> SteamWindows(){
  var list=new List<IntPtr>();
  var cache=new Dictionary<uint,bool>();
  EnumWindows((window,_)=>{
   try{
    if(!IsWindowVisible(window))return true;
    if(!GetWindowRect(window,out var rect)||rect.Right-rect.Left<240||rect.Bottom-rect.Top<120)return true;
    GetWindowThreadProcessId(window,out var pid);
    if(pid==0||pid==Environment.ProcessId)return true;
    if(!cache.TryGetValue(pid,out var steam)){steam=IsSteamProcess(pid);cache[pid]=steam;}
    if(steam)list.Add(window);
   }catch{}
   return true;
  },IntPtr.Zero);
  return list;
 }
 static List<IntPtr> Dialogs(HashSet<IntPtr> baseline){
  var result=new List<IntPtr>();
  foreach(var window in SteamWindows()){
   if(baseline.Contains(window))continue;
   if(GetWindowRect(window,out var rect)&&rect.Right-rect.Left<1100&&rect.Bottom-rect.Top<800)result.Add(window);
  }
  return result;
 }
 static bool DialogOpen(HashSet<IntPtr> baseline)=>Dialogs(baseline).Count>0;
 static void HideDialogs(HashSet<IntPtr> baseline){
  try{
   foreach(var window in SteamWindows()){
    if(baseline.Contains(window))continue;
    Log("сворачиваем окно: "+Describe(window));
    ShowWindow(window,6);
   }
   if(pointed!=IntPtr.Zero&&IsWindow(pointed)){
    Log("сворачиваем окно Steam: "+Describe(pointed));
    ShowWindow(pointed,6);
   }
  }catch{}
  pointed=IntPtr.Zero;
 }
 static void MinimizeSteam(){
  try{
   foreach(var window in SteamWindows())ShowWindow(window,6);
  }catch{}
 }
 static string? DownloadStarted(string id){
  try{
   foreach(var folder in SteamUninstall.Folders()){
    if(Directory.Exists(Path.Combine(folder,"downloading",id)))return "папка downloading";
    var manifest=Path.Combine(folder,"appmanifest_"+id+".acf");
    if(!File.Exists(manifest))continue;
    string text;
    using(var stream=new FileStream(manifest,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
    using(var reader=new StreamReader(stream))text=reader.ReadToEnd();
    foreach(var line in text.Split('\n')){
     var parts=line.Split('"');
     if(parts.Length>=4&&parts[1]=="BytesToDownload"&&long.TryParse(parts[3],out var size)&&size>0)return "размер "+size;
    }
   }
  }catch{}
  return null;
 }
 static long Flags(string id){
  try{
   foreach(var folder in SteamUninstall.Folders()){
    var manifest=Path.Combine(folder,"appmanifest_"+id+".acf");
    if(!File.Exists(manifest))continue;
    string text;
    using(var stream=new FileStream(manifest,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
    using(var reader=new StreamReader(stream))text=reader.ReadToEnd();
    foreach(var line in text.Split('\n')){
     var parts=line.Split('"');
     if(parts.Length>=4&&parts[1]=="StateFlags"&&long.TryParse(parts[3],out var flags))return flags;
    }
   }
  }catch{}
  return 0;
 }
 static long RunningApp(){
  try{return Convert.ToInt64(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0));}catch{return 0;}
 }
 static void Key(byte key,bool up)=>keybd_event(key,0,up?2u:0u,UIntPtr.Zero);
 static void Enter(){
  Key(0x0D,false);
  Key(0x0D,true);
 }
 static void Open(string url){
  try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{}
 }
 static void Focus(IntPtr window){
  try{
   var foreground=GetForegroundWindow();
   uint other=GetWindowThreadProcessId(foreground,out _);
   uint mine=GetCurrentThreadId();
   Key(0x87,false);
   Key(0x87,true);
   if(other!=0&&other!=mine)AttachThreadInput(mine,other,true);
   ShowWindow(window,9);
   BringWindowToTop(window);
   SetForegroundWindow(window);
   if(other!=0&&other!=mine)AttachThreadInput(mine,other,false);
  }catch{}
 }
 static async Task Handle(IntPtr target,Func<bool> done,bool sticky=false){
  await Task.Delay(800);
  if(done()||!IsWindow(target)){Log("окно уже закрыто или готово: "+Describe(target));return;}
  Focus(target);
  await Task.Delay(250);
  int cx=640,cy=360;
  if(GetWindowRect(target,out var rect)){
   cx=(rect.Left+rect.Right)/2;
   cy=(rect.Top+rect.Bottom)/2;
  }
  Log("управление курсором: "+Describe(target));
  var handle=target;
  if(sticky)PadMouse.Start(()=>!done(),300,cx,cy);
  else PadMouse.Start(()=>IsWindow(handle)&&!done(),180,cx,cy);
 }
 static async Task<IntPtr> NewWindow(HashSet<IntPtr> seen,Func<bool> done,int seconds){
  for(int i=0;i<seconds*2;i++){
   await Task.Delay(500);
   if(done())return IntPtr.Zero;
   foreach(var window in SteamWindows()){
    if(!seen.Contains(window)){seen.Add(window);return window;}
   }
  }
  return IntPtr.Zero;
 }
 static async Task Watch(Func<bool> done,int seconds,bool sticky=false){
  var seen=new HashSet<IntPtr>(SteamWindows());
  for(int i=0;i<seconds*2;i++){
   await Task.Delay(500);
   if(done()){Log("установка: завершаем");break;}
   if(PadMouse.Active&&!sticky)continue;
   IntPtr target=IntPtr.Zero;
   foreach(var window in SteamWindows()){
    if(!seen.Contains(window)){target=window;break;}
   }
   if(target==IntPtr.Zero)continue;
   seen.Add(target);
   Log("новое окно: "+Describe(target));
   if(PadMouse.Active){
    await Task.Delay(500);
    if(IsWindow(target)&&!done())Focus(target);
    continue;
   }
   await Handle(target,done,sticky);
  }
 }
 public static async Task<bool> PointAtSteam(){
  IntPtr best=IntPtr.Zero;
  long area=0;
  for(int i=0;i<20&&best==IntPtr.Zero;i++){
   await Task.Delay(500);
   foreach(var window in SteamWindows()){
    if(!GetWindowRect(window,out var rect))continue;
    long size=(long)(rect.Right-rect.Left)*(rect.Bottom-rect.Top);
    if(size>area){area=size;best=window;}
   }
  }
  if(best==IntPtr.Zero)return false;
  pointed=best;
  await Task.Delay(1200);
  Focus(best);
  await Task.Delay(300);
  int cx=640,cy=360;
  if(GetWindowRect(best,out var box)){
   cx=(box.Left+box.Right)/2;
   cy=(box.Top+box.Bottom)/2;
  }
  var handle=best;
  PadMouse.Start(()=>IsWindow(handle),240,cx,cy);
  return true;
 }
 public static async Task<bool> ConfirmDialog(){
  using var away=Away();
  await Watch(()=>false,60);
  return true;
 }
 public static async Task<bool> ConfirmLaunch(){
  await Watch(()=>RunningApp()!=0,40);
  return true;
 }
 public static async Task<bool> Uninstall(string id){
  Func<bool> done=()=>!SteamUninstall.ManifestExists(id);
  if(done())return true;
  var seen=new HashSet<IntPtr>(SteamWindows());
  Open("steam://uninstall/"+id);
  var window=await NewWindow(seen,done,8);
  if(window==IntPtr.Zero)return done();
  await Task.Delay(700);
  if(done())return true;
  Focus(window);
  await Task.Delay(300);
  int tx=640,ty=360;
  if(GetWindowRect(window,out var rect)){
   tx=rect.Left+(int)((rect.Right-rect.Left)*0.26);
   ty=rect.Top+(int)((rect.Bottom-rect.Top)*0.81);
  }
  var handle=window;
  PadMouse.Start(()=>IsWindow(handle)&&!done(),150,tx,ty);
  await Task.Delay(600);
  Enter();
  for(int i=0;i<6;i++){
   await Task.Delay(500);
   if(done()||!IsWindow(window))break;
  }
  if(!done()&&IsWindow(window)&&GetCursorPos(out var at)&&Math.Abs(at.X-tx)<50&&Math.Abs(at.Y-ty)<30){
   mouse_event(0x0002,0,0,0,UIntPtr.Zero);
   mouse_event(0x0004,0,0,0,UIntPtr.Zero);
  }
  for(int i=0;i<240;i++){
   await Task.Delay(500);
   if(done())return true;
   if(!IsWindow(window)){
    for(int j=0;j<30;j++){
     await Task.Delay(500);
     if(done())return true;
    }
    return true;
   }
  }
  return true;
 }
 static async Task<bool> WaitBusy(string id,int halfSeconds){
  DateTime? busyAt=null;
  for(int i=0;i<halfSeconds;i++){
   await Task.Delay(500);
   MinimizeSteam();
   long flags=Flags(id);
   if((flags&BusyFlags)!=0||DownloadStarted(id)!=null){
    busyAt??=DateTime.Now;
    if((DateTime.Now-busyAt.Value).TotalSeconds>=1.5){
     Log("обновление "+id+": загрузка началась, статус "+flags);
     return true;
    }
   }
  }
  return false;
 }
 static async Task<bool> ConfirmUpdate(string id){
  Log("обновление "+id+": игра уже установлена, статус "+Flags(id)+", нажимаю «Обновить» в Steam");
  Open("steam://run/"+id);
  bool started=await WaitBusy(id,24);
  if(!started){
   Log("обновление "+id+": загрузка не началась, пробую проверку файлов");
   Open("steam://validate/"+id);
   started=await WaitBusy(id,24);
  }
  if(!started)Log("обновление "+id+": Steam не начал загрузку (возможно, обновлений нет)");
  MinimizeSteam();
  try{Release?.Invoke();}catch{}
  return true;
 }
 public static async Task<bool> ConfirmInstall(string id){
  Log("установка "+id+": старт");
  if((Flags(id)&4)!=0)return await ConfirmUpdate(id);
  using var away=Away();
  pointed=IntPtr.Zero;
  if(SteamUninstall.ManifestExists(id)){
   if(SteamUninstall.CleanStale(id))return true;
   if(SteamUninstall.ManifestExists(id))return true;
   await Task.Delay(700);
   Open("steam://install/"+id);
  }
  var baseline=new HashSet<IntPtr>(SteamWindows());
  DateTime? manifestAt=null;
  DateTime? idleSince=null;
  DateTime? startedAt=null;
  DateTime checkedAt=DateTime.MinValue;
  bool dialogs=false;
  string shown="";
  Func<bool> done=()=>{
   if(!SteamUninstall.ManifestExists(id)){manifestAt=null;return false;}
   manifestAt??=DateTime.Now;
   if((DateTime.Now-manifestAt.Value).TotalSeconds<8)return false;
   if((DateTime.Now-checkedAt).TotalMilliseconds>600){
    checkedAt=DateTime.Now;
    if(startedAt==null){
     var reason=DownloadStarted(id);
     if(reason!=null){startedAt=DateTime.Now;Log("загрузка началась: "+reason);}
    }
    var open=Dialogs(baseline);
    var names=string.Join(" | ",open.Select(Describe));
    if(names!=shown){shown=names;Log("окна установщика: "+(names.Length>0?names:"нет"));}
    dialogs=open.Count>0;
    if(dialogs)idleSince=null;
    else idleSince??=DateTime.Now;
   }
   if(startedAt!=null&&(DateTime.Now-startedAt.Value).TotalSeconds>=3)return true;
   return !dialogs&&idleSince!=null&&(DateTime.Now-idleSince.Value).TotalSeconds>=6;
  };
  var seen=new HashSet<IntPtr>(SteamWindows());
  var window=await NewWindow(seen,done,7);
  if(window==IntPtr.Zero&&!done()){
   Open("steam://rungameid/"+id);
   window=await NewWindow(seen,done,7);
  }
  if(window==IntPtr.Zero&&!done()){
   Open("steam://nav/games/details/"+id);
   await PointAtSteam();
   await Watch(done,180,true);
   PadMouse.Stop();
   HideDialogs(baseline);
   return SteamUninstall.ManifestExists(id);
  }
  if(window!=IntPtr.Zero){
   Log("первое окно: "+Describe(window));
   await Handle(window,done,true);
  }
  await Watch(done,300,true);
  PadMouse.Stop();
  HideDialogs(baseline);
  Log("установка "+id+": конец");
  return SteamUninstall.ManifestExists(id);
 }
 public static async Task<bool> Force(string id){
  try{Clipboard.SetText("cloud_sync_up "+id);}catch{return false;}
  try{Process.Start(new ProcessStartInfo("steam://open/console"){UseShellExecute=true});}catch{return false;}
  var window=IntPtr.Zero;
  for(int i=0;i<16&&window==IntPtr.Zero;i++){
   await Task.Delay(500);
   window=SteamWindow();
  }
  if(window==IntPtr.Zero)return false;
  await Task.Delay(1000);
  if(SteamWindow()==IntPtr.Zero)return false;
  Key(0x11,false);
  Key(0x56,false);
  Key(0x56,true);
  Key(0x11,true);
  await Task.Delay(250);
  Enter();
  await Task.Delay(1500);
  ShowWindow(window,6);
  return true;
 }
}
