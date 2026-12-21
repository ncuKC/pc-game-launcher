using System.Media;
using System.Windows.Controls;
namespace ConsoleLauncher;
public static class Sound{
 static readonly Dictionary<string,byte[]> Cache=new();
 static readonly object JingleLock=new();
 static byte[]? jingle;
 static bool jinglePlayed;
 static DateTime jingleUntil=DateTime.MinValue;
 const double JingleSeconds=4.8;
 public static bool Enabled{get;private set;}=true;
 static string SettingFile=>Path.Combine(Library.Root,"sound.txt");
 public static void Load(){
  try{
   if(File.Exists(SettingFile))Enabled=File.ReadAllText(SettingFile).Trim()!="off";
  }catch{}
  if(Enabled)_=Task.Run(()=>{try{Jingle();}catch{}});
 }
 public static void Toggle(){
  Enabled=!Enabled;
  try{
   Directory.CreateDirectory(Library.Root);
   File.WriteAllText(SettingFile,Enabled?"on":"off");
  }catch{}
 }
 static byte[] Make(double[] freqs,double seconds,double volume){
  const int rate=22050;
  int count=(int)(rate*seconds);
  using var stream=new MemoryStream();
  using var writer=new BinaryWriter(stream);
  writer.Write(new[]{'R','I','F','F'});
  writer.Write(36+count*2);
  writer.Write(new[]{'W','A','V','E','f','m','t',' '});
  writer.Write(16);
  writer.Write((short)1);
  writer.Write((short)1);
  writer.Write(rate);
  writer.Write(rate*2);
  writer.Write((short)2);
  writer.Write((short)16);
  writer.Write(new[]{'d','a','t','a'});
  writer.Write(count*2);
  for(int i=0;i<count;i++){
   double t=(double)i/rate;
   double fall=1-(double)i/count;
   double envelope=Math.Min(1,t/0.004)*fall*fall;
   double sum=0;
   foreach(var freq in freqs)sum+=Math.Sin(2*Math.PI*freq*t);
   double sample=sum/freqs.Length*volume*envelope;
   writer.Write((short)(sample*short.MaxValue));
  }
  writer.Flush();
  return stream.ToArray();
 }
 static byte[] Jingle(){
  lock(JingleLock){
   if(jingle!=null)return jingle;
   const int rate=44100;
   int count=(int)(rate*JingleSeconds);
   var left=new float[count];
   var right=new float[count];
   void Bell(double start,double freq,double gain,double pan,double decay){
    int from=(int)(start*rate);
    if(from>=count)return;
    var ratios=new[]{1.0,2.0,3.01,4.17};
    var amps=new[]{1.0,.42,.2,.09};
    var fades=new[]{1.0,.6,.4,.25};
    int length=Math.Min(count-from,(int)(rate*decay*4.5));
    for(int i=0;i<length;i++){
     double t=(double)i/rate;
     double sum=0;
     for(int p=0;p<ratios.Length;p++)sum+=Math.Sin(2*Math.PI*freq*ratios[p]*t)*amps[p]*Math.Exp(-t/(decay*fades[p]));
     double value=sum*gain*Math.Min(1,t/.004);
     left[from+i]+=(float)(value*(1-pan));
     right[from+i]+=(float)(value*pan);
    }
   }
   void Pad(double start,double end,double freq,double gain){
    int from=(int)(start*rate);
    int to=Math.Min(count,(int)(end*rate));
    for(int i=from;i<to;i++){
     double t=(double)(i-from)/rate;
     double env=Math.Max(0,Math.Min(Math.Min(1,t/1.5),Math.Min(1,(end-start-t)/1.3)));
     env*=env;
     double sum=Math.Sin(2*Math.PI*freq*t)+.55*Math.Sin(2*Math.PI*freq*1.0045*t)+.55*Math.Sin(2*Math.PI*freq*.9955*t);
     float value=(float)(sum*gain*env);
     left[i]+=value;
     right[i]+=value;
    }
   }
   Pad(0,4.5,146.83,.10);
   Pad(.2,4.5,220.00,.08);
   Pad(.5,4.5,293.66,.06);
   Pad(.5,4.5,369.99,.05);
   Bell(.45,440.00,.30,.35,.55);
   Bell(.75,587.33,.30,.55,.60);
   Bell(1.05,739.99,.30,.40,.65);
   Bell(1.35,880.00,.30,.60,.70);
   Bell(1.65,1108.73,.24,.50,.80);
   Bell(2.10,293.66,.34,.50,1.20);
   Bell(2.10,587.33,.32,.40,1.00);
   Bell(2.10,739.99,.26,.60,1.00);
   Bell(2.10,880.00,.26,.50,1.10);
   Bell(2.45,1174.66,.12,.30,1.00);
   Bell(2.45,1318.51,.18,.70,1.00);
   int d1=(int)(rate*.27),d2=(int)(rate*.36);
   for(int i=0;i<count;i++){
    if(i>=d1)left[i]+=left[i-d1]*.32f;
    if(i>=d2)right[i]+=right[i-d2]*.32f;
   }
   int fadeStart=count-(int)(rate*.6);
   float peak=0;
   for(int i=0;i<count;i++){
    if(i>=fadeStart){
     float gain=(float)(count-i)/(count-fadeStart);
     gain*=gain;
     left[i]*=gain;
     right[i]*=gain;
    }
    peak=Math.Max(peak,Math.Max(Math.Abs(left[i]),Math.Abs(right[i])));
   }
   float scale=peak>0?.6f/peak:1f;
   using var stream=new MemoryStream();
   using var writer=new BinaryWriter(stream);
   writer.Write(new[]{'R','I','F','F'});
   writer.Write(36+count*4);
   writer.Write(new[]{'W','A','V','E','f','m','t',' '});
   writer.Write(16);
   writer.Write((short)1);
   writer.Write((short)2);
   writer.Write(rate);
   writer.Write(rate*4);
   writer.Write((short)4);
   writer.Write((short)16);
   writer.Write(new[]{'d','a','t','a'});
   writer.Write(count*4);
   for(int i=0;i<count;i++){
    writer.Write((short)(Math.Clamp(left[i]*scale,-1f,1f)*short.MaxValue));
    writer.Write((short)(Math.Clamp(right[i]*scale,-1f,1f)*short.MaxValue));
   }
   writer.Flush();
   jingle=stream.ToArray();
   return jingle;
  }
 }
 static byte[] Build(string name)=>name switch{
  "move"=>Make(new[]{900.0},0.035,0.18),
  "select"=>Make(new[]{660.0,990.0},0.12,0.25),
  "back"=>Make(new[]{440.0},0.09,0.22),
  "open"=>Make(new[]{520.0,780.0},0.16,0.22),
  _=>Make(new[]{600.0},0.05,0.15)
 };
 static bool WebOpen(){
  try{
   var app=System.Windows.Application.Current;
   if(app==null||!app.Dispatcher.CheckAccess())return false;
   var panel=app.MainWindow?.Content as Panel;
   return panel!=null&&panel.Children.OfType<WebPage>().Any(item=>item.IsOpen);
  }catch{return false;}
 }
 public static void Play(string name){
  if(!Enabled)return;
  if(DateTime.Now<jingleUntil)return;
  if(name=="open"&&!jinglePlayed){
   jinglePlayed=true;
   try{
    var data=Jingle();
    jingleUntil=DateTime.Now.AddSeconds(JingleSeconds);
    new SoundPlayer(new MemoryStream(data)).Play();
   }catch{}
   return;
  }
  if(WebOpen())return;
  try{
   if(!Cache.TryGetValue(name,out var data)){
    data=Build(name);
    Cache[name]=data;
   }
   new SoundPlayer(new MemoryStream(data)).Play();
  }catch{}
 }
}
