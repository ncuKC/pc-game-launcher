using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace ConsoleLauncher;
public sealed class ClipEditor:Grid{
 [StructLayout(LayoutKind.Sequential)]
 struct XState{public uint Packet;public ushort Buttons;public byte Left;public byte Right;public short LX;public short LY;public short RX;public short RY;}
 [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")]
 static extern uint XInputGetState(uint index,out XState state);
 const ushort Up=0x0001,Down=0x0002,Left=0x0004,Right=0x0008,BtnStart=0x0010,Lb=0x0100,Rb=0x0200,BtnA=0x1000,BtnB=0x2000,BtnX=0x4000,BtnY=0x8000;
 const double TrackWidth=1500;
 const int PageSize=8;
 public static event Action? Requested;
 public static void Request()=>Requested?.Invoke();
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(16)};
 readonly TextBlock message=new(){FontSize=24,Foreground=Ui.B("#FFE08A"),Margin=new Thickness(80,130,80,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,TextWrapping=TextWrapping.Wrap,MaxWidth=1760};
 readonly TextBlock info=new(){FontSize=26,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,Margin=new Thickness(210,935,0,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left};
 readonly WrapPanel hint=new(){VerticalAlignment=VerticalAlignment.Center};
 readonly StackPanel listPanel=new(){Margin=new Thickness(80,190,0,0),Width=1700,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left};
 readonly Border frameBox=new(){Width=1200,Height=675,Background=Brushes.Black,CornerRadius=new CornerRadius(10),Margin=new Thickness(360,170,0,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,ClipToBounds=true,Visibility=Visibility.Collapsed};
 readonly Image frame=new(){Stretch=Stretch.Uniform};
 readonly MediaElement player=new(){LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Manual,Stretch=Stretch.Uniform,Volume=1,Visibility=Visibility.Collapsed};
 readonly Border sharePanel=new(){Width=1200,Height=675,Background=Ui.B("#F20B0F15"),CornerRadius=new CornerRadius(10),Margin=new Thickness(360,170,0,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,Visibility=Visibility.Collapsed};
 readonly Image qrImage=new(){Width=420,Height=420,Stretch=Stretch.Uniform};
 readonly TextBlock shareUrl=new(){FontSize=28,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,18,0,0)};
 readonly Canvas track=new(){Width=TrackWidth,Height=40,Margin=new Thickness(210,880,0,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,Visibility=Visibility.Collapsed};
 readonly Border range=new(){Height=10,Background=Ui.B("#66C0F4"),CornerRadius=new CornerRadius(5)};
 readonly Border head=new(){Width=4,Height=34,Background=Brushes.White,CornerRadius=new CornerRadius(2)};
 readonly Border markA=new(){Width=6,Height=30,Background=Ui.B("#9BE564"),CornerRadius=new CornerRadius(3)};
 readonly Border markB=new(){Width=6,Height=30,Background=Ui.B("#FF7A7A"),CornerRadius=new CornerRadius(3),Visibility=Visibility.Collapsed};
 List<Recording> items=new();
 Recording? current;
 ClipShare? share;
 string? lastFile,previewFile;
 int mode,selected,frameSwitch,armedIndex=-1;
 double position,pointA,pointB=-1,hold,previewStart,seekTo;
 bool busy,frameBusy,playing;
 DateTime frameDue=DateTime.MaxValue,last=DateTime.Now,repeatAt=DateTime.MinValue,ignoreUntil=DateTime.MinValue,armedAt=DateTime.MinValue;
 ushort before;
 bool ltBefore,rtBefore;
 public ClipEditor(){
  Visibility=Visibility.Collapsed;
  Background=Ui.B("#F20B0F15");
  var canvas=new Grid{Width=1920,Height=1080};
  canvas.Children.Add(new TextBlock{Text="Записи игр",FontSize=44,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,Margin=new Thickness(80,50,0,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left});
  canvas.Children.Add(message);
  canvas.Children.Add(listPanel);
  var stage=new Grid();
  stage.Children.Add(frame);
  stage.Children.Add(player);
  frameBox.Child=stage;
  canvas.Children.Add(frameBox);
  player.MediaOpened+=(_,_)=>{
   if(seekTo>0.05)player.Position=TimeSpan.FromSeconds(seekTo);
  };
  player.MediaEnded+=(_,_)=>{StopPlay();Show();};
  player.MediaFailed+=(_,e)=>{
   StopPlay();
   Show();
   message.Text="Не удалось воспроизвести (кодек не поддерживается Windows): "+e.ErrorException?.Message;
  };
  RenderOptions.SetBitmapScalingMode(qrImage,BitmapScalingMode.NearestNeighbor);
  var shareStack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  shareStack.Children.Add(new Border{Background=Brushes.White,Padding=new Thickness(20),CornerRadius=new CornerRadius(12),HorizontalAlignment=HorizontalAlignment.Center,Child=qrImage});
  shareStack.Children.Add(shareUrl);
  shareStack.Children.Add(new TextBlock{Text="Наведите камеру телефона на QR-код. Телефон и ПК должны быть в одной Wi‑Fi сети. Откроется страница с кнопкой «Скачать».",FontSize=22,Foreground=Ui.B("#C9D6E2"),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,MaxWidth=900,Margin=new Thickness(0,14,0,0)});
  shareStack.Children.Add(new TextBlock{Text="При первом запуске Windows может спросить доступ в сеть — разрешите для частных сетей.",FontSize=18,Foreground=Ui.B("#9FB3C8"),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,MaxWidth=900,Margin=new Thickness(0,10,0,0)});
  sharePanel.Child=shareStack;
  canvas.Children.Add(sharePanel);
  track.Children.Add(new Border{Width=TrackWidth,Height=10,Background=Ui.B("#33FFFFFF"),CornerRadius=new CornerRadius(5)});
  Canvas.SetTop(range,0);
  track.Children.Add(range);
  Canvas.SetTop(markA,-10);
  track.Children.Add(markA);
  Canvas.SetTop(markB,-10);
  track.Children.Add(markB);
  Canvas.SetTop(head,-12);
  track.Children.Add(head);
  canvas.Children.Add(track);
  canvas.Children.Add(info);
  canvas.Children.Add(new Border{Height=48,VerticalAlignment=VerticalAlignment.Bottom,Background=Ui.B("#B3000000"),Padding=new Thickness(40,0,40,0),Child=hint});
  Children.Add(new Viewbox{Stretch=Stretch.Uniform,Child=canvas});
  timer.Tick+=(_,_)=>Poll();
  Requested+=()=>Dispatcher.BeginInvoke(new Action(Open));
 }
 static string Fmt(double seconds){
  var span=TimeSpan.FromSeconds(Math.Max(0,seconds));
  return span.TotalHours>=1?((int)span.TotalHours)+":"+span.Minutes.ToString("00")+":"+span.Seconds.ToString("00"):span.Minutes+":"+span.Seconds.ToString("00");
 }
 static double Norm(short value){
  double d=value/32767.0;
  return Math.Abs(d)<.24?0:d;
 }
 async void Open(){
  if(mode!=0)return;
  Gamepad.Blocked=true;
  Visibility=Visibility.Visible;
  mode=1;
  selected=0;
  armedIndex=-1;
  ignoreUntil=DateTime.Now.AddMilliseconds(600);
  message.Text="Ищу записи…";
  Show();
  last=DateTime.Now;
  timer.Start();
  await Reload(false);
 }
 async Task Reload(bool deep){
  try{
   if(deep){
    message.Text="Ищу записи на всех дисках (до 20 секунд)…";
    await Task.Run(Clips.Discover);
   }
   items=await Task.Run(Clips.Scan);
   if(items.Count==0&&!deep){
    message.Text="В стандартных папках нет. Ищу на всех дисках…";
    await Task.Run(Clips.Discover);
    items=await Task.Run(Clips.Scan);
   }
  }catch{items=new List<Recording>();}
  selected=0;
  armedIndex=-1;
  message.Text=items.Count==0?"Записей не найдено. "+Recorder.Status+" Записи Steam появляются, если включить их в Steam → Настройки → Запись игры.":"";
  if(mode==1)Show();
 }
 void CloseAll(){
  StopPlay();
  mode=0;
  timer.Stop();
  current=null;
  frame.Source=null;
  StopShare();
  Visibility=Visibility.Collapsed;
  _=Task.Delay(400).ContinueWith(_=>Dispatcher.BeginInvoke(new Action(()=>{if(mode==0)Gamepad.Blocked=false;})));
 }
 void StopShare(){
  try{share?.Dispose();}catch{}
  share=null;
 }
 void StopPlay(){
  bool was=playing;
  playing=false;
  if(!was&&previewFile==null)return;
  try{player.Stop();}catch{}
  player.Source=null;
  player.Visibility=Visibility.Collapsed;
  if(previewFile!=null){
   var file=previewFile;
   previewFile=null;
   _=Task.Run(async()=>{
    await Task.Delay(700);
    try{File.Delete(file);}catch{}
   });
  }
  if(was)frameDue=DateTime.Now.AddMilliseconds(100);
 }
 async void TogglePlay(){
  if(current==null||busy||mode!=2)return;
  if(playing){
   StopPlay();
   Show();
   return;
  }
  var item=current;
  busy=true;
  message.Text="Готовлю просмотр…";
  (string Path,double Start)? prepared=null;
  try{prepared=await Clips.Preview(item,position,45);}catch{}
  busy=false;
  if(current!=item||mode!=2){
   if(prepared!=null){
    var stale=prepared.Value.Path;
    try{File.Delete(stale);}catch{}
   }
   return;
  }
  if(prepared==null){
   message.Text="Не удалось подготовить просмотр";
   return;
  }
  message.Text="";
  previewFile=prepared.Value.Path;
  previewStart=prepared.Value.Start;
  seekTo=Math.Max(0,position-previewStart);
  player.Visibility=Visibility.Visible;
  player.Source=new Uri(previewFile);
  playing=true;
  player.Play();
  Show();
 }
 void Show(){
  bool edit=mode>=2;
  listPanel.Visibility=edit?Visibility.Collapsed:Visibility.Visible;
  frameBox.Visibility=edit?Visibility.Visible:Visibility.Collapsed;
  sharePanel.Visibility=mode==3?Visibility.Visible:Visibility.Collapsed;
  track.Visibility=edit?Visibility.Visible:Visibility.Collapsed;
  info.Visibility=edit?Visibility.Visible:Visibility.Collapsed;
  switch(mode){
   case 2:
    Ui.Hints(hint,("≡",playing?"Пауза":"Просмотр"),("◄►","Двигать"),("LB/RB","±10 с"),("LT/RT","±60 с"),("X","Точка А"),("Y","Точка Б"),("A","Сохранить"),("B","Назад"));
    break;
   case 3:
    Ui.Hints(hint,("B","Закрыть окно передачи"));
    break;
   case 4:
    Ui.Hints(hint,("A","Поделиться (QR для телефона)"),("X","Копировать файл"),("Y","Править дальше"),("B","К списку"));
    break;
   default:
    Ui.Hints(hint,("▲▼","Выбрать"),("A","Открыть"),("X","Удалить"),("Y","Искать на всех дисках"),("B","Закрыть"));
    break;
  }
  if(edit)return;
  listPanel.Children.Clear();
  int first=Math.Max(0,Math.Min(selected-PageSize/2,items.Count-PageSize));
  for(int index=first;index<Math.Min(items.Count,first+PageSize);index++){
   var item=items[index];
   bool on=index==selected;
   bool armed=index==armedIndex&&(DateTime.Now-armedAt).TotalSeconds<5;
   var title=new TextBlock{Text=armed?"Нажмите X ещё раз — удалить безвозвратно: "+item.Name:item.Name+"   ·   "+item.Start.ToString("d MMM HH:mm")+"   ·   "+Fmt(item.Length)+"   ·   "+(item.Clip?"клип":"фоновая запись"),FontSize=26,FontWeight=FontWeights.SemiBold,Foreground=armed?Brushes.White:on?Ui.B("#0E141B"):Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis};
   var path=new TextBlock{Text=ClipFiles.Target(item),FontSize=15,Foreground=armed?Ui.B("#FFE0E0"):on?Ui.B("#1D3A52"):Ui.B("#8FA3B8"),TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,3,0,0)};
   var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   stack.Children.Add(title);
   stack.Children.Add(path);
   listPanel.Children.Add(new Border{Height=82,Margin=new Thickness(0,0,0,8),Padding=new Thickness(24,0,24,0),CornerRadius=new CornerRadius(12),Background=armed?Ui.B("#E5484D"):on?Ui.B("#66C0F4"):Ui.B("#26FFFFFF"),Child=stack});
  }
 }
 void Update(){
  if(current==null)return;
  double length=Math.Max(1,current.Length);
  double endPoint=pointB>=0?pointB:length;
  Canvas.SetLeft(head,position/length*TrackWidth-2);
  Canvas.SetLeft(range,pointA/length*TrackWidth);
  range.Width=Math.Max(2,(endPoint-pointA)/length*TrackWidth);
  Canvas.SetLeft(markA,pointA/length*TrackWidth-3);
  markB.Visibility=pointB>=0?Visibility.Visible:Visibility.Collapsed;
  Canvas.SetLeft(markB,endPoint/length*TrackWidth-3);
  info.Text=(playing?"▶  ":"")+"Сейчас "+Fmt(position)+" / "+Fmt(length)+"     ·     А: "+Fmt(pointA)+"     ·     Б: "+(pointB>=0?Fmt(pointB):"конец")+"     ·     длина "+Fmt(endPoint-pointA);
 }
 async void OpenRecording(Recording item){
  if(busy)return;
  busy=true;
  try{
   if(!Clips.HasFfmpeg){
    message.Text="Загрузка ffmpeg…";
    bool ok=await Clips.EnsureFfmpeg(text=>message.Text=text);
    if(!ok)return;
   }
   message.Text="";
   current=item;
   lastFile=null;
   mode=2;
   position=0;
   pointA=0;
   pointB=-1;
   hold=0;
   frame.Source=null;
   Show();
   Update();
   frameDue=DateTime.Now;
  }finally{busy=false;}
 }
 async void DeleteSelected(DateTime now){
  if(items.Count==0||busy)return;
  var item=items[selected];
  if(armedIndex!=selected||(now-armedAt).TotalSeconds>=5){
   armedIndex=selected;
   armedAt=now;
   message.Text="Нажмите X ещё раз в течение 5 секунд, чтобы удалить эту запись вместе с папкой. Это нельзя отменить.";
   Show();
   return;
  }
  armedIndex=-1;
  busy=true;
  message.Text="Удаляю…";
  var result=await Task.Run(()=>ClipFiles.Delete(item));
  busy=false;
  if(result.Ok){
   items.Remove(item);
   selected=Math.Clamp(selected,0,Math.Max(0,items.Count-1));
  }
  message.Text=result.Message+(result.Ok&&items.Count==0?" Записей больше нет.":"");
  if(mode==1)Show();
 }
 async void LoadFrame(){
  var item=current;
  if(item==null)return;
  frameBusy=true;
  double target=position;
  var file=Path.Combine(Path.GetTempPath(),"sc_frame_"+(frameSwitch++%2)+".jpg");
  string? path=null;
  try{path=await Clips.Frame(item,target,file);}catch{}
  if(path!=null&&current==item){
   try{
    var image=new BitmapImage();
    image.BeginInit();
    image.CacheOption=BitmapCacheOption.OnLoad;
    image.CreateOptions=BitmapCreateOptions.IgnoreImageCache;
    image.UriSource=new Uri(path);
    image.EndInit();
    image.Freeze();
    frame.Source=image;
   }catch{}
  }
  frameBusy=false;
  if(current==item&&!playing&&Math.Abs(position-target)>.05)frameDue=DateTime.Now.AddMilliseconds(100);
 }
 async void Save(){
  var item=current;
  if(item==null||busy)return;
  StopPlay();
  busy=true;
  message.Text="Сохраняю клип…";
  double start=pointA;
  double end=pointB>pointA?pointB:item.Length;
  var result=await Clips.Export(item,start,end);
  message.Text=result.Message;
  busy=false;
  if(result.Ok&&result.File!=null){
   lastFile=result.File;
   mode=4;
   Show();
  }
 }
 void StartShare(){
  if(lastFile==null||!File.Exists(lastFile))return;
  try{
   StopShare();
   share=new ClipShare(lastFile);
   var image=new BitmapImage();
   using(var stream=new MemoryStream(share.Qr)){
    image.BeginInit();
    image.CacheOption=BitmapCacheOption.OnLoad;
    image.StreamSource=stream;
    image.EndInit();
   }
   image.Freeze();
   qrImage.Source=image;
   shareUrl.Text=share.Url;
   mode=3;
   Show();
  }catch(Exception ex){
   message.Text="Не удалось запустить передачу: "+ex.Message;
  }
 }
 void CopyFile(){
  if(lastFile==null||!File.Exists(lastFile))return;
  try{
   var list=new System.Collections.Specialized.StringCollection();
   list.Add(lastFile);
   Clipboard.SetFileDropList(list);
   message.Text="Файл скопирован в буфер обмена: вставьте его в чат (Ctrl+V)";
  }catch(Exception ex){message.Text="Не удалось скопировать: "+ex.Message;}
 }
 void Poll(){
  var now=DateTime.Now;
  double dt=Math.Min(.05,(now-last).TotalSeconds);
  last=now;
  if(mode==0)return;
  var window=Window.GetWindow(this);
  if(window==null||!window.IsActive)return;
  XState state=default;
  bool got=false;
  try{
   for(uint index=0;index<4&&!got;index++){
    if(XInputGetState(index,out var next)==0){state=next;got=true;}
   }
  }catch{timer.Stop();return;}
  if(!got)return;
  ushort buttons=state.Buttons;
  ushort pressed=(ushort)(buttons&~before);
  before=buttons;
  bool lt=state.Left>120,rt=state.Right>120;
  bool ltPressed=lt&&!ltBefore,rtPressed=rt&&!rtBefore;
  ltBefore=lt;
  rtBefore=rt;
  if(now<ignoreUntil)return;
  double lx=Norm(state.LX),ly=Norm(state.LY);
  if(mode==1){
   if(armedIndex>=0&&(now-armedAt).TotalSeconds>=5){
    armedIndex=-1;
    message.Text="";
    Show();
   }
   int move=0;
   if((pressed&Up)!=0)move=-1;
   else if((pressed&Down)!=0)move=1;
   else if(Math.Abs(ly)>.6&&now>=repeatAt){move=ly>0?-1:1;repeatAt=now.AddMilliseconds(220);}
   if(move!=0&&items.Count>0){
    if(armedIndex>=0){armedIndex=-1;message.Text="";}
    selected=(selected+move+items.Count)%items.Count;
    Show();
   }
   if((pressed&BtnX)!=0)DeleteSelected(now);
   if((pressed&BtnA)!=0&&items.Count>0&&!busy)OpenRecording(items[selected]);
   if((pressed&BtnY)!=0&&!busy)_=Reload(true);
   if((pressed&BtnB)!=0)CloseAll();
   return;
  }
  if(mode==3){
   if((pressed&BtnB)!=0){
    StopShare();
    mode=4;
    Show();
   }
   return;
  }
  if(mode==4){
   if((pressed&BtnA)!=0)StartShare();
   if((pressed&BtnX)!=0)CopyFile();
   if((pressed&BtnY)!=0){mode=2;message.Text="";Show();}
   if((pressed&BtnB)!=0){
    mode=1;
    current=null;
    frame.Source=null;
    message.Text="";
    Show();
   }
   return;
  }
  if(current==null)return;
  if(playing){
   position=Math.Clamp(previewStart+player.Position.TotalSeconds,0,current.Length);
   Update();
  }
  if((pressed&BtnStart)!=0)TogglePlay();
  double delta=0;
  if((pressed&Left)!=0){delta-=1;repeatAt=now.AddMilliseconds(350);}
  if((pressed&Right)!=0){delta+=1;repeatAt=now.AddMilliseconds(350);}
  if((pressed&Lb)!=0)delta-=10;
  if((pressed&Rb)!=0)delta+=10;
  if(ltPressed)delta-=60;
  if(rtPressed)delta+=60;
  if((pressed&(Left|Right))==0&&(buttons&(Left|Right))!=0&&now>=repeatAt){
   delta+=(buttons&Right)!=0?1:-1;
   repeatAt=now.AddMilliseconds(110);
  }
  if(Math.Abs(lx)>0){
   hold=Math.Min(2,hold+dt);
   delta+=lx*(3+hold*20)*dt;
  }else hold=0;
  if(delta!=0){
   if(playing){StopPlay();Show();}
   position=Math.Clamp(position+delta,0,current.Length);
   Update();
   frameDue=now.AddMilliseconds(250);
  }
  if((pressed&BtnX)!=0){
   pointA=position;
   if(pointB>=0&&pointB<=pointA)pointB=-1;
   Update();
  }
  if((pressed&BtnY)!=0){
   if(position>pointA){pointB=position;message.Text="";}
   else message.Text="Точка Б должна быть правее точки А";
   Update();
  }
  if((pressed&BtnA)!=0)Save();
  if((pressed&BtnB)!=0&&!busy){
   StopPlay();
   mode=1;
   current=null;
   frame.Source=null;
   message.Text="";
   Show();
   return;
  }
  if(!playing&&frameDue<=now&&!frameBusy){
   frameDue=DateTime.MaxValue;
   LoadFrame();
  }
 }
}
