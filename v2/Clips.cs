using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
namespace ConsoleLauncher;
public sealed record Recording(string Dir,string AppId,string Name,DateTime Start,bool Clip,double Chunk,int Count){
 public double Length=>Chunk*Count;
}
public static class Clips{
 const string FfmpegUrl="https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-lgpl-shared.zip";
 static readonly Regex Folder=new(@"^(?:bg|fg)_(\d+)_(\d{8})_(\d{6})$");
 static readonly Regex AnyFolder=new(@"^(?:bg|fg|clip)_\d+_\d{8}_\d{6}$");
 static readonly Regex Number=new(@"-(\d+)\.m4s$");
 static readonly Regex StreamId=new(@"^chunk-stream(\d+)-\d+\.m4s$");
 static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
 public static string Tools=>Path.Combine(Library.Root,"ffmpeg");
 public static string Ffmpeg=>Path.Combine(Tools,"ffmpeg.exe");
 public static bool HasFfmpeg=>File.Exists(Ffmpeg);
 static string SavedFile=>Path.Combine(Library.Root,"recording_roots.txt");
 static string SteamPath()=>Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
 static string Fmt(double value)=>value.ToString("0.###",Inv);
 static int Num(string file){
  var match=Number.Match(file);
  return match.Success&&int.TryParse(match.Groups[1].Value,out var value)?value:0;
 }
 static double ChunkSeconds(string mpd){
  try{
   var text=File.ReadAllText(mpd);
   var scale=Regex.Match(text,@"\stimescale=""(\d+)""");
   double ticks=scale.Success?double.Parse(scale.Groups[1].Value,Inv):1;
   var duration=Regex.Match(text,@"\sduration=""(\d+)""");
   if(!duration.Success)duration=Regex.Match(text,@"<S\s[^>]*?\sd=""(\d+)""");
   if(duration.Success&&ticks>0){
    double value=double.Parse(duration.Groups[1].Value,Inv)/ticks;
    if(value>0.2&&value<60)return value;
   }
  }catch{}
  return 3;
 }
 static IEnumerable<string> SavedRoots(){
  try{if(File.Exists(SavedFile))return File.ReadAllLines(SavedFile).Where(line=>line.Trim().Length>0).ToList();}catch{}
  return new List<string>();
 }
 static IEnumerable<string> ConfigHints(string steam){
  var found=new List<string>();
  var files=new List<string>{Path.Combine(steam,"config","config.vdf")};
  try{
   var users=Path.Combine(steam,"userdata");
   if(Directory.Exists(users)){
    foreach(var user in Directory.GetDirectories(users))files.Add(Path.Combine(user,"config","localconfig.vdf"));
   }
  }catch{}
  foreach(var file in files){
   try{
    if(!File.Exists(file))continue;
    foreach(var line in File.ReadLines(file)){
     var low=line.ToLowerInvariant();
     if(!low.Contains("record")&&!low.Contains("clip"))continue;
     foreach(Match match in Regex.Matches(line,"\"([A-Za-z]:\\\\[^\"]+)\""))found.Add(match.Groups[1].Value.Replace("\\\\","\\"));
    }
   }catch{}
  }
  return found;
 }
 public static List<string> Roots(){
  var roots=new List<string>();
  void Add(string? path){
   try{
    if(!string.IsNullOrWhiteSpace(path)&&Directory.Exists(path)&&!roots.Contains(path,StringComparer.OrdinalIgnoreCase))roots.Add(path);
   }catch{}
  }
  var steam=SteamPath();
  try{
   var users=Path.Combine(steam,"userdata");
   if(Directory.Exists(users)){
    foreach(var user in Directory.GetDirectories(users))Add(Path.Combine(user,"gamerecordings"));
   }
  }catch{}
  Add(Path.Combine(steam,"gamerecordings"));
  Add(Path.Combine(Library.Root,"recordings"));
  foreach(var path in ConfigHints(steam))Add(path);
  foreach(var path in SavedRoots())Add(path);
  return roots;
 }
 public static List<string> Discover(){
  var found=new List<string>();
  var until=DateTime.Now.AddSeconds(20);
  var skip=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"Windows","$Recycle.Bin","System Volume Information","ProgramData","AppData","Program Files","Program Files (x86)","node_modules",".git"};
  void Walk(string dir,int depth){
   if(DateTime.Now>until||depth>5)return;
   string[] subs;
   try{subs=Directory.GetDirectories(dir);}catch{return;}
   foreach(var sub in subs){
    if(DateTime.Now>until)return;
    var name=Path.GetFileName(sub);
    if(skip.Contains(name))continue;
    if(name.Equals("gamerecordings",StringComparison.OrdinalIgnoreCase)){found.Add(sub);continue;}
    if(AnyFolder.IsMatch(name)){
     var parent=Path.GetDirectoryName(sub);
     if(parent!=null&&!found.Contains(parent,StringComparer.OrdinalIgnoreCase))found.Add(parent);
     continue;
    }
    Walk(sub,depth+1);
   }
  }
  try{
   foreach(var drive in DriveInfo.GetDrives()){
    if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)continue;
    if(!drive.IsReady)continue;
    Walk(drive.RootDirectory.FullName,0);
   }
  }catch{}
  try{
   var merged=SavedRoots().Concat(found).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
   Directory.CreateDirectory(Library.Root);
   File.WriteAllLines(SavedFile,merged);
  }catch{}
  return found;
 }
 public static List<Recording> Scan(){
  var result=new List<Recording>();
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var root in Roots()){
   try{
    foreach(var mpd in Directory.EnumerateFiles(root,"session.mpd",SearchOption.AllDirectories)){
     try{
      var dir=Path.GetDirectoryName(mpd)!;
      if(!seen.Add(dir))continue;
      var match=Folder.Match(Path.GetFileName(dir));
      if(!match.Success)continue;
      int count=Directory.GetFiles(dir,"chunk-stream0-*.m4s").Length;
      if(count<1)continue;
      var appId=match.Groups[1].Value;
      if(!DateTime.TryParseExact(match.Groups[2].Value+match.Groups[3].Value,"yyyyMMddHHmmss",Inv,DateTimeStyles.None,out var start))start=File.GetCreationTime(dir);
      bool clip=dir.Contains(Path.DirectorySeparatorChar+"clips"+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
      var name=Art.Names.TryGetValue(appId,out var known)?known:"Игра "+appId;
      result.Add(new Recording(dir,appId,name,start,clip,ChunkSeconds(mpd),count));
     }catch{}
    }
   }catch{}
  }
  return result.OrderByDescending(item=>item.Start).ToList();
 }
 public static async Task<bool> EnsureFfmpeg(Action<string> report){
  if(HasFfmpeg)return true;
  try{
   Directory.CreateDirectory(Tools);
   var zip=Path.Combine(Tools,"ffmpeg.zip");
   report("Загрузка ffmpeg (один раз, ~80 МБ)…");
   using(var client=new HttpClient{Timeout=TimeSpan.FromMinutes(15)})
   using(var response=await client.GetAsync(FfmpegUrl,HttpCompletionOption.ResponseHeadersRead)){
    response.EnsureSuccessStatusCode();
    long total=response.Content.Headers.ContentLength??0;
    using var input=await response.Content.ReadAsStreamAsync();
    using var output=File.Create(zip);
    var buffer=new byte[81920];
    long done=0;
    var shown=DateTime.MinValue;
    int read;
    while((read=await input.ReadAsync(buffer,0,buffer.Length))>0){
     await output.WriteAsync(buffer,0,read);
     done+=read;
     if(total>0&&(DateTime.Now-shown).TotalMilliseconds>400){
      shown=DateTime.Now;
      report("Загрузка ffmpeg… "+(done*100/total)+"%");
     }
    }
   }
   report("Распаковка ffmpeg…");
   await Task.Run(()=>{
    using var archive=ZipFile.OpenRead(zip);
    foreach(var entry in archive.Entries){
     if(entry.Name.Length==0)continue;
     var full=entry.FullName.Replace('\\','/');
     if(!full.Contains("/bin/"))continue;
     var lower=entry.Name.ToLowerInvariant();
     if(!lower.EndsWith(".exe")&&!lower.EndsWith(".dll"))continue;
     if(lower=="ffplay.exe")continue;
     entry.ExtractToFile(Path.Combine(Tools,entry.Name),true);
    }
   });
   try{File.Delete(zip);}catch{}
   if(!HasFfmpeg){report("В архиве не нашлось ffmpeg.exe");return false;}
   report("");
   return true;
  }catch(Exception ex){
   report("Не удалось получить ffmpeg: "+ex.Message);
   return false;
  }
 }
 static async Task<bool> Run(string args){
  try{
   var info=new ProcessStartInfo(Ffmpeg,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
   using var process=Process.Start(info);
   if(process==null)return false;
   _=process.StandardOutput.ReadToEndAsync();
   _=process.StandardError.ReadToEndAsync();
   await process.WaitForExitAsync();
   return process.ExitCode==0;
  }catch{return false;}
 }
 static List<int> Streams(string dir){
  var list=new HashSet<int>();
  foreach(var file in Directory.GetFiles(dir,"chunk-stream*.m4s")){
   var match=StreamId.Match(Path.GetFileName(file));
   if(match.Success&&int.TryParse(match.Groups[1].Value,out var value))list.Add(value);
  }
  return list.OrderBy(item=>item).ToList();
 }
 static async Task Join(string dir,int stream,int from,int to,string output){
  var files=Directory.GetFiles(dir,"chunk-stream"+stream+"-*.m4s").OrderBy(Num).ToList();
  using var target=File.Create(output);
  var init=Path.Combine(dir,"init-stream"+stream+".m4s");
  if(File.Exists(init)){
   using var source=File.OpenRead(init);
   await source.CopyToAsync(target);
  }
  for(int index=from;index<=to&&index<files.Count;index++){
   using var source=File.OpenRead(files[index]);
   await source.CopyToAsync(target);
  }
 }
 public static async Task<string?> Frame(Recording recording,double time,string output){
  int index=Math.Clamp((int)(time/recording.Chunk),0,recording.Count-1);
  var temp=Path.Combine(Path.GetTempPath(),"sc_frame_"+Guid.NewGuid().ToString("N")+".mp4");
  try{
   await Join(recording.Dir,0,index,Math.Min(index+1,recording.Count-1),temp);
   double offset=Math.Max(0,time-index*recording.Chunk);
   bool ok=await Run("-y -v error -ss "+Fmt(offset)+" -i \""+temp+"\" -frames:v 1 -vf scale=1280:-2 -q:v 4 \""+output+"\"");
   return ok&&File.Exists(output)?output:null;
  }catch{return null;}
  finally{try{File.Delete(temp);}catch{}}
 }
 static async Task<bool> Cut(Recording recording,double start,double end,string output){
  int from=Math.Clamp((int)(start/recording.Chunk),0,recording.Count-1);
  int to=Math.Clamp((int)(end/recording.Chunk),from,recording.Count-1);
  var temp=Path.Combine(Path.GetTempPath(),"sc_clip_"+Guid.NewGuid().ToString("N"));
  try{
   Directory.CreateDirectory(temp);
   var inputs=new List<string>();
   foreach(var stream in Streams(recording.Dir).Take(3)){
    var file=Path.Combine(temp,"s"+stream+".mp4");
    await Join(recording.Dir,stream,from,to,file);
    inputs.Add(file);
   }
   if(inputs.Count==0)return false;
   double offset=Math.Max(0,start-from*recording.Chunk);
   var args=new StringBuilder("-y -v error");
   foreach(var file in inputs)args.Append(" -ss ").Append(Fmt(offset)).Append(" -i \"").Append(file).Append('"');
   args.Append(" -t ").Append(Fmt(end-start));
   for(int index=0;index<inputs.Count;index++)args.Append(" -map ").Append(index);
   args.Append(" -c copy -movflags +faststart \"").Append(output).Append('"');
   return await Run(args.ToString())&&File.Exists(output);
  }catch{return false;}
  finally{try{Directory.Delete(temp,true);}catch{}}
 }
 public static async Task<(string Path,double Start)?> Preview(Recording recording,double position,double seconds){
  if(!HasFfmpeg)return null;
  int index=Math.Clamp((int)(position/recording.Chunk),0,recording.Count-1);
  double start=index*recording.Chunk;
  double end=Math.Min(recording.Length,start+seconds+recording.Chunk);
  if(end-start<0.5)return null;
  var output=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"sc_preview_"+Guid.NewGuid().ToString("N")+".mp4");
  if(!await Cut(recording,start,end,output))return null;
  return (output,start);
 }
 public static async Task<(bool Ok,string Message,string? File)> Export(Recording recording,double start,double end){
  if(!HasFfmpeg)return (false,"ffmpeg не установлен",null);
  if(end-start<0.5)return (false,"Клип слишком короткий",null);
  try{
   var folder=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"Steam Clips");
   Directory.CreateDirectory(folder);
   var safe=new string(recording.Name.Select(ch=>System.IO.Path.GetInvalidFileNameChars().Contains(ch)?'_':ch).ToArray());
   var output=System.IO.Path.Combine(folder,safe+"_"+recording.Start.AddSeconds(start).ToString("yyyy-MM-dd_HH-mm-ss")+".mp4");
   if(!await Cut(recording,start,end,output))return (false,"Не удалось собрать видео (ffmpeg вернул ошибку)",null);
   return (true,"Сохранено: "+output,output);
  }catch(Exception ex){return (false,"Ошибка: "+ex.Message,null);}
 }
}
