using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
namespace ConsoleLauncher;
public static class Recorder{
 sealed class Settings{public int Minutes{get;set;}public string Pipeline{get;set;}="";public int Fps{get;set;}=30;public bool Audio{get;set;}=true;}
 sealed record Pipe(string Name,string Pre,string Filter,string Encoder,bool Complex=true);
 const int Segment=4;
 static readonly string SettingsFile=Path.Combine(Library.Root,"recorder.json");
 static readonly string Sessions=Path.Combine(Library.Root,"recordings");
 static readonly StringBuilder errors=new();
 static Settings settings=Load();
 static Process? process;
 static AudioFeed? feed;
 static string app="",sessionDir="",seenApp="";
 static DispatcherTimer? timer;
 static DateTime failedAt=DateTime.MinValue,startedAt=DateTime.MinValue,statsAt=DateTime.MaxValue,seenAt=DateTime.MinValue;
 static int restarts;
 static bool usedAudio,audioBroken;
 public static string Problem="";
 public static int Minutes{get=>settings.Minutes;set{settings.Minutes=value;Save();}}
 public static int Fps=>settings.Fps==60?60:30;
 public static void ToggleFps(){settings.Fps=Fps==60?30:60;Save();}
 public static bool Audio{get=>settings.Audio;set{settings.Audio=value;Save();}}
 public static string PipelineName=>settings.Pipeline;
 public static bool Recording{get{try{return process!=null&&!process.HasExited;}catch{return false;}}}
 public static bool Ready=>Clips.HasFfmpeg&&settings.Pipeline.Length>0;
 public static int NextMinutes()=>Minutes switch{0=>10,10=>20,20=>30,30=>60,_=>0};
 public static string Status{
  get{
   if(Minutes==0)return "Фоновая запись лаунчера выключена (Меню → Запись и клипы).";
   if(!Ready)return "Фоновая запись включена, но кодек ещё не подобран: выключите и включите её заново.";
   if(Recording)return "Фоновая запись идёт прямо сейчас: первые кусочки появятся через несколько секунд.";
   return "Фоновая запись лаунчера включена, но сейчас не идёт: она начинается вместе с игрой из Steam."+(audioBroken?" Звук отключён из-за ошибки (см. recorder.log).":"")+" Если игра запущена, а записи нет, см. файл recorder.log в папке данных лаунчера.";
  }
 }
 static void Log(string text){
  try{
   Directory.CreateDirectory(Library.Root);
   var file=Path.Combine(Library.Root,"recorder.log");
   if(File.Exists(file)&&new FileInfo(file).Length>120000)File.Delete(file);
   File.AppendAllText(file,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+text+"\n");
  }catch{}
 }
 static Settings Load(){
  try{if(File.Exists(SettingsFile))return JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsFile))??new Settings();}catch{}
  return new Settings();
 }
 static void Save(){
  try{
   Directory.CreateDirectory(Library.Root);
   File.WriteAllText(SettingsFile,JsonSerializer.Serialize(settings));
  }catch{}
 }
 static List<Pipe> All(){
  int fps=Fps;
  string rate=fps==60?"18M":"12M";
  string dda="ddagrab=0:framerate="+fps+":draw_mouse=0";
  string hw="-filter_complex \""+dda+"[v]\"";
  string sw="-filter_complex \""+dda+",hwdownload,format=bgra,scale=-2:'min(1080,ih)',format=nv12[v]\"";
  string gdi="-f gdigrab -framerate "+fps+" -draw_mouse 0 -i desktop -vf \"scale=-2:'min(1080,ih)',format=nv12\"";
  string nv="-c:v h264_nvenc -preset p4 -rc cbr -b:v "+rate;
  string amf="-c:v h264_amf -quality speed -rc cbr -b:v "+rate;
  string qsv="-c:v h264_qsv -preset veryfast -b:v "+rate;
  string mf="-c:v h264_mf -rate_control cbr -b:v "+rate+" -hw_encoding 1";
  const string dx="-init_hw_device d3d11va";
  return new List<Pipe>{
   new("nvenc-gpu",dx,hw,nv),
   new("amf-gpu",dx,hw,amf),
   new("nvenc",dx,sw,nv),
   new("amf",dx,sw,amf),
   new("qsv",dx,sw,qsv),
   new("mf",dx,sw,mf),
   new("gdi-nvenc","",gdi,nv,false),
   new("gdi-amf","",gdi,amf,false),
   new("gdi-qsv","",gdi,qsv,false),
   new("gdi-mf","",gdi,mf,false)
  };
 }
 static string Maps(Pipe pipe,bool audio){
  string video=pipe.Complex?"-map \"[v]\"":(audio?"-map 1:v:0":"-map 0:v:0");
  return audio?video+" -map 0:a:0":video;
 }
 static string Args(Pipe pipe,AudioFeed? audio=null){
  int gop=Fps*Segment;
  string input=audio!=null?audio.Input:"";
  string sound=audio!=null?"-c:a aac -b:a 160k":"-an";
  return "-hide_banner -loglevel warning -y "+pipe.Pre+" "+input+" "+pipe.Filter+" "+Maps(pipe,audio!=null)+" "+pipe.Encoder+" -g "+gop+" -keyint_min "+gop+" "+sound;
 }
 static async Task<bool> Test(Pipe pipe){
  var file=Path.Combine(Path.GetTempPath(),"sc_rec_test.mp4");
  try{File.Delete(file);}catch{}
  try{
   var info=new ProcessStartInfo(Clips.Ffmpeg,Args(pipe)+" -t 2 \""+file+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
   using var test=Process.Start(info);
   if(test==null)return false;
   _=test.StandardOutput.ReadToEndAsync();
   _=test.StandardError.ReadToEndAsync();
   var finished=await Task.Run(()=>test.WaitForExit(20000));
   if(!finished){try{test.Kill(true);}catch{}return false;}
   return test.ExitCode==0&&File.Exists(file)&&new FileInfo(file).Length>2000;
  }catch{return false;}
  finally{try{File.Delete(file);}catch{}}
 }
 public static async Task<bool> Prepare(Action<string> report){
  if(!await Clips.EnsureFfmpeg(report)){Problem="Не удалось получить ffmpeg.";return false;}
  if(settings.Pipeline.Length>0){
   var current=All().FirstOrDefault(item=>item.Name==settings.Pipeline);
   if(current!=null&&await Test(current))return true;
  }
  foreach(var pipe in All()){
   report("Подбираю видеокодек: "+pipe.Name+"…");
   if(await Test(pipe)){
    settings.Pipeline=pipe.Name;
    Save();
    report("");
    return true;
   }
  }
  Problem="Не нашлось рабочего видеокодека (NVENC, AMF, QSV, Media Foundation). Запись на этом ПК недоступна.";
  return false;
 }
 public static void Init(){
  KillStale();
  timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
  timer.Tick+=(_,_)=>Tick();
  timer.Start();
 }
 static void KillStale(){
  try{
   foreach(var item in Process.GetProcessesByName("ffmpeg")){
    try{
     var path=item.MainModule?.FileName;
     if(path!=null&&string.Equals(path,Clips.Ffmpeg,StringComparison.OrdinalIgnoreCase)&&item.Id!=process?.Id)item.Kill(true);
    }catch{}
   }
  }catch{}
 }
 static void DropFeed(){
  var audio=feed;
  feed=null;
  try{audio?.Dispose();}catch{}
 }
 static bool HasChunks(){
  try{return sessionDir.Length>0&&Directory.Exists(sessionDir)&&Directory.GetFiles(sessionDir,"chunk-*.m4s").Length>0;}catch{return true;}
 }
 static AudioFeed? MakeAudio(string appId,bool late){
  if(!settings.Audio||audioBroken)return null;
  try{
   int pid=AudioFeed.FindGame(appId,late);
   var audio=AudioFeed.TryCreate(pid,out var note);
   if(note.Length>0)Log("звук: "+note);
   if(audio==null){Log("звук: не удалось открыть ни процесс, ни устройство вывода");return null;}
   Log("звук: источник — "+audio.Device+", "+audio.Description);
   return audio;
  }catch(Exception ex){
   audioBroken=true;
   Log("модуль звука недоступен, запись будет без звука: "+ex.GetType().Name+": "+ex.Message);
   return null;
  }
 }
 static void LogStats(){
  try{
   var audio=feed;
   if(audio!=null){
    string verdict=audio.Peak<0.001?" — тишина: игра молчит или звук идёт не через выбранный источник":"";
    Log("звук через "+(int)(DateTime.Now-startedAt).TotalSeconds+" с: "+audio.Device+", канал "+(audio.Connected?"подключён":"НЕ подключён")+", пришло "+(audio.Real/1048576.0).ToString("0.0")+" МБ, пик "+audio.Peak.ToString("0.000")+verdict);
   }
   if(Directory.Exists(sessionDir)){
    int video=Directory.GetFiles(sessionDir,"chunk-stream0-*.m4s").Length;
    int sound=Directory.GetFiles(sessionDir,"chunk-stream1-*.m4s").Length;
    Log("кусочков видео: "+video+", кусочков звука: "+sound+(usedAudio&&sound==0?" — звуковой дорожки в записи нет":""));
    var names=Directory.GetFiles(sessionDir).Select(path=>Path.GetFileName(path)+" ("+new FileInfo(path).Length/1024+" КБ)").Take(14);
    Log("файлы сессии: "+string.Join("; ",names));
   }
  }catch{}
 }
 static void Tick(){
  try{
   var raw=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0);
   string running=raw is int value&&value!=0?value.ToString():"";
   if(process!=null&&process.HasExited){
    int code=0;
    try{code=process.ExitCode;}catch{}
    double lived=(DateTime.Now-startedAt).TotalSeconds;
    string tail;
    lock(errors)tail=errors.ToString().Trim();
    Log("ffmpeg завершился через "+(int)lived+" с, код "+code+(tail.Length>0?"\n"+tail:""));
    process=null;
    DropFeed();
    failedAt=DateTime.Now;
    if(usedAudio&&lived<30&&running.Length>0){
     audioBroken=true;
     failedAt=DateTime.Now.AddSeconds(-15);
     Log("звук отключён до перезапуска лаунчера, пробую без звука");
    }else if(running.Length>0)restarts++;
    usedAudio=false;
   }else if(process!=null&&usedAudio&&(DateTime.Now-startedAt).TotalSeconds>30&&!HasChunks()){
    Log("ffmpeg работает больше 30 с, но запись не появилась; отключаю звук");
    LogStats();
    audioBroken=true;
    usedAudio=false;
    try{process.Kill(true);}catch{}
    StopNow();
    failedAt=DateTime.Now.AddSeconds(-15);
   }else if(process!=null&&DateTime.Now>=statsAt){
    statsAt=DateTime.MaxValue;
    LogStats();
    string tail;
    lock(errors)tail=errors.ToString().Trim();
    if(tail.Length>0)Log("ffmpeg сообщает:\n"+tail);
   }
   if(Minutes==0||running.Length==0||running!=app){
    if(process!=null)StopNow();
   }
   if(running.Length==0){restarts=0;seenApp="";}
   if(Minutes>0&&running.Length>0&&process==null&&Ready&&restarts<=3&&(DateTime.Now-failedAt).TotalSeconds>20){
    if(seenApp!=running){seenApp=running;seenAt=DateTime.Now;}
    bool waiting=settings.Audio&&!audioBroken&&(DateTime.Now-seenAt).TotalSeconds<25&&AudioFeed.FindGame(running,false)==0;
    if(!waiting)StartRecording(running);
   }
  }catch(Exception ex){Log("ошибка Tick: "+ex.Message);}
 }
 static void StartRecording(string appId){
  var pipe=All().FirstOrDefault(item=>item.Name==settings.Pipeline);
  if(pipe==null)return;
  AudioFeed? audio=null;
  try{
   Directory.CreateDirectory(Sessions);
   foreach(var old in Directory.GetDirectories(Sessions).OrderByDescending(Directory.GetCreationTime).Skip(2)){
    try{Directory.Delete(old,true);}catch{}
   }
   var dir=Path.Combine(Sessions,"bg_"+appId+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss"));
   Directory.CreateDirectory(dir);
   int window=Math.Max(10,Minutes*60/Segment);
   audio=MakeAudio(appId,(DateTime.Now-seenAt).TotalSeconds>=25);
   var args=Args(pipe,audio)+" -f dash -seg_duration "+Segment+" -use_template 1 -use_timeline 0 -window_size "+window+" -extra_window_size 3 session.mpd";
   var info=new ProcessStartInfo(Clips.Ffmpeg,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true,RedirectStandardOutput=true,WorkingDirectory=dir};
   lock(errors)errors.Clear();
   var started=Process.Start(info);
   if(started==null){try{audio?.Dispose();}catch{}Log("не удалось запустить ffmpeg");return;}
   try{started.PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}
   _=started.StandardOutput.ReadToEndAsync();
   started.ErrorDataReceived+=(_,e)=>{
    if(e.Data==null)return;
    lock(errors){if(errors.Length<4000)errors.AppendLine(e.Data);}
   };
   started.BeginErrorReadLine();
   process=started;
   feed=audio;
   usedAudio=audio!=null;
   startedAt=DateTime.Now;
   statsAt=DateTime.Now.AddSeconds(25);
   sessionDir=dir;
   app=appId;
   Log("старт записи: игра "+appId+", кодек "+pipe.Name+", звук "+(audio!=null?"да":"нет")+"\n"+args);
  }catch(Exception ex){
   try{audio?.Dispose();}catch{}
   failedAt=DateTime.Now;
   Log("ошибка запуска записи: "+ex.GetType().Name+": "+ex.Message);
  }
 }
 static void StopNow(){
  var target=process;
  var audio=feed;
  process=null;
  feed=null;
  app="";
  statsAt=DateTime.MaxValue;
  if(target==null){try{audio?.Dispose();}catch{}return;}
  Task.Run(()=>{
   try{
    if(!target.HasExited){
     try{target.StandardInput.WriteLine("q");target.StandardInput.Flush();}catch{}
     if(!target.WaitForExit(6000))target.Kill(true);
    }
   }catch{}
   finally{
    try{audio?.Dispose();}catch{}
    try{target.Dispose();}catch{}
   }
  });
 }
 public static void Shutdown(){
  try{
   var target=process;
   process=null;
   if(target!=null&&!target.HasExited){
    try{target.StandardInput.WriteLine("q");target.StandardInput.Flush();}catch{}
    if(!target.WaitForExit(4000))target.Kill(true);
   }
  }catch{}
  DropFeed();
 }
}
