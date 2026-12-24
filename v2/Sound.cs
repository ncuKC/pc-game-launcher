using System.Media;
using System.Reflection;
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
   void Warm(double start,double end,double freq,double gain,double attack,double release){
    int from=(int)(start*rate);
    int to=Math.Min(count,(int)(end*rate));
    for(int i=from;i<to;i++){
     double t=(double)(i-from)/rate;
     double env=Math.Max(0,Math.Min(Math.Min(1,t/attack),Math.Min(1,(end-start-t)/release)));
     env*=env;
     double sum=Math.Sin(2*Math.PI*freq*t)+.38*Math.Sin(2*Math.PI*freq*2*t)+.12*Math.Sin(2*Math.PI*freq*3*t);
     float value=(float)(sum*gain*env);
     left[i]+=value;
     right[i]+=value;
    }
   }
   void Pluck(double start,double freq,double gain,double pan,double decay){
    int from=(int)(start*rate);
    if(from>=count)return;
    int length=Math.Min(count-from,(int)(rate*decay*4));
    for(int i=0;i<length;i++){
     double t=(double)i/rate;
     double sum=Math.Sin(2*Math.PI*freq*t)+.3*Math.Sin(2*Math.PI*freq*2*t)*Math.Exp(-t*6);
     double value=sum*gain*Math.Exp(-t/decay)*Math.Min(1,t/.012);
     left[from+i]+=(float)(value*(1-pan));
     right[from+i]+=(float)(value*pan);
    }
   }
   void Thump(double start,double gain){
    int from=(int)(start*rate);
    if(from>=count)return;
    int length=Math.Min(count-from,(int)(rate*1.1));
    double phase=0;
    for(int i=0;i<length;i++){
     double t=(double)i/rate;
     double freq=52+70*Math.Exp(-t*9);
     phase+=2*Math.PI*freq/rate;
     float value=(float)(Math.Sin(phase)*gain*Math.Exp(-t/.38)*Math.Min(1,t/.006));
     left[from+i]+=value;
     right[from+i]+=value;
    }
   }
   Warm(0,4.5,73.42,.34,1.3,1.5);
   Warm(.6,4.5,110.00,.20,1.2,1.4);
   Warm(1.4,4.5,146.83,.12,1.2,1.4);
   Pluck(1.00,146.83,.20,.40,.45);
   Pluck(1.30,220.00,.18,.55,.45);
   Pluck(1.60,293.66,.16,.45,.50);
   Pluck(1.90,369.99,.14,.60,.55);
   Thump(2.35,.62);
   Warm(2.35,4.6,73.42,.30,.05,1.6);
   Warm(2.35,4.6,146.83,.16,.4,1.5);
   Warm(2.4,4.6,220.00,.10,.5,1.5);
   Warm(2.4,4.6,369.99,.07,.6,1.5);
   double cutoff=1.0-Math.Exp(-2*Math.PI*1400/rate);
   float lowLeft=0,lowRight=0;
   for(int i=0;i<count;i++){
    lowLeft+=(float)(cutoff*(left[i]-lowLeft));
    lowRight+=(float)(cutoff*(right[i]-lowRight));
    left[i]=lowLeft;
    right[i]=lowRight;
   }
   int d1=(int)(rate*.31),d2=(int)(rate*.43);
   for(int i=0;i<count;i++){
    if(i>=d1)left[i]+=left[i-d1]*.2f;
    if(i>=d2)right[i]+=right[i-d2]*.2f;
   }
   int fadeStart=count-(int)(rate*.7);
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
   float scale=peak>0?.55f/peak:1f;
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
 static bool OpenPart(MainWindow window,string name){
  try{
   var item=typeof(MainWindow).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)?.GetValue(window);
   return item?.GetType().GetProperty("IsOpen")?.GetValue(item) is true;
  }catch{return false;}
 }
 static bool QuietCard(){
  try{
   var app=System.Windows.Application.Current;
   if(app==null||!app.Dispatcher.CheckAccess())return false;
   if(app.MainWindow is not MainWindow window)return false;
   var details=typeof(MainWindow).GetField("inDetails",BindingFlags.NonPublic|BindingFlags.Instance)?.GetValue(window) is true;
   if(!details)return false;
   return !OpenPart(window,"popup")&&!OpenPart(window,"menu")&&!OpenPart(window,"keyboard");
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
  if(name=="move"&&QuietCard())return;
  try{
   if(!Cache.TryGetValue(name,out var data)){
    data=Build(name);
    Cache[name]=data;
   }
   new SoundPlayer(new MemoryStream(data)).Play();
  }catch{}
 }
}
