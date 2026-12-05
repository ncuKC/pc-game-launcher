using Microsoft.Win32;
namespace ConsoleLauncher;
public static class Storage{
 static string SteamPath()=>Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
 public static string Launcher=>Path.Combine(Library.Root,"recordings");
 public static string Exported=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"Steam Clips");
 public static List<string> SteamRoots(){
  var roots=new List<string>();
  try{
   var steam=SteamPath();
   var users=Path.Combine(steam,"userdata");
   if(Directory.Exists(users)){
    foreach(var user in Directory.GetDirectories(users)){
     var path=Path.Combine(user,"gamerecordings");
     if(Directory.Exists(path))roots.Add(path);
    }
   }
   var own=Path.Combine(steam,"gamerecordings");
   if(Directory.Exists(own))roots.Add(own);
  }catch{}
  return roots;
 }
 public static List<string> CacheDirs(){
  return new[]{"artwork","walls","info","pad","shots","news3","news2","reviews"}.Select(name=>Path.Combine(Library.Root,name)).Where(Directory.Exists).ToList();
 }
 public static long Size(string path){
  long total=0;
  try{
   if(!Directory.Exists(path))return 0;
   foreach(var file in Directory.EnumerateFiles(path,"*",SearchOption.AllDirectories)){
    try{total+=new FileInfo(file).Length;}catch{}
   }
  }catch{}
  return total;
 }
 public static long SizeAll(IEnumerable<string> paths)=>paths.Sum(Size);
 public static string Format(long bytes){
  double gigabytes=bytes/1073741824.0;
  if(gigabytes>=1)return gigabytes.ToString("0.0")+" ГБ";
  double megabytes=bytes/1048576.0;
  if(megabytes>=1)return megabytes.ToString("0")+" МБ";
  return bytes>0?"<1 МБ":"0";
 }
 public static string Clear(IEnumerable<string> roots){
  long bytes=0;
  int files=0,failed=0;
  foreach(var root in roots){
   if(!Directory.Exists(root))continue;
   try{
    foreach(var file in Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories).ToList()){
     try{
      long length=new FileInfo(file).Length;
      File.Delete(file);
      bytes+=length;
      files++;
     }catch{failed++;}
    }
    foreach(var dir in Directory.EnumerateDirectories(root,"*",SearchOption.AllDirectories).OrderByDescending(item=>item.Length).ToList()){
     try{
      if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
     }catch{}
    }
   }catch{failed++;}
  }
  return "Удалено файлов: "+files+", освобождено "+Format(bytes)+(failed>0?". Не удалось удалить: "+failed+".":".");
 }
}
