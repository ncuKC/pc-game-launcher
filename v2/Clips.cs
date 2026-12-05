using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Microsoft.Win32;
namespace ConsoleLauncher;
public sealed record Recording(string Id,string Game,string Folder,string Mpd,DateTime When,double Seconds);
public static class Clips{
 static readonly Regex NameRx=new(@"^(?:bg|fg)_(\d+)_(\d{8})_(\d{6})$");
 static readonly Regex DurRx=new("mediaPresentationDuration=\"PT(?:(\\d+)H)?(?:(\\d+)M)?(?:([\\d.]+)S)?\"");
 static string SteamPath()=>Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
 public static string Tools=>Path.Combine(Library.Root,"ffmpeg");
 public static string Ffmpeg=>Path.Combine(Tools,"ffmpeg.exe");
 public static string Temp=>Path.Combine(Library.Root,"clips_tmp");
 public static string OutDir=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"Steam Clips");
 static double Duration(string mpd){
  try{
   using var reader=new StreamReader(mpd);
   var buffer=new char[40000];
   int read=reader.Read(buffer,0,buffer.Length);
   var match=DurRx.Match(new string(buffer,0,read));
   if(!match.Success)return 0;
   double hours=match.Groups[1].Success?double.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture):0;
   double minutes=match.Groups[2].Success?double.Parse(match.Groups[2].Value,CultureInfo.InvariantCulture):0;
   double seconds=match.Groups[3].Success?double.Parse(match.Groups[3].Value,CultureInfo.InvariantCulture):0;
   return hours*3600+minutes*60+seconds;
  }catch{return 0;}
 }
 public static List<Recording> Scan(){
  var result=new List<Recording>();
  try{
   var users=Path.Combine(SteamPath(),"userdata");
   if(!Directory.Exists(users))return result;
   foreach(var user in Directory.GetDirectories(users)){
    var video=Path.Combine(user,"gamerecordings","video");
    if(!Directory.Exists(video))continue;
    foreach(var folder in Directory.GetDirectories(video)){
     var mpd=Path.Combine(folder,"session.mpd");
     if(!File.Exists(mpd))continue;
     var match=NameRx.Match(Path.GetFileName(folder));
     if(!match.Success)continue;
     var id=match.Groups[1].Value;
     if(!DateTime.TryParseExact(match.Groups[2].Value+match.Groups[3].Value,"yyyyMMddHHmmss",CultureInfo.InvariantCulture,DateTimeStyles.None,out var when))when=Directory.GetLastWriteTime(folder);
     string game=Art.Names.TryGetValue(id,out var name)?name:"Игра "+id;
     result.Add(new Recording(id,game,folder,mpd,when,Duration(mpd)));
    }
   }
  }catch{}
  return result.OrderByDescending(item=>item.When).ToList();
 }
 public static async Task<bool> EnsureFfmpeg(Action<string> note){
  if(File.Exists(Ffmpeg))return true;
  string[] urls={"https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-lgpl.zip","https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip"};
  Directory.CreateDirectory(Tools);
  var zip=Path.Combine(Tools,"download.zip");
  foreach(var url in urls){
   try{
    note("Загрузка ffmpeg…");
    using var client=new HttpClient{Timeout=TimeSpan.FromMinutes(15)};
    using var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead);
    response.EnsureSuccessStatusCode();
    long total=response.Content.Headers.ContentLength??0;
    using(var input=await response.Content.ReadAsStreamAsync())
    using(var output=File.Create(zip)){
     var buffer=new byte[81920];
     long done=0;
     int read;
     var lastNote=DateTime.MinValue;
     while((read=await input.ReadAsync(buffer,0,buffer.Length))>0){
      await output.WriteAsync(buffer,0,read);
      done+=read;
      if((DateTime.Now-lastNote).TotalMilliseconds>400){
       lastNote=DateTime.Now;
       note(total>0?"Загрузка ffmpeg… "+(done*100/total)+"%":"Загрузка ffmpeg… "+(done/1048576)+" МБ");
      }
     }
    }
    note("Распаковка ffmpeg…");
    using(var archive=ZipFile.OpenRead(zip)){
     var entry=archive.Entries.FirstOrDefault(item=>item.Name.Equals("ffmpeg.exe",StringComparison.OrdinalIgnoreCase));
     if(entry==null)continue;
     entry.ExtractToFile(Ffmpeg,true);
    }
    try{File.Delete(zip);}catch{}
    if(File.Exists(Ffmpeg))return true;
   }catch{}
  }
  try{if(File.Exists(zip))File.Delete(zip);}catch{}
  return false;
 }
 public static async Task<bool> Run(string args,double total,Action<int> progress){
  try{
   var info=new ProcessStartInfo(Ffmpeg,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
   using var process=new Process{StartInfo=info};
   var rx=new Regex(@"time=(\d+):(\d\d):(\d\d(?:\.\d+)?)");
   process.ErrorDataReceived+=(_,e)=>{
    if(e.Data==null)return;
    var match=rx.Match(e.Data);
    if(!match.Success||total<=0)return;
    double seconds=int.Parse(match.Groups[1].Value)*3600+int.Parse(match.Groups[2].Value)*60+double.Parse(match.Groups[3].Value,CultureInfo.InvariantCulture);
    progress((int)Math.Clamp(seconds*100/total,0,100));
   };
   process.OutputDataReceived+=(_,_)=>{};
   process.Start();
   process.BeginErrorReadLine();
   process.BeginOutputReadLine();
   await process.WaitForExitAsync();
   return process.ExitCode==0;
  }catch{return false;}
 }
}
