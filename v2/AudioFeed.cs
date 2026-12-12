using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace ConsoleLauncher;
internal interface ISound:IDisposable{
 string Format{get;}
 int Rate{get;}
 int Channels{get;}
 int Bits{get;}
 string Name{get;}
 event Action<byte[],int>? Data;
 void Start();
}
internal sealed class DeviceSound:ISound{
 readonly WasapiLoopbackCapture capture;
 public string Format{get;}
 public int Rate=>capture.WaveFormat.SampleRate;
 public int Channels=>capture.WaveFormat.Channels;
 public int Bits=>capture.WaveFormat.BitsPerSample;
 public string Name{get;}
 public event Action<byte[],int>? Data;
 DeviceSound(WasapiLoopbackCapture capture,string format,string name){
  this.capture=capture;
  Format=format;
  Name=name;
  capture.DataAvailable+=(_,e)=>{if(e.BytesRecorded>0)Data?.Invoke(e.Buffer,e.BytesRecorded);};
 }
 public static DeviceSound? TryCreate(){
  WasapiLoopbackCapture? capture=null;
  try{
   string device="?";
   try{
    using var enumerator=new MMDeviceEnumerator();
    var endpoint=enumerator.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
    device=endpoint.FriendlyName;
    capture=new WasapiLoopbackCapture(endpoint);
   }catch{
    capture=new WasapiLoopbackCapture();
   }
   int bits=capture.WaveFormat.BitsPerSample;
   string? format=bits==32?"f32le":bits==16?"s16le":null;
   if(format==null){capture.Dispose();return null;}
   return new DeviceSound(capture,format,"устройство «"+device+"»");
  }catch{
   try{capture?.Dispose();}catch{}
   return null;
  }
 }
 public void Start()=>capture.StartRecording();
 public void Dispose(){
  try{capture.StopRecording();}catch{}
  try{capture.Dispose();}catch{}
 }
}
public sealed class AudioFeed:IDisposable{
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr process,int flags,StringBuilder text,ref int size);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 readonly ISound sound;
 readonly NamedPipeServerStream pipe;
 readonly string name;
 readonly int rate,channels,frameBytes;
 readonly object gate=new();
 readonly Queue<byte[]> queue=new();
 volatile bool stop,connected;
 long real;
 double peak;
 readonly Thread worker;
 public string Device{get;}
 public string Description=>sound.Format+", "+rate+" Гц, "+channels+" кан.";
 public bool Connected=>connected;
 public long Real=>Interlocked.Read(ref real);
 public double Peak=>peak;
 public string Input=>"-f "+sound.Format+" -ar "+rate+" -ac "+channels+" -i \"\\\\.\\pipe\\"+name+"\"";
 internal AudioFeed(ISound sound){
  this.sound=sound;
  Device=sound.Name;
  rate=sound.Rate;
  channels=sound.Channels;
  frameBytes=Math.Max(1,channels*sound.Bits/8);
  name="pcl_audio_"+Guid.NewGuid().ToString("N");
  pipe=new NamedPipeServerStream(name,PipeDirection.Out,1,PipeTransmissionMode.Byte,PipeOptions.None);
  sound.Data+=OnData;
  worker=new Thread(Run){IsBackground=true};
  worker.Start();
  sound.Start();
 }
 void OnData(byte[] buffer,int count){
  if(count<=0)return;
  Measure(buffer,count);
  if(!connected)return;
  var copy=new byte[count];
  Buffer.BlockCopy(buffer,0,copy,0,count);
  lock(gate)queue.Enqueue(copy);
 }
 void Measure(byte[] buffer,int count){
  try{
   double max=0;
   if(sound.Format=="f32le"){
    for(int i=0;i+4<=count;i+=4){
     double value=Math.Abs(BitConverter.ToSingle(buffer,i));
     if(value>max)max=value;
    }
   }else{
    for(int i=0;i+2<=count;i+=2){
     double value=Math.Abs(BitConverter.ToInt16(buffer,i))/32768.0;
     if(value>max)max=value;
    }
   }
   if(max>peak)peak=max;
  }catch{}
 }
 static string? ImagePath(int pid){
  var handle=OpenProcess(0x1000,false,pid);
  if(handle==IntPtr.Zero)return null;
  try{
   var text=new StringBuilder(1024);
   int size=text.Capacity;
   return QueryFullProcessImageNameW(handle,0,text,ref size)?text.ToString():null;
  }finally{CloseHandle(handle);}
 }
 public static int FindGame(string appId,bool allowSteam){
  try{
   string? root=null;
   foreach(var folder in SteamUninstall.Folders()){
    var manifest=Path.Combine(folder,"appmanifest_"+appId+".acf");
    if(!File.Exists(manifest))continue;
    foreach(var line in File.ReadAllLines(manifest)){
     var parts=line.Split('"');
     if(parts.Length>=4&&parts[1]=="installdir"){root=Path.Combine(folder,"common",parts[3])+Path.DirectorySeparatorChar;break;}
    }
    break;
   }
   int best=0;
   long biggest=0;
   if(root!=null){
    foreach(var process in Process.GetProcesses()){
     try{
      var path=ImagePath(process.Id);
      if(path!=null&&path.StartsWith(root,StringComparison.OrdinalIgnoreCase)&&process.WorkingSet64>biggest){best=process.Id;biggest=process.WorkingSet64;}
     }catch{}
     finally{process.Dispose();}
    }
   }
   if(best!=0)return best;
   if(allowSteam){
    foreach(var process in Process.GetProcessesByName("steam")){
     int id=process.Id;
     process.Dispose();
     return id;
    }
   }
  }catch{}
  return 0;
 }
 public static AudioFeed? TryCreate(int pid,out string note){
  note="";
  if(pid>0){
   try{
    var processSound=ProcessSound.TryCreate(pid,out var error);
    if(processSound!=null)return new AudioFeed(processSound);
    note="захват звука процесса "+pid+" не удался ("+error+"), беру устройство по умолчанию";
   }catch(Exception ex){
    note="захват звука процесса недоступен ("+ex.GetType().Name+": "+ex.Message+"), беру устройство по умолчанию";
   }
  }else note="процесс игры не найден, беру устройство по умолчанию";
  try{
   var device=DeviceSound.TryCreate();
   return device==null?null:new AudioFeed(device);
  }catch{return null;}
 }
 void Run(){
  try{
   pipe.WaitForConnection();
   var clock=Stopwatch.StartNew();
   connected=true;
   long written=0;
   int perSecond=rate*frameBytes;
   var zeros=new byte[perSecond/10];
   while(!stop){
    while(true){
     byte[]? chunk;
     lock(gate)chunk=queue.Count>0?queue.Dequeue():null;
     if(chunk==null)break;
     pipe.Write(chunk,0,chunk.Length);
     written+=chunk.Length;
     Interlocked.Add(ref real,chunk.Length);
    }
    long behind=(long)(clock.Elapsed.TotalSeconds*perSecond)-written;
    if(behind>perSecond/4){
     long need=behind-perSecond/20;
     need-=need%frameBytes;
     while(need>0&&!stop){
      int count=(int)Math.Min(need,zeros.Length);
      count-=count%frameBytes;
      if(count<=0)break;
      pipe.Write(zeros,0,count);
      written+=count;
      need-=count;
     }
    }
    Thread.Sleep(10);
   }
  }catch{}
 }
 public void Dispose(){
  stop=true;
  connected=false;
  try{sound.Data-=OnData;}catch{}
  try{sound.Dispose();}catch{}
  try{pipe.Dispose();}catch{}
 }
}
