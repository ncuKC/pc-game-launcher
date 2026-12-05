using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace ConsoleLauncher;
public sealed class ClipEditor:Window{
 [StructLayout(LayoutKind.Sequential)]
 struct XState{public uint Packet;public ushort Buttons;public byte Left;public byte Right;public short LX;public short LY;public short RX;public short RY;}
 [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")]
 static extern uint XInputGetState(uint index,out XState state);
 const ushort Up=0x0001,Down=0x0002,Left=0x0004,Right=0x0008,Start=0x0010,Back=0x0020,Lb=0x0100,Rb=0x0200,BtnA=0x1000,BtnB=0x2000,BtnX=0x4000,BtnY=0x8000;
 const double LineWidth=1600;
 enum Stage{List,Busy,Edit}
 static ClipEditor? opened;
 public static bool IsOpen=>opened!=null;
 public static void OpenWindow(){
  if(opened!=null)return;
  opened=new ClipEditor();
  opened.Show();
  opened.Activate();
 }
 static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
 Stage stage=Stage.List;
 List<Recording> items=new();
 int index;
 Recording? chosen;
 string? proxy;
 double duration;
 double pointA=-1,pointB=-1;
 bool playing,busy,ready;
 ushort previous=0xFFFF;
 DateTime last=DateTime.Now;
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(33)};
 readonly TextBlock heading=new(){Text="Записи игр",FontSize=44,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,Margin=new Thickness(60,36,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
 readonly StackPanel listBox=new(){Margin=new Thickness(60,130,0,0),Width=1300,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
 readonly Grid busyPanel=new();
 readonly TextBlock note=new(){FontSize=30,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,MaxWidth=1400};
 readonly Border barFill=new(){Height=8,Width=0,CornerRadius=new CornerRadius(4),Background=Ui.B("#66C0F4"),HorizontalAlignment=HorizontalAlignment.Left};
 readonly Grid editPanel=new(){Visibility=Visibility.Collapsed};
 readonly MediaElement video=new(){LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Manual,Stretch=Stretch.Uniform,Width=1280,Height=720,Margin=new Thickness(320,100,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
 readonly Canvas line=new(){Width=LineWidth,Height=44,Background=Ui.B("#26FFFFFF"),Margin=new Thickness(160,860,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
 readonly Border selection=new(){Height=44,Background=Ui.B("#774DA3FF")};
 readonly Border playhead=new(){Width=4,Height=44,Background=Brushes.White};
 readonly Border markA=new(){Width=6,Height=44,Background=Ui.B("#7BD88F"),Visibility=Visibility.Collapsed};
 readonly Border markB=new(){Width=6,Height=44,Background=Ui.B("#FF7A7A"),Visibility=Visibility.Collapsed};
 readonly TextBlock info=new(){FontSize=26,Foreground=Ui.B("#C6D4DF"),Margin=new Thickness(160,920,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
 readonly TextBlock hint=new(){FontSize=20,Foreground=Ui.B("#8F98A0"),Margin=new Thickness(60,0,60,26),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,TextWrapping=TextWrapping.Wrap};
 public ClipEditor(){
  WindowStyle=WindowStyle.None;
  ResizeMode=ResizeMode.NoResize;
  WindowState=WindowState.Maximized;
  Topmost=true;
  ShowInTaskbar=false;
  Cursor=Cursors.None;
  Background=Ui.B("#0B0F15");
  Foreground=Brushes.White;
  FontFamily=new FontFamily("Segoe UI");
  var root=new Grid{Width=1920,Height=1080,Background=Ui.B("#0B0F15")};
  root.Children.Add(heading);
  root.Children.Add(listBox);
  var track=new Border{Width=600,Height=8,CornerRadius=new CornerRadius(4),Background=Ui.B("#26FFFFFF"),Margin=new Thickness(0,120,0,0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  var fillHost=new Grid{Width=600,Height=8,Margin=new Thickness(0,120,0,0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  fillHost.Children.Add(barFill);
  busyPanel.Children.Add(note);
  busyPanel.Children.Add(track);
  busyPanel.Children.Add(fillHost);
  busyPanel.Visibility=Visibility.Collapsed;
  root.Children.Add(busyPanel);
  line.Children.Add(selection);
  line.Children.Add(playhead);
  line.Children.Add(markA);
  line.Children.Add(markB);
  editPanel.Children.Add(video);
  editPanel.Children.Add(line);
  editPanel.Children.Add(info);
  root.Children.Add(editPanel);
  root.Children.Add(hint);
  Content=new Viewbox{Stretch=Stretch.Uniform,Child=root};
  video.MediaOpened+=(_,_)=>{
   duration=video.NaturalDuration.HasTimeSpan?video.NaturalDuration.TimeSpan.TotalSeconds:(chosen?.Seconds??0);
   ready=true;
   SetStage(Stage.Edit);
  };
  video.MediaFailed+=async(_,e)=>{
   ShowBusy("Не удалось воспроизвести запись: "+e.ErrorException.Message,-1);
   await Task.Delay(4000);
   ShowList();
  };
  PreviewKeyDown+=(_,e)=>{
   if(e.Key==Key.Escape){
    e.Handled=true;
    if(stage==Stage.Edit)BackToList();
    else if(stage==Stage.List)Close();
   }
  };
  Loaded+=async(_,_)=>{
   timer.Tick+=Tick;
   timer.Start();
   items=await Task.Run(Clips.Scan);
   ShowList();
  };
  Closed+=(_,_)=>{
   timer.Stop();
   try{video.Close();}catch{}
   DropProxy();
   opened=null;
   try{Application.Current?.MainWindow?.Activate();}catch{}
  };
 }
 static string Clock(double seconds){
  var span=TimeSpan.FromSeconds(Math.Max(0,seconds));
  return span.TotalHours>=1?span.ToString(@"h\:mm\:ss"):span.ToString(@"mm\:ss");
 }
 static string Safe(string text){
  foreach(var bad in Path.GetInvalidFileNameChars())text=text.Replace(bad,'_');
  return text.Trim();
 }
 void Ui2(Action action)=>Dispatcher.BeginInvoke(action);
 void SetStage(Stage next){
  stage=next;
  listBox.Visibility=next==Stage.List?Visibility.Visible:Visibility.Collapsed;
  busyPanel.Visibility=next==Stage.Busy?Visibility.Visible:Visibility.Collapsed;
  editPanel.Visibility=next==Stage.Edit?Visibility.Visible:Visibility.Collapsed;
  heading.Text=next==Stage.Edit&&chosen!=null?chosen.Game+" · "+chosen.When.ToString("d MMMM HH:mm"):"Записи игр";
  string a=Controller.Label("A"),b=Controller.Label("B"),x=Controller.Label("X"),y=Controller.Label("Y");
  hint.Text=next==Stage.Edit
   ?a+" — пуск/пауза   ·   "+x+" — начало (Точка A)   ·   "+y+" — конец (Точка Б)   ·   ◄► ±5 с   ·   LB/RB ±30 с   ·   Левый стик — перемотка   ·   Start — сохранить   ·   Back — сбросить   ·   "+b+" — назад"
   :next==Stage.List?a+" — открыть   ·   ▲▼ — выбор   ·   "+b+" — закрыть":"";
 }
 void ShowBusy(string text,int percent){
  if(stage!=Stage.Busy)SetStage(Stage.Busy);
  note.Text=text;
  barFill.Width=percent>=0?600*percent/100.0:0;
 }
 void ShowList(){
  busy=false;
  ready=false;
  SetStage(Stage.List);
  listBox.Children.Clear();
  if(items.Count==0){
   listBox.Children.Add(new TextBlock{Text="Записи не найдены.\n\nВключите фоновую запись: Steam → Настройки → Запись игры.\nЯ ищу в папке Steam\\userdata\\<номер>\\gamerecordings\\video. Если вы выбрали другой каталог, записи оттуда пока не видны.",FontSize=26,Foreground=Ui.B("#9FB3C8"),TextWrapping=TextWrapping.Wrap});
   return;
  }
  index=Math.Clamp(index,0,items.Count-1);
  int first=Math.Max(0,Math.Min(index-4,items.Count-9));
  for(int i=first;i<Math.Min(items.Count,first+9);i++){
   var item=items[i];
   bool on=i==index;
   var text=new TextBlock{Text=item.Game+"   ·   "+item.When.ToString("d MMM yyyy, HH:mm")+"   ·   "+(item.Seconds>0?Clock(item.Seconds):"?"),FontSize=28,FontWeight=FontWeights.SemiBold,Foreground=on?Ui.B("#0E141B"):Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis};
   listBox.Children.Add(new Border{Height=70,CornerRadius=new CornerRadius(12),Padding=new Thickness(24,0,24,0),Margin=new Thickness(0,0,0,10),Background=on?Ui.B("#66C0F4"):Ui.B("#26FFFFFF"),Child=text});
  }
 }
 async void Begin(Recording recording){
  if(busy)return;
  busy=true;
  chosen=recording;
  pointA=pointB=-1;
  ShowBusy("Подготовка…",0);
  bool tools=await Clips.EnsureFfmpeg(text=>Ui2(()=>ShowBusy(text,-1)));
  if(!tools){
   ShowBusy("Не удалось получить ffmpeg. Положите ffmpeg.exe в папку "+Clips.Tools+" и повторите.",-1);
   await Task.Delay(6000);
   ShowList();
   return;
  }
  DropProxy();
  Directory.CreateDirectory(Clips.Temp);
  proxy=Path.Combine(Clips.Temp,Guid.NewGuid().ToString("N")+".mp4");
  ShowBusy("Подготовка записи… 0%",0);
  bool ok=await Clips.Run("-y -i \""+recording.Mpd+"\" -c copy -movflags +faststart \""+proxy+"\"",recording.Seconds,percent=>Ui2(()=>ShowBusy("Подготовка записи… "+percent+"%",percent)));
  if(!ok||!File.Exists(proxy)){
   ShowBusy("Не удалось подготовить запись (ffmpeg завершился с ошибкой).",-1);
   await Task.Delay(5000);
   ShowList();
   return;
  }
  ShowBusy("Открываю…",-1);
  video.Source=new Uri(proxy);
  video.Play();
  video.Pause();
  playing=false;
  busy=false;
 }
 void DropProxy(){
  try{
   if(proxy!=null&&File.Exists(proxy)){
    video.Source=null;
    File.Delete(proxy);
   }
  }catch{}
  proxy=null;
 }
 void BackToList(){
  try{video.Stop();}catch{}
  DropProxy();
  ShowList();
 }
 double Pos()=>video.Position.TotalSeconds;
 void Seek(double delta){
  double target=Math.Clamp(Pos()+delta,0,Math.Max(0,duration-0.05));
  video.Position=TimeSpan.FromSeconds(target);
 }
 void Refresh(){
  double total=Math.Max(duration,0.01);
  double pos=Math.Clamp(Pos(),0,total);
  double a=pointA>=0?pointA:0;
  double b=pointB>=0?pointB:total;
  Canvas.SetLeft(playhead,pos/total*LineWidth-2);
  Canvas.SetLeft(selection,a/total*LineWidth);
  selection.Width=Math.Max(0,(b-a)/total*LineWidth);
  markA.Visibility=pointA>=0?Visibility.Visible:Visibility.Collapsed;
  markB.Visibility=pointB>=0?Visibility.Visible:Visibility.Collapsed;
  Canvas.SetLeft(markA,a/total*LineWidth-3);
  Canvas.SetLeft(markB,b/total*LineWidth-3);
  info.Text=Clock(pos)+" / "+Clock(total)+"      Начало "+(pointA>=0?Clock(pointA):"—")+"      Конец "+(pointB>=0?Clock(pointB):"—")+"      Клип "+Clock(b-a);
 }
 void Tick(object? sender,EventArgs e){
  var now=DateTime.Now;
  double dt=Math.Min(.05,(now-last).TotalSeconds);
  last=now;
  if(stage==Stage.Edit&&ready)Refresh();
  if(!IsActive)return;
  XState state=default;
  bool got=false;
  try{
   for(uint i=0;i<4&&!got;i++){
    if(XInputGetState(i,out var next)==0){state=next;got=true;}
   }
  }catch{timer.Stop();return;}
  if(!got)return;
  ushort buttons=state.Buttons;
  if(previous==0xFFFF)previous=buttons;
  ushort pressed=(ushort)(buttons&~previous);
  previous=buttons;
  if(stage==Stage.Edit&&ready&&!busy){
   double lx=state.LX/32767.0;
   if(Math.Abs(lx)>.24)Seek(Math.Sign(lx)*lx*lx*90*dt);
   double rx=state.RX/32767.0;
   if(Math.Abs(rx)>.24)Seek(rx*8*dt);
  }
  if(pressed!=0)Press(pressed);
 }
 void Press(ushort code){
  if(stage==Stage.List){
   if((code&Up)!=0&&items.Count>0){index=(index-1+items.Count)%items.Count;ShowList();}
   else if((code&Down)!=0&&items.Count>0){index=(index+1)%items.Count;ShowList();}
   else if((code&BtnA)!=0&&items.Count>0)Begin(items[index]);
   else if((code&BtnB)!=0)Close();
   return;
  }
  if(stage!=Stage.Edit||!ready||busy)return;
  if((code&BtnA)!=0){
   if(playing)video.Pause();
   else video.Play();
   playing=!playing;
  }
  else if((code&BtnX)!=0){
   pointA=Pos();
   if(pointB>=0&&pointB<=pointA)pointB=-1;
  }
  else if((code&BtnY)!=0){
   double pos=Pos();
   if(pos>pointA)pointB=pos;
  }
  else if((code&Left)!=0)Seek(-5);
  else if((code&Right)!=0)Seek(5);
  else if((code&Up)!=0)Seek(1);
  else if((code&Down)!=0)Seek(-1);
  else if((code&Lb)!=0)Seek(-30);
  else if((code&Rb)!=0)Seek(30);
  else if((code&Back)!=0){pointA=pointB=-1;}
  else if((code&Start)!=0)Save();
  else if((code&BtnB)!=0)BackToList();
 }
 async void Save(){
  if(busy||proxy==null||chosen==null)return;
  double a=pointA>=0?pointA:0;
  double b=pointB>=0?pointB:duration;
  if(b-a<0.5)return;
  busy=true;
  video.Pause();
  playing=false;
  ShowBusy("Сохранение клипа… 0%",0);
  string message;
  try{
   Directory.CreateDirectory(Clips.OutDir);
   string path=Path.Combine(Clips.OutDir,Safe(chosen.Game)+"_"+chosen.When.ToString("yyyyMMdd_HHmmss")+"_"+Clock(a).Replace(':','-')+".mp4");
   string args="-y -ss "+a.ToString("F3",Inv)+" -to "+b.ToString("F3",Inv)+" -i \""+proxy+"\" -c copy -avoid_negative_ts make_zero \""+path+"\"";
   bool ok=await Clips.Run(args,b-a,percent=>Ui2(()=>ShowBusy("Сохранение клипа… "+percent+"%",percent)));
   message=ok&&File.Exists(path)?"Сохранено:\n"+path:"Не удалось сохранить клип.";
  }catch(Exception ex){message="Не удалось сохранить клип: "+ex.Message;}
  ShowBusy(message,100);
  await Task.Delay(3500);
  SetStage(Stage.Edit);
  busy=false;
 }
}
