using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
namespace ConsoleLauncher;
public static class FocusGuard{
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
 [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr window);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder text,int max);
 [DllImport("user32.dll")] static extern bool AttachThreadInput(uint from,uint to,bool attach);
 [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 static MainWindow? window;
 static DateTime lastGrab=DateTime.MinValue;
 static object? Read(string name){
  try{return typeof(MainWindow).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)?.GetValue(window);}catch{return null;}
 }
 static bool ShellLike(IntPtr front){
  if(front==IntPtr.Zero)return true;
  var text=new StringBuilder(80);
  GetClassName(front,text,80);
  var name=text.ToString();
  if(name=="Shell_TrayWnd"||name=="Shell_SecondaryTrayWnd"||name=="Progman"||name=="WorkerW"||name=="NotifyIconOverflowWindow"||name=="TopLevelWindowForOverflowXamlIsland"||name=="XamlExplorerHostIslandWindow"||name=="ForegroundStaging")return true;
  if(name=="Windows.UI.Core.CoreWindow"){
   try{
    GetWindowThreadProcessId(front,out var id);
    using var process=Process.GetProcessById((int)id);
    var owner=process.ProcessName;
    return owner.Equals("StartMenuExperienceHost",StringComparison.OrdinalIgnoreCase)||owner.Equals("SearchHost",StringComparison.OrdinalIgnoreCase)||owner.Equals("SearchApp",StringComparison.OrdinalIgnoreCase)||owner.Equals("ShellExperienceHost",StringComparison.OrdinalIgnoreCase)||owner.Equals("ShellHost",StringComparison.OrdinalIgnoreCase);
   }catch{}
  }
  return false;
 }
 static bool Busy(){
  try{
   if(Read("graceUntil") is DateTime grace&&grace>DateTime.Now)return true;
   if(Read("watchId") is string watchId&&watchId.Length>0)return true;
   if(Read("watchDir") is string watchDir&&watchDir.Length>0)return true;
   if(Read("cloudBusy") is true)return true;
   if(Read("dialogId") is string dialog&&dialog.Length>0)return true;
   if(PadMouse.Active)return true;
   var raw=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0);
   if(raw is int running&&running!=0)return true;
  }catch{}
  return false;
 }
 static void Check(){
  try{
   var target=window;
   if(target==null)return;
   if(target.WindowState==WindowState.Minimized||Read("userMinimized") is true)return;
   var handle=new WindowInteropHelper(target).Handle;
   if(handle==IntPtr.Zero)return;
   var front=GetForegroundWindow();
   if(front==handle)return;
   if((DateTime.Now-lastGrab).TotalSeconds<3)return;
   if(!ShellLike(front)||Busy())return;
   lastGrab=DateTime.Now;
   keybd_event(0x87,0,0,UIntPtr.Zero);
   keybd_event(0x87,0,2,UIntPtr.Zero);
   uint frontThread=front==IntPtr.Zero?0:GetWindowThreadProcessId(front,out _);
   uint mine=GetCurrentThreadId();
   bool attached=frontThread!=0&&frontThread!=mine&&AttachThreadInput(mine,frontThread,true);
   BringWindowToTop(handle);
   SetForegroundWindow(handle);
   if(attached)AttachThreadInput(mine,frontThread,false);
   target.Activate();
  }catch{}
 }
 public static void Attach(MainWindow target){
  if(window!=null)return;
  window=target;
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  timer.Tick+=(_,_)=>Check();
  timer.Start();
  Gamepad.Pressed+=_=>Check();
  Check();
 }
}
