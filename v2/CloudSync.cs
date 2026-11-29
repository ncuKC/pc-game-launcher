using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
namespace ConsoleLauncher;
public static class CloudSync{
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
 [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 static bool SteamInFront(){
  try{
   GetWindowThreadProcessId(GetForegroundWindow(),out var pid);
   if(pid==0||pid==Environment.ProcessId)return false;
   using var process=Process.GetProcessById((int)pid);
   return process.ProcessName.StartsWith("steam",StringComparison.OrdinalIgnoreCase);
  }catch{return false;}
 }
 static void Key(byte key,bool up)=>keybd_event(key,0,up?2u:0u,UIntPtr.Zero);
 public static async Task<bool> Force(string id){
  try{Clipboard.SetText("cloud_sync_up "+id);}catch{return false;}
  try{Process.Start(new ProcessStartInfo("steam://open/console"){UseShellExecute=true});}catch{return false;}
  bool front=false;
  for(int i=0;i<16&&!front;i++){
   await Task.Delay(500);
   front=SteamInFront();
  }
  if(!front)return false;
  await Task.Delay(1000);
  if(!SteamInFront())return false;
  Key(0x11,false);
  Key(0x56,false);
  Key(0x56,true);
  Key(0x11,true);
  await Task.Delay(250);
  Key(0x0D,false);
  Key(0x0D,true);
  return true;
 }
}
