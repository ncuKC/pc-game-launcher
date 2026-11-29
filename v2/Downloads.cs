namespace ConsoleLauncher;
public sealed record DownloadInfo(string Id,string Name,int Percent,double Speed);
public static class Downloads{
 static readonly Dictionary<string,(long Size,DateTime At)> last=new();
 static Dictionary<string,string> Fields(string text){
  var map=new Dictionary<string,string>();
  foreach(var line in text.Split('\n')){
   var parts=line.Split('"');
   if(parts.Length>=4)map.TryAdd(parts[1],parts[3]);
  }
  return map;
 }
 static long Number(Dictionary<string,string> map,string key)=>map.TryGetValue(key,out var value)&&long.TryParse(value,out var number)?number:0;
 static long FolderSize(string dir){
  long total=0;
  try{
   foreach(var file in new DirectoryInfo(dir).EnumerateFiles("*",SearchOption.AllDirectories)){
    try{total+=file.Length;}catch{}
   }
  }catch{}
  return total;
 }
 public static List<DownloadInfo> Scan(){
  var result=new List<DownloadInfo>();
  var present=new HashSet<string>();
  try{
   foreach(var folder in SteamUninstall.Folders()){
    var root=Path.Combine(folder,"downloading");
    if(!Directory.Exists(root))continue;
    foreach(var dir in Directory.GetDirectories(root)){
     var id=Path.GetFileName(dir);
     if(id.Length==0||!id.All(char.IsDigit))continue;
     long size=FolderSize(dir);
     string name=id;
     long total=0,done=0;
     var manifest=Path.Combine(folder,"appmanifest_"+id+".acf");
     if(File.Exists(manifest)){
      try{
       string text;
       using(var stream=new FileStream(manifest,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
       using(var reader=new StreamReader(stream))text=reader.ReadToEnd();
       var map=Fields(text);
       if(map.TryGetValue("name",out var title)&&title.Length>0)name=title;
       total=Number(map,"BytesToDownload");
       done=Number(map,"BytesDownloaded");
      }catch{}
     }
     double speed=0;
     var now=DateTime.Now;
     if(last.TryGetValue(id,out var previous)){
      var seconds=(now-previous.At).TotalSeconds;
      if(seconds>.5)speed=Math.Max(0,(size-previous.Size)/seconds);
     }
     last[id]=(size,now);
     present.Add(id);
     if(size==0&&done==0&&speed==0)continue;
     long have=Math.Max(done,size);
     int percent=total>0?(int)Math.Min(99,have*100/total):-1;
     result.Add(new DownloadInfo(id,name,percent,speed));
    }
   }
  }catch{}
  foreach(var key in last.Keys.Where(item=>!present.Contains(item)).ToList())last.Remove(key);
  return result;
 }
}
