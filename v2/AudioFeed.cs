using System.Diagnostics;
using System.IO.Pipes;
using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace ConsoleLauncher;
public sealed class AudioFeed:IDisposable{
 readonly WasapiLoopbackCapture capture;
 readonly NamedPipeServerStream pipe;
 readonly string name;
 readonly string format;
 readonly int rate,channels,frameBytes;
 readonly object gate=new();
 readonly Queue<byte[]> queue=new();
 volatile bool stop,connected;
 long real;
 double peak;
 readonly Thread worker;
 public string Device{get;}
 public string Description=>format+", "+rate+" Гц, "+channels+" кан.";
 public bool Connected=>connected;
 public long Real=>Interlocked.Read(ref real);
 public double Peak=>peak;
 public string Input=>"-f "+format+" -ar "+rate+" -ac "+channels+" -i \"\\\\.\\pipe\\"+name+"\"";
 AudioFeed(WasapiLoopbackCapture capture,string format,string device){
  this.capture=capture;
  this.format=format;
  Device=device;
  rate=capture.WaveFormat.SampleRate;
  channels=capture.WaveFormat.Channels;
  frameBytes=Math.Max(1,channels*capture.WaveFormat.BitsPerSample/8);
  name="pcl_audio_"+Guid.NewGuid().ToString("N");
  pipe=new NamedPipeServerStream(name,PipeDirection.Out,1,PipeTransmissionMode.Byte,PipeOptions.None);
  capture.DataAvailable+=(_,e)=>{
   if(e.BytesRecorded<=0)return;
   Measure(e.Buffer,e.BytesRecorded);
   if(!connected)return;
   var copy=new byte[e.BytesRecorded];
   Buffer.BlockCopy(e.Buffer,0,copy,0,e.BytesRecorded);
   lock(gate)queue.Enqueue(copy);
  };
  capture.StartRecording();
  worker=new Thread(Run){IsBackground=true};
  worker.Start();
 }
 void Measure(byte[] buffer,int count){
  try{
   double max=0;
   if(format=="f32le"){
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
 public static AudioFeed? TryCreate(){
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
   return new AudioFeed(capture,format,device);
  }catch{
   try{capture?.Dispose();}catch{}
   return null;
  }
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
  try{capture.StopRecording();}catch{}
  try{capture.Dispose();}catch{}
  try{pipe.Dispose();}catch{}
 }
}
