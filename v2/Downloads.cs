using System.Net.NetworkInformation;
namespace ConsoleLauncher;
public sealed record DownloadInfo(string Id,string Name,int Percent,double Speed);
public static class Downloads{
 const long ActiveFlags=256|512|1024|262144|524288|1048576|2097152|4194304;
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
    string[] files;
    try{files=Directory.GetFiles(folder,"appmanifest_*.acf");}catch{continue;}
    foreach(var manifest in files){
     try{
      string text;
      using(var stream=new FileStream(manifest,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
      using(var reader=new StreamReader(stream))text=reader.ReadToEnd();
      var map=Fields(text);
      long flags=Number(map,"StateFlags");
      if((flags&ActiveFlags)==0)continue;
      if(!map.TryGetValue("appid",out var id)||id.Length==0)continue;
      string name=map.TryGetValue("name",out var title)&&title.Length>0?title:id;
      long total=Number(map,"BytesToDownload"),done=Number(map,"BytesDownloaded");
      int percent=total>0?(int)Math.Clamp(done*100/total,0,99):-1;
      bool paused=(flags&512)!=0;
      result.Add(new DownloadInfo(id,paused?name+" (на паузе)":name,percent,paused?0:network));
     }catch{}
    }
   }
  }catch{}
  return result;
 }
}
