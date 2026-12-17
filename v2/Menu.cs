using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;
namespace ConsoleLauncher;
public sealed class SideMenu:Border{
 sealed class Entry{
  public Border Box=new();
  public SolidColorBrush Fill=new(Idle);
  public TextBlock Icon=new();
  public TextBlock Label=new();
  public ScaleTransform Scale=new(1,1);
  public TranslateTransform Shift=new(0,0);
  public bool Danger;
  public string Name="";
  public string Description="";
  public string BaseLabel="";
  public string Target="";
  public Func<string>? Live;
  public Func<Task> Run=()=>Task.CompletedTask;
 }
 static Color Hex(string text)=>(Color)ColorConverter.ConvertFromString(text);
 static readonly Color Idle=Color.FromArgb(0x26,255,255,255);
 static readonly Color Accent=Hex("#66C0F4");
 static readonly Color DangerColor=Hex("#E5484D");
 static readonly Brush Dark=new SolidColorBrush(Hex("#0E141B"));
 static readonly FontFamily Icons=new("Segoe MDL2 Assets");
 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string RunName="PCGameLauncher";
 const string OldRunName="SteamConsoleLauncher";
 const double BarWidth=530;
 static SideMenu? current;
 readonly Dictionary<string,List<Entry>> pages=new();
 List<Entry> entries=new();
 string build="main",page="main",storageSummary="";
 int mainIndex;
 readonly StackPanel list=new();
 readonly TextBlock status=new(){FontSize=22,Foreground=Ui.B("#FFE08A"),TextWrapping=TextWrapping.Wrap,LineHeight=30,Margin=new Thickness(0,22,0,0)};
 readonly TextBlock sideTitle=new(){FontSize=30,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap};
 readonly TextBlock sideText=new(){FontSize=22,Foreground=Ui.B("#C6D4DF"),TextWrapping=TextWrapping.Wrap,LineHeight=32,Margin=new Thickness(0,14,0,0)};
 readonly TranslateTransform slide=new(-90,0);
 readonly Border updateCard=new(){CornerRadius=new CornerRadius(14),Padding=new Thickness(18,14,18,16),Margin=new Thickness(36,0,36,18),Background=Ui.B("#1FFFFFFF"),Visibility=Visibility.Collapsed};
 readonly TextBlock updateTitle=new(){FontSize=20,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis};
 readonly TextBlock updateInfo=new(){FontSize=16,Foreground=Ui.B("#9FB3C8"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0)};
 readonly Border updateFill=new(){Height=8,Width=0,CornerRadius=new CornerRadius(4),HorizontalAlignment=HorizontalAlignment.Left,Background=new LinearGradientBrush(Hex("#66C0F4"),Hex("#9BE564"),0)};
 readonly DispatcherTimer updateTimer=new(){Interval=TimeSpan.FromMilliseconds(250)};
 Entry autostart=new();
 Entry account=new();
 Entry epicAccount=new();
 Entry gogAccount=new();
 Entry record=new();
 Entry quality=new();
 Entry remote=new();
 Entry resetRemote=new();
 Entry stLauncher=new();
 Entry stSteam=new();
 Entry stClips=new();
 Entry stCache=new();
 Entry? restart,shutdown,armed;
 DateTime armedAt;
 int index,closing;
 bool busy,open;
 public bool IsOpen=>open;
 static SideMenu(){
  EventManager.RegisterClassHandler(typeof(Window),Keyboard.PreviewKeyDownEvent,new KeyEventHandler(OnWindowKey));
 }
 static void OnWindowKey(object sender,KeyEventArgs e){
  var menu=current;
  if(menu==null||!menu.open||e.Handled)return;
  if(sender!=Window.GetWindow(menu))return;
  if(e.Key==Key.Right&&menu.Forward())e.Handled=true;
  else if(e.Key==Key.Left&&menu.Backward())e.Handled=true;
 }
 static void OnPad(int code){
  var menu=current;
  if(menu==null||!menu.open)return;
  if(code==PadButton.DpadRight)menu.Forward();
  else if(code==PadButton.DpadLeft)menu.Backward();
 }
 bool Forward(){
  if(!open||busy||entries.Count==0)return false;
  var entry=entries[Math.Clamp(index,0,entries.Count-1)];
  if(entry.Target.Length==0)return false;
  Sound.Play("select");
  Activate();
  return true;
 }
 bool Backward(){
  if(!open||page=="main")return false;
  Sound.Play("back");
  Go("main",true);
  return true;
 }
 public SideMenu(Action close,Action quit,Action minimize){
  current=this;
  Gamepad.Pressed+=OnPad;
  Width=1260;
  HorizontalAlignment=HorizontalAlignment.Left;
  Visibility=Visibility.Collapsed;
  Opacity=0;
  RenderTransform=slide;
  var panel=new Border{
   Width=640,
   HorizontalAlignment=HorizontalAlignment.Left,
   Background=new LinearGradientBrush(Hex("#F2203246"),Hex("#EB0B1119"),0),
   BorderBrush=new SolidColorBrush(Color.FromArgb(0x55,255,255,255)),
   BorderThickness=new Thickness(0,0,1,0),
   Effect=new DropShadowEffect{BlurRadius=60,ShadowDepth=0,Opacity=.8,Color=Colors.Black}
  };
  var root=new StackPanel();
  panel.Child=root;
  var sideStack=new StackPanel();
  sideStack.Children.Add(sideTitle);
  sideStack.Children.Add(sideText);
  sideStack.Children.Add(status);
  var side=new Border{
   Width=560,
   HorizontalAlignment=HorizontalAlignment.Left,
   VerticalAlignment=VerticalAlignment.Top,
   Margin=new Thickness(672,40,0,0),
   Padding=new Thickness(30,26,30,30),
   CornerRadius=new CornerRadius(18),
   Background=Ui.B("#E6101A26"),
   BorderBrush=Ui.B("#33FFFFFF"),
   BorderThickness=new Thickness(1),
   Child=sideStack
  };
  var layout=new Grid();
  layout.Children.Add(panel);
  layout.Children.Add(side);
  Child=layout;
  var header=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(36,40,36,4)};
  header.Children.Add(new TextBlock{Text="\ue700",FontFamily=Icons,FontSize=34,Foreground=new SolidColorBrush(Accent),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,18,0)});
  header.Children.Add(new TextBlock{Text="Меню",FontSize=44,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center});
  root.Children.Add(header);
  var version=Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion??"development";
  root.Children.Add(new TextBlock{Text="Версия: "+version.Split('+')[0],FontSize=18,Foreground=Ui.B("#8F98A0"),Margin=new Thickness(36,0,36,18)});
  var bar=new Grid{Margin=new Thickness(0,12,0,0),Height=8};
  bar.Children.Add(new Border{Height=8,CornerRadius=new CornerRadius(4),Background=Ui.B("#26FFFFFF")});
  bar.Children.Add(updateFill);
  var cardPanel=new StackPanel();
  cardPanel.Children.Add(updateTitle);
  cardPanel.Children.Add(bar);
  cardPanel.Children.Add(updateInfo);
  updateCard.Child=cardPanel;
  root.Children.Add(updateCard);
  root.Children.Add(list);
  updateTimer.Tick+=(_,_)=>RefreshUpdate();
  Begin("main");
  Add("Продолжить","\ue768",()=>{close();return Task.CompletedTask;},"Закрыть меню и вернуться к списку игр.");
  Add("Свернуть лаунчер","\ue921",()=>{minimize();return Task.CompletedTask;},"Свернуть лаунчер в панель задач, чтобы увидеть рабочий стол или другие окна.");
  Sub("Запись и клипы","\ue714","rec","Просмотр и монтаж клипов, фоновая запись лаунчера и её качество.",()=>"Сейчас: "+(Recorder.Minutes==0?"фоновая запись выключена.":"последние "+Recorder.Minutes+" мин, 1080p, "+Recorder.Fps+" к/с."));
  Sub("Хранилище","\ue8b7","storage","Сколько места занимают записи, клипы и кэш лаунчера, и очистка.",()=>storageSummary);
  Sub("Steam","\ue77b","steam","Список игр из аккаунта и вход в Steam.",()=>{
   var (linked,_,count)=Accounts.SteamStatus();
   return linked?"Вы вошли, игр в аккаунте: "+count+".":"Вход не выполнен.";
  });
  Sub("Epic Games","\ue77b","epic","Библиотека игр из аккаунта Epic Games и вход.",()=>{
   var (linked,count)=Accounts.EpicStatus();
   return linked?"Вы вошли, игр в аккаунте: "+count+".":"Вход не выполнен.";
  });
  Sub("GOG","\ue77b","gog","Библиотека игр из аккаунта GOG и вход.",()=>{
   var (linked,count)=Accounts.GogStatus();
   return linked?"Вы вошли, игр в аккаунте: "+count+".":"Вход не выполнен.";
  });
  Sub("Лаунчер","\ue713","app","Автозапуск, удалённое управление с телефона, обновления и перезапуск самого лаунчера.",null);
  Sub("Питание","\ue7e8","power","Перезагрузка и выключение компьютера.",null);
  Add("Закрыть лаунчер","\ue711",()=>{quit();return Task.CompletedTask;},"Полностью закрыть лаунчер. Фоновая запись остановится.");
  Begin("rec");
  Add("Записи игр (клипы)","\ue714",()=>{
   close();
   ClipEditor.Request();
   return Task.CompletedTask;
  },"Просмотр записей Steam и фоновой записи лаунчера. Выберите запись, посмотрите её кнопкой просмотра, отметьте начало (А) и конец (Б), сохраните клип в «Видео\\Steam Clips» и поделитесь им: QR-код для телефона или копирование файла.");
  record=Add("","\ue7c8",ToggleRecord,"Лаунчер сам записывает экран и системный звук, когда запускается Steam-игра, и хранит последние 10, 20, 30 или 60 минут. Нажатие переключает значение. Если включена запись Steam, отключите её, чтобы не нагружать видеокарту дважды.",false,"Фоновая запись");
  quality=Add("","\ue713",ToggleQuality,"1080p при 30 или 60 кадрах в секунду. 60 кадров плавнее, но нагрузка на видеокарту и размер файлов больше. Применится при следующем запуске игры.",false,"Качество записи");
  Back();
  Begin("storage");
  stLauncher=Add("Записи лаунчера: …","\ue74d",()=>ClearStorage(stLauncher,true,ClearLauncher),"Фоновые записи, которые делает сам лаунчер (последние сессии). Нажатие очистит их. Уже сохранённые клипы не затрагиваются. Во время идущей записи очистка недоступна.",true,"Записи лаунчера");
  stSteam=Add("Записи Steam: …","\ue74d",()=>ClearStorage(stSteam,true,ClearSteamRecordings),"Фоновые записи и клипы Steam в папке userdata\\…\\gamerecordings. Очистка удалит их безвозвратно. Недоступна, пока запущена игра.",true,"Записи Steam");
  stClips=Add("Готовые клипы: …","\ue74d",()=>ClearStorage(stClips,true,ClearExportedClips),"Клипы, сохранённые вами в «Видео\\Steam Clips». Очистка удалит ВСЕ тамшние файлы без возможности восстановления. Если нужны только некоторые — удалите их вручную в проводнике.",true,"Готовые клипы");
  stCache=Add("Кэш лаунчера: …","\ue74d",()=>ClearStorage(stCache,false,ClearCache),"Обложки, скриншоты, описания и новости, скачанные лаунчером. При необходимости скачаются заново; очистка безопасна.",false,"Кэш лаунчера");
  Back();
  Begin("steam");
  Add("Обновить список игр","\ue895",()=>{
   close();
   OwnedSync.Request();
   return Task.CompletedTask;
  },"Заново загрузить игры из аккаунта Steam. Список кэшируется на 10 минут; здесь его можно обновить сразу.");
  account=Add("","\ue77b",()=>{
   close();
   if(Accounts.SteamStatus().Linked)Accounts.RequestSteamSignOut();
   else Accounts.RequestSteam();
   return Task.CompletedTask;
  },"Вход нужен, чтобы лаунчер показывал игры Steam. Выход скрывает игры Steam; Epic, GOG и «Свои» остаются.",false,"Аккаунт Steam");
  Back();
  Begin("epic");
  Add("Обновить список игр","\ue895",()=>{
   close();
   Accounts.RequestEpic();
   return Task.CompletedTask;
  },"Заново загрузить библиотеку из аккаунта Epic Games. Если вход уже выполнен, окно закроется само.");
  epicAccount=Add("","\ue77b",()=>{
   close();
   if(Accounts.EpicStatus().Linked)Accounts.RequestEpicSignOut();
   else Accounts.RequestEpic();
   return Task.CompletedTask;
  },"Вход нужен, чтобы лаунчер показывал купленные, но не установленные игры Epic. Выход убирает их из списка; установленные игры остаются.",false,"Аккаунт Epic Games");
  Back();
  Begin("gog");
  Add("Обновить список игр","\ue895",()=>{
   close();
   Accounts.RequestGog();
   return Task.CompletedTask;
  },"Заново загрузить библиотеку из аккаунта GOG. Если вход уже выполнен, окно закроется само.");
  gogAccount=Add("","\ue77b",()=>{
   close();
   if(Accounts.GogStatus().Linked)Accounts.RequestGogSignOut();
   else Accounts.RequestGog();
   return Task.CompletedTask;
  },"Вход нужен, чтобы лаунчер показывал купленные, но не установленные игры GOG. Выход убирает их из списка; установленные игры остаются.",false,"Аккаунт GOG");
  Back();
  Begin("app");
  autostart=Add("","\ue713",ToggleAutostart,"Запускать лаунчер вместе с Windows.",false,"Автозапуск Windows");
  remote=Add("","\ue717",ToggleRemote,"Телефон в той же Wi‑Fi сети сможет работать как пульт: кнопки геймпада, ход загрузок игр и выключение ПК. Адрес постоянный: открыть его можно без нового QR-кода. Пульт запускается вместе с лаунчером, пока включён.",false,"Удалённое управление");
  Add("Показать QR-код пульта","\ue71b",()=>{
   close();
   RemoteQr.Request();
   return Task.CompletedTask;
  },"Показать на экране QR-код и адрес пульта. Сканировать нужно один раз: дальше адрес остаётся тем же (если у ПК не поменялся IP в сети).");
  resetRemote=Add("Сбросить адрес пульта","\ue72c",ResetRemote,"Создать новый адрес пульта. Старые закладки на телефоне перестанут работать. Нужно, если адрес узнал кто-то лишний.",true);
  Add("Проверить и обновить лаунчер","\ue896",Install,"Проверить новую версию лаунчера и установить её. Если запущена игра, установку нужно повторить после её закрытия.");
  Add("Перезапустить лаунчер","\ue117",()=>{
   try{
    var exe=Environment.ProcessPath;
    if(!string.IsNullOrEmpty(exe)){
     var args="/c ping -n 3 127.0.0.1 >nul & start \"\" \""+exe+"\"";
     Process.Start(new ProcessStartInfo("cmd.exe",args){CreateNoWindow=true,UseShellExecute=false});
    }
   }catch{}
   quit();
   return Task.CompletedTask;
  },"Закрыть лаунчер и снова открыть его через несколько секунд.");
  Back();
  Begin("power");
  restart=Add("Перезагрузить ПК","\ue72c",()=>Power(restart!,"/r"),"Перезагрузить компьютер. Нужно нажать ещё раз в течение 5 секунд.",true);
  shutdown=Add("Выключить ПК","\ue7e8",()=>Power(shutdown!,"/s"),"Выключить компьютер. Нужно нажать ещё раз в течение 5 секунд.",true);
  Back();
  entries=pages["main"];
  RefreshAutostart();
  RefreshAccount();
  RefreshRecord();
  RefreshRemote();
 }
 void Begin(string name){
  build=name;
  pages[name]=new List<Entry>();
 }
 Entry Add(string text,string icon,Func<Task> run,string description,bool danger=false,string? name=null,Func<string>? live=null){
  var entry=new Entry{Run=run,Danger=danger,Description=description,Name=name??text,Live=live,BaseLabel=text};
  entry.Icon=new TextBlock{Text=icon,FontFamily=Icons,FontSize=24,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  entry.Label=new TextBlock{Text=text,FontSize=24,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  var grid=new Grid();
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(54)});
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  Grid.SetColumn(entry.Label,1);
  grid.Children.Add(entry.Icon);
  grid.Children.Add(entry.Label);
  var group=new TransformGroup();
  group.Children.Add(entry.Scale);
  group.Children.Add(entry.Shift);
  entry.Box=new Border{Height=58,Margin=new Thickness(36,0,36,8),Padding=new Thickness(10,0,16,0),CornerRadius=new CornerRadius(12),Background=entry.Fill,RenderTransformOrigin=new Point(0,.5),RenderTransform=group,Child=grid};
  pages[build].Add(entry);
  return entry;
 }
 Entry Sub(string text,string icon,string target,string description,Func<string>? live){
  var entry=Add(text+"  \u203a",icon,()=>{Go(target,true);return Task.CompletedTask;},description,false,text,live);
  entry.Target=target;
  return entry;
 }
 void Back(){
  Add("Назад","\ue72b",()=>{Go("main",true);return Task.CompletedTask;},"Вернуться в главное меню (или нажмите влево).");
 }
 static void SetLabel(Entry entry,string text){
  entry.BaseLabel=text;
  entry.Label.Text=text;
 }
 void Go(string name,bool animate){
  if(name!="main"&&page=="main")mainIndex=index;
  page=name;
  entries=pages[name];
  index=name=="main"?Math.Clamp(mainIndex,0,entries.Count-1):0;
  list.Children.Clear();
  foreach(var entry in entries)list.Children.Add(entry.Box);
  status.Text="";
  ResetPower();
  Highlight(true);
  if(animate)Enter();
  if(name=="storage")_=RefreshStorage();
 }
 void Enter(){
  var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
  for(int i=0;i<entries.Count;i++){
   var entry=entries[i];
   var delay=TimeSpan.FromMilliseconds(40+i*40);
   entry.Box.Opacity=0;
   entry.Shift.X=-50;
   entry.Shift.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-50,0,TimeSpan.FromMilliseconds(300)){BeginTime=delay,EasingFunction=ease});
   entry.Box.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(260)){BeginTime=delay});
  }
 }
 void UpdateSide(){
  if(entries.Count==0)return;
  var entry=entries[Math.Clamp(index,0,entries.Count-1)];
  sideTitle.Text=entry.Name;
  var live=entry.Live?.Invoke()??"";
  sideText.Text=live.Length>0?entry.Description+"\n\n"+live:entry.Description;
 }
 async Task RefreshStorage(){
  long launcher=0,steam=0,clips=0,cache=0;
  try{
   (launcher,steam,clips,cache)=await Task.Run(()=>(Storage.Size(Storage.Launcher),Storage.SizeAll(Storage.SteamRoots()),Storage.Size(Storage.Exported),Storage.SizeAll(Storage.CacheDirs())));
  }catch{}
  SetLabel(stLauncher,"Записи лаунчера: "+Storage.Format(launcher));
  SetLabel(stSteam,"Записи Steam: "+Storage.Format(steam));
  SetLabel(stClips,"Готовые клипы: "+Storage.Format(clips));
  SetLabel(stCache,"Кэш лаунчера: "+Storage.Format(cache));
  storageSummary="Всего занято: "+Storage.Format(launcher+steam+clips+cache)+".";
  UpdateSide();
 }
 string ClearLauncher(){
  if(Recorder.Recording)return "Сейчас идёт запись. Дождитесь конца игры.";
  return Storage.Clear(new[]{Storage.Launcher});
 }
 string ClearSteamRecordings(){
  if(GameRunning())return "Закройте игру, чтобы очистить записи Steam.";
  return Storage.Clear(Storage.SteamRoots());
 }
 string ClearExportedClips()=>Storage.Clear(new[]{Storage.Exported});
 string ClearCache()=>Storage.Clear(Storage.CacheDirs());
 async Task ClearStorage(Entry entry,bool confirm,Func<string> work){
  if(busy)return;
  if(confirm&&!(armed==entry&&(DateTime.Now-armedAt).TotalSeconds<5)){
   ResetPower();
   armed=entry;
   armedAt=DateTime.Now;
   entry.Label.Text="Подтвердите: очистить";
   status.Text="Нажмите ещё раз в течение 5 секунд. Это нельзя отменить.";
   return;
  }
  ResetPower();
  busy=true;
  try{
   status.Text="Очищаю…";
   var result=await Task.Run(work);
   await RefreshStorage();
   status.Text=result;
  }finally{busy=false;}
 }
 void SetBar(int percent){
  double target=BarWidth*Math.Clamp(percent,0,100)/100.0;
  updateFill.BeginAnimation(WidthProperty,new DoubleAnimation(target,TimeSpan.FromMilliseconds(240)));
 }
 void RefreshUpdate(){
  var state=SelfUpdate.State;
  if(state==SelfUpdate.Phase.Downloading){
   updateCard.Visibility=Visibility.Visible;
   updateTitle.Text="Загрузка обновления "+SelfUpdate.Version;
   updateInfo.Text=SelfUpdate.Percent+"%";
   SetBar(SelfUpdate.Percent);
  }else if(state==SelfUpdate.Phase.Ready){
   updateCard.Visibility=Visibility.Visible;
   updateTitle.Text="Обновление "+SelfUpdate.Version+" готово";
   updateInfo.Text="Установится при закрытии лаунчера или через «Лаунчер» → «Проверить и обновить».";
   SetBar(100);
  }else if(state==SelfUpdate.Phase.Failed){
   updateCard.Visibility=Visibility.Visible;
   updateTitle.Text="Не удалось загрузить обновление";
   updateInfo.Text=SelfUpdate.Error;
   SetBar(0);
  }else updateCard.Visibility=Visibility.Collapsed;
 }
 public void Open(){
  open=true;
  closing++;
  Visibility=Visibility.Visible;
  page="main";
  mainIndex=0;
  index=0;
  Go("main",false);
  ResetPower();
  RefreshAutostart();
  RefreshAccount();
  RefreshRecord();
  RefreshRemote();
  RefreshUpdate();
  updateTimer.Start();
  Highlight(true);
  var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
  BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(220)));
  slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-90,0,TimeSpan.FromMilliseconds(320)){EasingFunction=ease});
  Enter();
 }
 public void Close(){
  if(!open)return;
  open=false;
  updateTimer.Stop();
  int token=++closing;
  var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(190));
  fade.Completed+=(_,_)=>{if(token==closing)Visibility=Visibility.Collapsed;};
  BeginAnimation(OpacityProperty,fade);
  slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,-70,TimeSpan.FromMilliseconds(210)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseIn}});
 }
 public void Move(int delta){
  if(armed!=null){ResetPower();status.Text="";}
  index=((index+delta)%entries.Count+entries.Count)%entries.Count;
  status.Text="";
  Highlight(false);
 }
 public async void Activate(){
  var entry=entries[index];
  if(armed!=null&&entry!=armed){ResetPower();status.Text="";}
  var span=TimeSpan.FromMilliseconds(180);
  var ease=new BackEase{EasingMode=EasingMode.EaseOut,Amplitude=.5};
  entry.Scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(.94,1.03,span){EasingFunction=ease});
  entry.Scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(.94,1.03,span){EasingFunction=ease});
  await entry.Run();
 }
 void Highlight(bool instant){
  UpdateSide();
  for(int i=0;i<entries.Count;i++){
   var entry=entries[i];
   bool on=i==index;
   var target=on?(entry.Danger?DangerColor:Accent):Idle;
   Brush ink=on?(entry.Danger?Brushes.White:Dark):Brushes.White;
   entry.Label.Foreground=ink;
   entry.Icon.Foreground=ink;
   if(instant){
    entry.Fill.BeginAnimation(SolidColorBrush.ColorProperty,null);
    entry.Fill.Color=target;
   }else entry.Fill.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(target,TimeSpan.FromMilliseconds(130)));
   double size=on?1.03:1;
   entry.Scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(size,TimeSpan.FromMilliseconds(130)));
   entry.Scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(size,TimeSpan.FromMilliseconds(130)));
  }
 }
 static bool AutostartOn(){
  try{
   using var key=Registry.CurrentUser.OpenSubKey(RunKey);
   return key?.GetValue(RunName)!=null||key?.GetValue(OldRunName)!=null;
  }catch{return false;}
 }
 static bool SetAutostart(bool on){
  try{
   using var key=Registry.CurrentUser.CreateSubKey(RunKey);
   if(key==null)return false;
   key.DeleteValue(OldRunName,false);
   if(on){
    var exe=Environment.ProcessPath;
    if(string.IsNullOrEmpty(exe))return false;
    key.SetValue(RunName,"\""+exe+"\"");
   }else key.DeleteValue(RunName,false);
   return true;
  }catch{return false;}
 }
 void RefreshAutostart(){
  autostart.Label.Text="Автозапуск Windows: "+(AutostartOn()?"включён":"выключен");
 }
 void RefreshRemote(){
  remote.Label.Text="Удалённое управление: "+(Remote.Enabled?"включено":"выключено");
 }
 Task ToggleRemote(){
  Remote.Enabled=!Remote.Enabled;
  RefreshRemote();
  status.Text=Remote.Enabled
   ?(Remote.Running?"Пульт включён. Адрес: "+Remote.Url:"Не удалось запустить пульт: порты заняты.")
   :"Пульт выключен.";
  return Task.CompletedTask;
 }
 Task ResetRemote(){
  if(armed==resetRemote&&(DateTime.Now-armedAt).TotalSeconds<5){
   ResetPower();
   Remote.ResetToken();
   status.Text="Адрес пульта изменён. Покажите QR-код заново.";
   return Task.CompletedTask;
  }
  ResetPower();
  armed=resetRemote;
  armedAt=DateTime.Now;
  resetRemote.Label.Text="Подтвердите: сбросить адрес";
  status.Text="Нажмите ещё раз в течение 5 секунд. Старые закладки на телефоне перестанут работать.";
  return Task.CompletedTask;
 }
 void RefreshAccount(){
  var (linked,_,count)=Accounts.SteamStatus();
  account.Label.Text=linked?"Выйти из Steam (игр: "+count+")":"Войти в Steam";
  var (epicLinked,epicCount)=Accounts.EpicStatus();
  epicAccount.Label.Text=epicLinked?"Выйти из Epic Games (игр: "+epicCount+")":"Войти в Epic Games";
  var (gogLinked,gogCount)=Accounts.GogStatus();
  gogAccount.Label.Text=gogLinked?"Выйти из GOG (игр: "+gogCount+")":"Войти в GOG";
 }
 void RefreshRecord(){
  record.Label.Text="Фоновая запись: "+(Recorder.Minutes==0?"выключена":Recorder.Minutes+" мин");
  quality.Label.Text="Качество: 1080p, "+Recorder.Fps+" к/с";
  UpdateSide();
 }
 Task ToggleQuality(){
  Recorder.ToggleFps();
  RefreshRecord();
  status.Text=Recorder.Fps==60?"Выбрано 60 кадров/с. Применится при следующем запуске игры.":"Выбрано 30 кадров/с. Применится при следующем запуске игры.";
  return Task.CompletedTask;
 }
 async Task ToggleRecord(){
  if(busy)return;
  busy=true;
  try{
   int next=Recorder.NextMinutes();
   if(next>0&&!Recorder.Ready){
    status.Text="Подготовка записи…";
    bool ok=await Recorder.Prepare(text=>status.Text=text);
    if(!ok){
     Recorder.Minutes=0;
     RefreshRecord();
     status.Text=Recorder.Problem.Length>0?Recorder.Problem:status.Text;
     return;
    }
   }
   Recorder.Minutes=next;
   RefreshRecord();
   status.Text=next==0?"Фоновая запись выключена.":"Запись включена: последние "+next+" мин (кодек: "+Recorder.PipelineName+"). Начнётся при запуске Steam-игры.";
  }finally{busy=false;}
 }
 Task ToggleAutostart(){
  bool ok=SetAutostart(!AutostartOn());
  RefreshAutostart();
  status.Text=ok?"":"Не удалось изменить автозапуск.";
  return Task.CompletedTask;
 }
 void ResetPower(){
  if(armed!=null){
   armed.Label.Text=armed.BaseLabel;
   armed=null;
  }
 }
 Task Power(Entry entry,string flag){
  bool off=flag=="/s";
  if(armed==entry&&(DateTime.Now-armedAt).TotalSeconds<5){
   try{Process.Start(new ProcessStartInfo("shutdown",flag+" /t 0"){CreateNoWindow=true,UseShellExecute=false});}catch{}
   status.Text=off?"Выключение…":"Перезагрузка…";
   armed=null;
   return Task.CompletedTask;
  }
  ResetPower();
  armed=entry;
  armedAt=DateTime.Now;
  entry.Label.Text="Подтвердите: "+(off?"выключить ПК":"перезагрузить ПК");
  status.Text="Нажмите ещё раз в течение 5 секунд.";
  return Task.CompletedTask;
 }
 static bool GameRunning(){
  try{return Convert.ToInt64(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0))!=0;}catch{return true;}
 }
 async Task Install(){
  if(busy)return;
  busy=true;
  try{
   if(SelfUpdate.State!=SelfUpdate.Phase.Ready){
    status.Text="Проверка обновлений…";
    var message=await SelfUpdate.Run(true);
    if(SelfUpdate.State!=SelfUpdate.Phase.Ready){status.Text=message;return;}
   }
   if(GameRunning()){status.Text="Обновление "+SelfUpdate.Version+" загружено. Завершите игру, чтобы установить.";return;}
   status.Text="Применение обновления…";
   if(!SelfUpdate.InstallAndRestart())status.Text="Обновление не применено.";
  }catch(Exception ex){status.Text="Обновление не применено: "+ex.Message;}
  finally{busy=false;}
 }
}
