using Microsoft.Win32;
namespace ConsoleLauncher;
public static class SteamUninstall{
 const long BusyFlags=256|512|1024|262144|524288|1048576|2097152|4194304;
 static string SteamPath()=>Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
 static Dictionary<string,string> Fields(string text){
  var map=new Dictionary<string,string>();
  foreach(var line in text.Split('\n')){
   var parts=line.Split('"');
   if(parts.Length>=4)map.TryAdd(parts[1],parts[3]);
  }
  return map;
 }
 static long Number(Dictionary<string,string> map,string key)=>map.TryGetValue(key,out var value)&&long.TryParse(value,out var number)?number:0;
 static void Log(string text){
  try{
   var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ConsoleLauncher");
   Directory.CreateDirectory(dir);
   File.AppendAllText(Path.Combine(dir,"uninstall.log"),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+text+Environment.NewLine);
  }catch{}
 }
 public static List<string> Folders(){
  var steam=SteamPath();
  var folders=new List<string>{Path.Combine(steam,"steamapps")};
  var vdf=Path.Combine(steam,"steamapps","libraryfolders.vdf");
  if(File.Exists(vdf)){
   foreach(var line in File.ReadAllText(vdf).Split('\n')){
    var parts=line.Split('"');
    if(parts.Length>=4&&parts[1]=="path"){
     var folder=Path.Combine(parts[3].Replace("\\\\","\\"),"steamapps");
     if(!folders.Contains(folder,StringComparer.OrdinalIgnoreCase))folders.Add(folder);
    }
   }
  }
  return folders;
 }
 public static bool ManifestExists(string id){
  try{
   foreach(var folder in Folders()){
    if(File.Exists(Path.Combine(folder,"appmanifest_"+id+".acf")))return true;
   }
  }catch{}
  return false;
 }
 public static bool CleanStale(string id){
  bool active=false;
  try{
   foreach(var folder in Folders()){
    var manifest=Path.Combine(folder,"appmanifest_"+id+".acf");
    if(!File.Exists(manifest))continue;
    var fields=Fields(File.ReadAllText(manifest));
    long flags=Number(fields,"StateFlags"),total=Number(fields,"BytesToDownload"),done=Number(fields,"BytesDownloaded");
    bool recent=(DateTime.Now-File.GetLastWriteTime(manifest)).TotalMinutes<3;
    Log("install check "+id+" flags="+flags+" done="+done+"/"+total+" recent="+recent);
    if((flags&BusyFlags)!=0){active=true;continue;}
    if((flags&4)!=0)continue;
    if(recent&&(total==0||done<total)){active=true;continue;}
    try{File.Delete(manifest);Log("stale manifest removed");}catch(Exception ex){Log("stale manifest: "+ex.Message);}
   }
  }catch(Exception ex){Log("clean error: "+ex.Message);}
  return active;
 }
 static void StripReadOnly(string dir){
  try{
   foreach(var file in Directory.EnumerateFiles(dir,"*",SearchOption.AllDirectories)){
    try{
     var attributes=File.GetAttributes(file);
     if((attributes&FileAttributes.ReadOnly)!=0)File.SetAttributes(file,attributes&~FileAttributes.ReadOnly);
    }catch{}
   }
  }catch{}
 }
 static string? RemoveDir(string dir){
  string? last=null;
  for(int attempt=0;attempt<6;attempt++){
   try{
    if(!Directory.Exists(dir))return null;
    if(attempt>0)StripReadOnly(dir);
    Directory.Delete(dir,true);
    return null;
   }catch(Exception ex){
    last=ex.Message;
    Thread.Sleep(700);
   }
  }
  return Directory.Exists(dir)?last:null;
 }
 public static (bool Ok,string Message) Delete(string id){
  try{
   Log("delete "+id);
   if(id.Length==0||!id.All(char.IsDigit))return (false,"Неверный номер игры.");
   var running=Convert.ToInt64(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0));
   Log("RunningAppID="+running);
   if(running!=0)return (false,"Сначала закройте запущенную игру (Steam считает запущенной игру "+running+").");
   foreach(var folder in Folders()){
    var manifest=Path.Combine(folder,"appmanifest_"+id+".acf");
    if(!File.Exists(manifest))continue;
    var fields=Fields(File.ReadAllText(manifest));
    var name=fields.TryGetValue("name",out var title)?title:id;
    string? problem=null;
    if(fields.TryGetValue("installdir",out var installDir)&&installDir.Length>0&&!installDir.Contains("..")&&installDir.IndexOfAny(new[]{'\\','/'})<0){
     var common=Path.GetFullPath(Path.Combine(folder,"common"));
     var dir=Path.GetFullPath(Path.Combine(common,installDir));
     Log("dir "+dir);
     if(dir.StartsWith(common+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))problem=RemoveDir(dir);
    }
    if(problem!=null){
     Log("failed: "+problem);
     return (false,"Не удалось удалить файлы «"+name+"»: "+problem+". Вероятно, их держит Steam или антивирус.");
    }
    RemoveDir(Path.Combine(folder,"shadercache",id));
    try{File.Delete(manifest);}catch(Exception ex){Log("manifest: "+ex.Message);return (false,"Не удалось удалить манифест: "+ex.Message);}
    Log("ok "+name);
    return (true,"Игра удалена: "+name);
   }
   Log("manifest not found");
   return (false,"Установленная копия не найдена.");
  }catch(Exception ex){
   Log("error: "+ex);
   return (false,"Не удалось удалить: "+ex.Message);
  }
 }
}
