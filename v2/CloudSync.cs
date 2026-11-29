using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;
namespace ConsoleLauncher;
public static class CloudSync{
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
 [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);
 static IntPtr SteamWindow(){
  try{
   var window=GetForegroundWindow();
   GetWindowThreadProcessId(window,out var pid);
   if(pid==0||pid==Environment.ProcessId)return IntPtr.Zero;
   using var process=Process.GetProcessById((int)pid);
   return process.ProcessName.StartsWith("steam",StringComparison.OrdinalIgnoreCase)?window:IntPtr.Zero;
  }catch{return IntPtr.Zero;}
 }
 static long RunningApp(){
  try{return Convert.ToInt64(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0));}catch{return 0;}
 }
 static void Key(byte key,bool up)=>keybd_event(key,0,up?2u:0u,UIntPtr.Zero);
 static void Enter(){
  Key(0x0D,false);
  Key(0x0D,true);
 }
 public static async Task<bool> ConfirmDialog(){
  var window=IntPtr.Zero;
  for(int i=0;i<24&&window==IntPtr.Zero;i++){
   await Task.Delay(400);
   window=SteamWindow();
  }
  if(window==IntPtr.Zero)return false;
  await Task.Delay(1500);
  if(SteamWindow()==IntPtr.Zero)return false;
  Enter();
  return true;
 }
 public static async Task<bool> ConfirmLaunch(){
  for(int i=0;i<30;i++){
   await Task.Delay(400);
   if(RunningApp()!=0)return false;
   if(SteamWindow()==IntPtr.Zero)continue;
   await Task.Delay(1500);
   if(RunningApp()!=0)return false;
   if(SteamWindow()==IntPtr.Zero)continue;
   Enter();
   return true;
  }
  return false;
 }
 public static async Task<bool> ConfirmInstall(string id){
  if(SteamUninstall.ManifestExists(id))return true;
  int presses=0;
  for(int i=0;i<80&&presses<4;i++){
   await Task.Delay(500);
   if(SteamUninstall.ManifestExists(id))return true;
   if(SteamWindow()==IntPtr.Zero)continue;
   await Task.Delay(1500);
   if(SteamUninstall.ManifestExists(id))return true;
   if(SteamWindow()==IntPtr.Zero)continue;
   Enter();
   presses++;
   await Task.Delay(1500);
  }
  return SteamUninstall.ManifestExists(id);
 }
 public static async Task<bool> Force(string id){
  try{Clipboard.SetText("cloud_sync_up "+id);}catch{return false;}
  try{Process.Start(new ProcessStartInfo("steam://open/console"){UseShellExecute=true});}catch{return false;}
  var window=IntPtr.Zero;
  for(int i=0;i<16&&window==IntPtr.Zero;i++){
   await Task.Delay(500);
   window=SteamWindow();
  }
  if(window==IntPtr.Zero)return false;
  await Task.Delay(1000);
  if(SteamWindow()==IntPtr.Zero)return false;
  Key(0x11,false);
  Key(0x56,false);
  Key(0x56,true);
  Key(0x11,true);
  await Task.Delay(250);
  Enter();
  await Task.Delay(1500);
  ShowWindow(window,6);
  return true;
 }
}
