using System.Reflection;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
namespace ConsoleLauncher;
public static class PlayRefresh{
 static string last="",pending="";
 static readonly List<DateTime> due=new();
 static bool busy;
 public static void Attach(MainWindow window){
  try{if(window.Content is Grid shell)shell.Children.Add(new SaverDownload(window));}catch{}
  try{DownloadView.Attach(window);}catch{}
  try{StorePlay.Init();}catch{}
  try{StoreDetails.Attach(window);}catch{}
  try{BackMenu.Attach(window);}catch{}
  try{StoreWatch.Attach(window);}catch{}
  try{FocusGuard.Attach(window);}catch{}
  try{StoreRefresh.Attach(window);}catch{}
  var instance=BindingFlags.NonPublic|BindingFlags.Instance;
  var statics=BindingFlags.NonPublic|BindingFlags.Static;
  var type=typeof(MainWindow);
  var inDetails=type.GetField("inDetails",instance);
  var detailGame=type.GetField("detailGame",instance);
  var detailStats=type.GetField("detailStats",instance);
  var detailLast=type.GetField("detailLast",instance);
  var playTime=type.GetMethod("PlayTime",statics);
  var lastText=type.GetMethod("LastPlayedText",statics);
  if(inDetails==null||detailGame==null||detailStats==null||playTime==null)return;
  async Task Refresh(string id){
   if(inDetails.GetValue(window) is not true)return;
   if(detailGame.GetValue(window) is not Game game||game.Id!=id)return;
   var info=await Stats.Get(id);
   if(inDetails.GetValue(window) is not true)return;
   if(detailGame.GetValue(window) is not Game current||current.Id!=id)return;
   if(playTime.Invoke(null,new object?[]{info}) is string text&&detailStats.GetValue(window) is TextBlock block)block.Text=text;
   if(lastText!=null&&detailLast!=null&&current.LastPlayed>0&&lastText.Invoke(null,new object?[]{current.LastPlayed}) is string when&&detailLast.GetValue(window) is TextBlock lastBlock)lastBlock.Text=when;
  }
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.5)};
  timer.Tick+=async(_,_)=>{
   if(busy)return;
   busy=true;
   try{
    var raw=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0);
    string running=raw is int value&&value!=0?value.ToString():"";
    if(running.Length>0)last=running;
    else if(last.Length>0){
     pending=last;
     last="";
     due.Clear();
     foreach(var seconds in new[]{2,6,15,40,90})due.Add(DateTime.Now.AddSeconds(seconds));
    }
    if(pending.Length>0&&due.Count>0&&DateTime.Now>=due[0]){
     due.RemoveAt(0);
     await Refresh(pending);
     if(due.Count==0)pending="";
    }
   }catch{}
   finally{busy=false;}
  };
  timer.Start();
 }
}
