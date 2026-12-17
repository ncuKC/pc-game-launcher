using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;
namespace ConsoleLauncher;
public static class StorePlay{
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr process,int flags,StringBuilder text,ref int size);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 static readonly string DataFile=Path.Combine(Library.Root,"store_playtime.json");
 static readonly Dictionary<string,double> Seconds_=Load();
 static string tracking="",root="";
 static DateTime startedAt,lastSeen,lastTick,savedAt;
 static bool seen;
 static DispatcherTimer? timer;
 static Dictionary<string,double> Load(){
  try{if(File.Exists(DataFile))return JsonSerializer.Deserialize<Dictionary<string,double>>(File.ReadAllText(DataFile))??new Dictionary<string,double>();}catch{}
  return new Dictionary<string,double>();
 }
 static void Save(){
  try{
   Directory.CreateDirectory(Library.Root);
   File.WriteAllText(DataFile,JsonSerializer.Serialize(Seconds_));
   savedAt=DateTime.Now;
  }catch{}
 }
 public static double Seconds(string id)=>Seconds_.TryGetValue(id,out var value)?value:0;
 public static void Init(){
  if(timer!=null)return;
  Library.Launching+=OnLaunch;
  timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
  timer.Tick+=(_,_)=>{try{Tick();}catch{}};
  timer.Start();
 }
 static void OnLaunch(string id){
  try{
   if(id.Length==0||id.All(char.IsDigit))return;
   var game=Stores.Known.FirstOrDefault(item=>item.Id==id);
   if(game==null)return;
   var dir=game.Watch.Length>0?game.Watch:(game.Store=="Epic Games"||game.Store=="GOG"?game.Dir:"");
   if(dir.Length==0||!Directory.Exists(dir))return;
   tracking=id;
   root=dir.TrimEnd('\\')+"\\";
   startedAt=lastSeen=lastTick=DateTime.Now;
   seen=false;
  }catch{}
 }
 static string? ImagePath(int pid){
  var handle=OpenProcess(0x1000,false,pid);
  if(handle==IntPtr.Zero)return null;
  try{
   var text=new StringBuilder(1024);
   int size=text.Capacity;
   return QueryFullProcessImageNameW(handle,0,text,ref size)?text.ToString():null;
  }finally{CloseHandle(handle);}
 }
 static bool Running(string folder){
  foreach(var process in System.Diagnostics.Process.GetProcesses()){
   try{
    var path=ImagePath(process.Id);
    if(path!=null&&path.StartsWith(folder,StringComparison.OrdinalIgnoreCase))return true;
   }catch{}
   finally{process.Dispose();}
  }
  return false;
 }
 static void Tick(){
  if(tracking.Length==0)return;
  var now=DateTime.Now;
  double delta=Math.Min(15,(now-lastTick).TotalSeconds);
  lastTick=now;
  if(Running(root)){
   seen=true;
   lastSeen=now;
   Seconds_[tracking]=Seconds(tracking)+delta;
   if((now-savedAt).TotalSeconds>60)Save();
   return;
  }
  if(seen&&(now-lastSeen).TotalSeconds>25||!seen&&(now-startedAt).TotalSeconds>180){
   tracking="";
   Save();
  }
 }
}
