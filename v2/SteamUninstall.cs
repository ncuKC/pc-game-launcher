using Microsoft.Win32;
namespace ConsoleLauncher;
public static class SteamUninstall{
 static string SteamPath()=>Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
 static Dictionary<string,string> Fields(string text){
  var map=new Dictionary<string,string>();
  foreach(var line in text.Split('\n')){
   var parts=line.Split('"');
   if(parts.Length>=4)map.TryAdd(parts[1],parts[3]);
  }
  return map;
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
 public static (bool Ok,string Message) Delete(string id){
  try{
   if(id.Length==0||!id.All(char.IsDigit))return (false,"Неверный номер игры.");
   var running=Convert.ToInt64(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0));
   if(running!=0)return (false,"Сначала закройте запущенную игру.");
   foreach(var folder in Folders()){
    var manifest=Path.Combine(folder,"appmanifest_"+id+".acf");
    if(!File.Exists(manifest))continue;
    var fields=Fields(File.ReadAllText(manifest));
    var name=fields.TryGetValue("name",out var title)?title:id;
    if(fields.TryGetValue("installdir",out var installDir)&&installDir.Length>0&&!installDir.Contains("..")&&installDir.IndexOfAny(new[]{'\\','/'})<0){
     var common=Path.GetFullPath(Path.Combine(folder,"common"));
     var dir=Path.GetFullPath(Path.Combine(common,installDir));
     if(dir.StartsWith(common+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&Directory.Exists(dir))Directory.Delete(dir,true);
    }
    var shader=Path.Combine(folder,"shadercache",id);
    if(Directory.Exists(shader)){
     try{Directory.Delete(shader,true);}catch{}
    }
    File.Delete(manifest);
    return (true,"Игра удалена: "+name);
   }
   return (false,"Установленная копия не найдена.");
  }catch(Exception ex){
   return (false,"Не удалось удалить: "+ex.Message);
  }
 }
}
