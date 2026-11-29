using System.Net.NetworkInformation;
namespace ConsoleLauncher;
public sealed record DownloadInfo(string Id,string Name,int Percent,double Speed);
public static class Downloads{
 static long lastNet;
 static DateTime lastNetAt=DateTime.MinValue;
 static Dictionary<string,string> Fields(string text){
  var map=new Dictionary<string,string>();
  foreach(var line in text.Split('\n')){
   var parts=line.Split('"');
   if(parts.Length>=4)map.TryAdd(parts[1],parts[3]);
  }
  return map;
 }
 static long Number(Dictionary<string,string> map,string key)=>map.TryGetValue(key,out var value)&&long.TryParse(value,out var number)?number:0;
 static long NetBytes(){
  long total=0;
  try{
   foreach(var item in NetworkInterface.GetAllNetworkInterfaces()){
    if(item.OperationalStatus!=OperationalStatus.Up)continue;
    if(item.NetworkInterfaceType==NetworkInterfaceType.Loopback||item.NetworkInterfaceType==NetworkInterfaceType.Tunnel)continue;
    try{total+=item.GetIPv4Statistics().BytesReceived;}catch{}
   }
  }catch{}
  return total;
 }
 static double NetSpeed(){
  var now=DateTime.Now;
  long bytes=NetBytes();
  double speed=0;
  if(lastNetAt!=DateTime.MinValue){
   var seconds=(now-lastNetAt).TotalSeconds;
   if(seconds>.5)speed=Math.Max(0,(bytes-lastNet)/seconds);
  }
  lastNet=bytes;
  lastNetAt=now;
  return speed;
 }
 public static List<DownloadInfo> Scan(){
  var result=new List<DownloadInfo>();
  double network=NetSpeed();
  try{
   foreach(var folder in SteamUninstall.Folders()){
    var root=Path.Combine(folder,"downloading");
    if(!Directory.Exists(root))continue;
    foreach(var dir in Directory.GetDirectories(root)){
     var id=Path.GetFileName(dir);
     if(id.Length==0||!id.All(char.IsDigit))continue;
     var manifest=Path.Combine(folder,"appmanifest_"+id+".acf");
     if(!File.Exists(manifest))continue;
     string name=id;
     long total=0,done=0,flags=0;
     try{
      string text;
      using(var stream=new FileStream(manifest,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
      using(var reader=new StreamReader(stream))text=reader.ReadToEnd();
      var map=Fields(text);
      if(map.TryGetValue("name",out var title)&&title.Length>0)name=title;
      total=Number(map,"BytesToDownload");
      done=Number(map,"BytesDownloaded");
      flags=Number(map,"StateFlags");
     }catch{continue;}
     if(flags==4)continue;
     if(total>0&&done>=total)continue;
     bool recent=(DateTime.Now-File.GetLastWriteTime(manifest)).TotalMinutes<3;
     if(!recent&&network<524288)continue;
     int percent=total>0?(int)Math.Clamp(done*100/total,0,99):-1;
     result.Add(new DownloadInfo(id,name,percent,network));
    }
   }
  }catch{}
  return result;
 }
}
