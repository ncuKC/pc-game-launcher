using System.Net.NetworkInformation;
namespace ConsoleLauncher;
public sealed record DownloadInfo(string Id,string Name,int Percent,double Speed,long Done=0,long Total=0);
public static class Downloads{
 const long ActiveFlags=256|512|1024|262144|524288|1048576|2097152|4194304;
 static long lastNet;
 static DateTime lastNetAt=DateTime.MinValue;
 static readonly Dictionary<string,double> Accrued=new();
 public static List<DownloadInfo> Latest=new();
 public static DateTime LatestAt=DateTime.MinValue;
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
 static (double Speed,double Delta) Net(){
  var now=DateTime.Now;
  long bytes=NetBytes();
  double speed=0,delta=0;
  if(lastNetAt!=DateTime.MinValue){
   var seconds=(now-lastNetAt).TotalSeconds;
   if(seconds>.5){
    delta=Math.Max(0,bytes-lastNet);
    speed=delta/seconds;
   }else return (0,0);
  }
  lastNet=bytes;
  lastNetAt=now;
  return (speed,delta);
 }
 sealed record Raw(string Id,string Name,long Total,long Done,bool Paused);
 public static List<DownloadInfo> Scan(){
  var raws=new List<Raw>();
  var (speed,delta)=Net();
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
      raws.Add(new Raw(id,name,Number(map,"BytesToDownload"),Number(map,"BytesDownloaded"),(flags&512)!=0));
     }catch{}
    }
   }
  }catch{}
  var ids=raws.Select(item=>item.Id).ToHashSet();
  foreach(var key in Accrued.Keys.ToList())if(!ids.Contains(key))Accrued.Remove(key);
  int running=raws.Count(item=>!item.Paused);
  var result=new List<DownloadInfo>();
  foreach(var item in raws){
   Accrued.TryAdd(item.Id,0);
   if(!item.Paused&&running>0)Accrued[item.Id]+=delta/running;
   double estimate=Math.Max(item.Done,Accrued[item.Id]);
   if(item.Total>0)estimate=Math.Min(estimate,item.Total*0.99);
   int percent=item.Total>0?(int)Math.Clamp(estimate*100/item.Total,0,99):-1;
   result.Add(new DownloadInfo(item.Id,item.Paused?item.Name+" (на паузе)":item.Name,percent,item.Paused?0:speed,(long)estimate,item.Total));
  }
  Latest=result;
  LatestAt=DateTime.Now;
  return result;
 }
}
