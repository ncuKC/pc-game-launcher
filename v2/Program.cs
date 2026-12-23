using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
namespace ConsoleLauncher;
public static class Program{
 public static bool Crashed;
 static MainWindow? mainWindow;
 static DateTime escAt=DateTime.MinValue,escDownAt=DateTime.MinValue,confirmUntil=DateTime.MinValue;
 static bool escPress,holdDone,pendingClose,allowClose;
 static string Flag=>Path.Combine(Library.Root,"clean_exit.flag");
 static string RestartLog=>Path.Combine(Library.Root,"restarts.log");
 static string CrashLog=>Path.Combine(Library.Root,"crash.log");
 static string ExitLog=>Path.Combine(Library.Root,"exit.log");
 public static void MarkClean(){
  try{
   Directory.CreateDirectory(Library.Root);
   File.WriteAllText(Flag,DateTime.Now.ToString("O",CultureInfo.InvariantCulture));
  }catch{}
 }
 public static void ClearClean(){
  try{if(File.Exists(Flag))File.Delete(Flag);}catch{}
 }
 static void LogCrash(object? error){
  try{
   Directory.CreateDirectory(Library.Root);
   File.AppendAllText(CrashLog,DateTime.Now.ToString("O",CultureInfo.InvariantCulture)+"  "+error+Environment.NewLine+Environment.NewLine);
  }catch{}
 }
 static void LogExit(string text){
  try{
   Directory.CreateDirectory(Library.Root);
   if(File.Exists(ExitLog)&&new FileInfo(ExitLog).Length>100000)File.Delete(ExitLog);
   File.AppendAllText(ExitLog,DateTime.Now.ToString("O",CultureInfo.InvariantCulture)+"  "+text+Environment.NewLine);
  }catch{}
 }
 static void RemoveAutostart(){
  try{
   using var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true);
   if(key==null)return;
   key.DeleteValue("PCGameLauncher",false);
   key.DeleteValue("SteamConsoleLauncher",false);
  }catch{}
 }
 static void StartWatcher(){
  try{
   var exe=Environment.ProcessPath;
   if(string.IsNullOrEmpty(exe))return;
   Process.Start(new ProcessStartInfo(exe,"--watch "+Environment.ProcessId){UseShellExecute=false,CreateNoWindow=true});
  }catch{}
 }
 static bool RestartAllowed(){
  try{
   var now=DateTime.Now;
   var recent=new List<DateTime>();
   if(File.Exists(RestartLog)){
    foreach(var line in File.ReadAllLines(RestartLog)){
     if(DateTime.TryParse(line,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out var when)&&(now-when).TotalMinutes<3)recent.Add(when);
    }
   }
   if(recent.Count>=3)return false;
   recent.Add(now);
   Directory.CreateDirectory(Library.Root);
   File.WriteAllLines(RestartLog,recent.Select(item=>item.ToString("O",CultureInfo.InvariantCulture)));
   return true;
  }catch{return true;}
 }
 static void Watch(string[] args){
  int index=Array.IndexOf(args,"--watch");
  if(index<0||index+1>=args.Length||!int.TryParse(args[index+1],out var pid))return;
  try{
   using var process=Process.GetProcessById(pid);
   process.WaitForExit();
   LogExit("наблюдатель: процесс "+pid+" завершился, код "+process.ExitCode);
  }catch{}
  Thread.Sleep(1500);
  if(File.Exists(Flag)){
   LogExit("наблюдатель: закрытие было нормальным");
   ClearClean();
   return;
  }
  LogExit("наблюдатель: закрытие аварийное, пробую перезапустить");
  if(!RestartAllowed())return;
  try{
   var exe=Environment.ProcessPath;
   if(!string.IsNullOrEmpty(exe))Process.Start(new ProcessStartInfo(exe,"--crashed"){UseShellExecute=false});
  }catch{}
 }
 static void HookGrace(MainWindow window){
  try{
   var field=typeof(MainWindow).GetField("graceUntil",BindingFlags.NonPublic|BindingFlags.Instance);
   if(field==null)return;
   CloudSync.Extend=seconds=>window.Dispatcher.BeginInvoke(new Action(()=>{
    try{
     var target=DateTime.Now.AddSeconds(seconds);
     if(field.GetValue(window) is DateTime current&&target>current)field.SetValue(window,target);
    }catch{}
   }));
   CloudSync.Release=()=>window.Dispatcher.BeginInvoke(new Action(()=>{
    try{field.SetValue(window,DateTime.MinValue);}catch{}
   }));
  }catch{}
 }
 static void ShowCloseHint(MainWindow window){
  try{
   var instance=BindingFlags.NonPublic|BindingFlags.Instance;
   var type=typeof(MainWindow);
   if(type.GetField("syncText",instance)?.GetValue(window) is TextBlock text&&type.GetField("syncToast",instance)?.GetValue(window) is Border toast){
    text.Text="Esc ещё раз — закрыть лаунчер. Удерживайте Esc — свернуть.";
    toast.Visibility=Visibility.Visible;
    type.GetField("noteUntil",instance)?.SetValue(window,DateTime.Now.AddSeconds(3));
   }
  }catch{}
 }
 static void MinimizeLauncher(){
  try{
   var window=mainWindow;
   if(window==null)return;
   var method=typeof(MainWindow).GetMethod("MinimizeLauncher",BindingFlags.NonPublic|BindingFlags.Instance,null,Type.EmptyTypes,null);
   if(method!=null)method.Invoke(window,null);
   else window.WindowState=WindowState.Minimized;
   LogExit("свернут удержанием Esc");
  }catch{}
 }
 [STAThread]
 public static void Main(string[] args){
  Velopack.VelopackApp.Build().OnBeforeUninstallFastCallback(_=>RemoveAutostart()).SetAutoApplyOnStartup(false).Run();
  if(args.Contains("--watch")){
   Watch(args);
   return;
  }
  Crashed=args.Contains("--crashed");
  ClearClean();
  StartWatcher();
  LogExit("запуск, процесс "+Environment.ProcessId+(Crashed?" (после сбоя)":"")+", данные: "+Library.Root);
  AppDomain.CurrentDomain.UnhandledException+=(_,e)=>{
   LogCrash(e.ExceptionObject);
   LogExit("необработанная ошибка (см. crash.log)");
   Recorder.Shutdown();
   Environment.Exit(1);
  };
  AppDomain.CurrentDomain.ProcessExit+=(_,_)=>LogExit("процесс завершается "+Environment.ProcessId);
  EventManager.RegisterClassHandler(typeof(MainWindow),Keyboard.PreviewKeyDownEvent,new KeyEventHandler((_,e)=>{
   if(e.Key!=Key.Escape)return;
   var now=DateTime.Now;
   if(!e.IsRepeat){
    escAt=now;
    escDownAt=now;
    escPress=false;
    holdDone=false;
    return;
   }
   e.Handled=true;
   if(escPress&&!holdDone&&(now-escDownAt).TotalMilliseconds>=700){
    holdDone=true;
    pendingClose=false;
    confirmUntil=DateTime.MinValue;
    MinimizeLauncher();
   }
  }));
  EventManager.RegisterClassHandler(typeof(MainWindow),Keyboard.PreviewKeyUpEvent,new KeyEventHandler((_,e)=>{
   if(e.Key!=Key.Escape)return;
   bool close=pendingClose&&!holdDone;
   pendingClose=false;
   escPress=false;
   if(!close)return;
   allowClose=true;
   mainWindow?.Dispatcher.BeginInvoke(new Action(()=>mainWindow?.Close()));
  }));
  var app=new Application();
  app.DispatcherUnhandledException+=(_,e)=>{
   LogCrash(e.Exception);
   LogExit("ошибка в интерфейсе (см. crash.log)");
   e.Handled=true;
   Recorder.Shutdown();
   Environment.Exit(1);
  };
  var window=new MainWindow();
  mainWindow=window;
  window.Closing+=(_,e)=>{
   if(allowClose){
    LogExit("окно закрывается: подтверждено вторым Esc");
    return;
   }
   var now=DateTime.Now;
   if((now-escAt).TotalMilliseconds<500&&!holdDone){
    e.Cancel=true;
    escPress=true;
    if(now<=confirmUntil){
     pendingClose=true;
     LogExit("второе нажатие Esc: жду отпускания");
    }else{
     confirmUntil=now.AddSeconds(3);
     ShowCloseHint(window);
     LogExit("первое нажатие Esc: жду повторного");
    }
    return;
   }
   var trace=Environment.StackTrace;
   LogExit("окно закрывается. Трассировка: "+trace.Substring(0,Math.Min(1800,trace.Length)).Replace("\r","").Replace("\n"," | "));
  };
  window.Closed+=(_,_)=>{Recorder.Shutdown();try{Remote.Stop();}catch{}MarkClean();};
  window.Loaded+=(_,_)=>{
   try{
    if(window.Content is Grid shell){
     shell.Children.Add(new ClipEditor());
     shell.Children.Add(new RemoteQr());
     shell.Children.Add(new LaunchAnim());
    }
   }catch{}
   try{NewsStyle.Attach(window);}catch{}
   HookGrace(window);
   try{PlayRefresh.Attach(window);}catch{}
   try{Recorder.Init();}catch{}
   try{Remote.Init();}catch{}
   try{BrowserPad.Init();}catch{}
   if(!Crashed)return;
   try{new RestartNotice().Show();}catch{}
  };
  SelfUpdate.Attach(window);
  app.Run(window);
 }
}
