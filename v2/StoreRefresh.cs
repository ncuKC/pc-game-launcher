using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;
namespace ConsoleLauncher;
public static class StoreRefresh{
 const string EpicUrl="https://www.epicgames.com/id/login?redirectUrl=https%3A%2F%2Fwww.epicgames.com%2Fid%2Fapi%2Fredirect%3FclientId%3D34a02cf8f4414e29b15921876da36f9a%26responseType%3Dcode";
 const string GogUrl="https://www.gog.com/account";
 const string EpicScript="""
(()=>{
 try{
  const t=document.body?document.body.innerText:'';
  if(t&&t.indexOf('authorizationCode')>=0)chrome.webview.postMessage('E:'+t);
 }catch(e){}
})();
""";
 const string GogScript="""
(async()=>{
 if(window.__gogRun)return;
 window.__gogRun=true;
 try{
  const all=[];
  let page=1,pages=1;
  do{
   const r=await fetch('/account/getFilteredProducts?hiddenFlag=0&mediaType=1&page='+page+'&sortBy=title',{credentials:'include',headers:{'Accept':'application/json'}});
   if(!r.ok){window.__gogRun=false;return;}
   const j=await r.json();
   pages=j.totalPages||1;
   for(const p of (j.products||[]))all.push({id:p.id,title:p.title});
   page++;
  }while(page<=pages&&page<=80);
  chrome.webview.postMessage('G:'+JSON.stringify(all));
 }catch(e){window.__gogRun=false;}
})();
""";
 static MainWindow? window;
 static MethodInfo? refresh;
 static bool busy;
 static DateTime deactivated=DateTime.MinValue,nextEpic=DateTime.MinValue,nextGog=DateTime.MinValue,dbSeen=DateTime.MinValue;
 static string Db=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"GOG.com","Galaxy","storage","galaxy-2.0.db");
 static void Log(string text){
  try{
   Directory.CreateDirectory(Library.Root);
   var file=Path.Combine(Library.Root,"stores.log");
   if(File.Exists(file)&&new FileInfo(file).Length>100000)File.Delete(file);
   File.AppendAllText(file,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  фон: "+text+"\n");
  }catch{}
 }
 static bool GameRunning(){
  try{
   var raw=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0);
   return raw is int value&&value!=0;
  }catch{return false;}
 }
 static bool Idle()=>!busy&&!GameRunning()&&!PadMouse.Active;
 static HashSet<string> Ids()=>StoreAccounts.Get().Select(item=>item.Id).ToHashSet();
 static async Task<string?> Fetch(string url,string script,string marker,string host,string path){
  var root=window?.Content as Grid;
  if(root==null)return null;
  var view=new WebView2{
   CreationProperties=new CoreWebView2CreationProperties{UserDataFolder=Path.Combine(Library.Root,"webview")},
   Width=2,Height=2,
   HorizontalAlignment=HorizontalAlignment.Left,
   VerticalAlignment=VerticalAlignment.Bottom,
   IsHitTestVisible=false,
   DefaultBackgroundColor=System.Drawing.Color.Black
  };
  var done=new TaskCompletionSource<string?>();
  try{
   root.Children.Insert(0,view);
   await view.EnsureCoreWebView2Async();
   var core=view.CoreWebView2;
   core.IsMuted=true;
   core.NewWindowRequested+=(_,e)=>e.Handled=true;
   try{core.LaunchingExternalUriScheme+=(_,e)=>e.Cancel=true;}catch{}
   core.WebMessageReceived+=(_,e)=>{
    var text=e.TryGetWebMessageAsString();
    if(text!=null&&text.StartsWith(marker))done.TrySetResult(text.Substring(marker.Length));
   };
   core.NavigationCompleted+=(_,_)=>{
    try{
     if(Uri.TryCreate(core.Source,UriKind.Absolute,out var uri)&&uri.Host==host&&uri.AbsolutePath.StartsWith(path))_=core.ExecuteScriptAsync(script);
    }catch{}
   };
   core.Navigate(url);
   var first=await Task.WhenAny(done.Task,Task.Delay(30000));
   return first==done.Task?done.Task.Result:null;
  }catch(Exception ex){
   Log("браузер: "+ex.GetType().Name+": "+ex.Message);
   return null;
  }finally{
   try{root.Children.Remove(view);view.Dispose();}catch{}
  }
 }
 static async Task Sync(bool epic,bool gog){
  if(busy)return;
  busy=true;
  try{
   var before=Ids();
   if(epic){
    var text=await Fetch(EpicUrl,EpicScript,"E:","www.epicgames.com","/id/api/redirect");
    if(text==null){
     Log("Epic: обновить не вышло (возможно, нужен новый вход)");
     nextEpic=DateTime.Now.AddMinutes(20);
    }else{
     var (count,note)=await StoreAccounts.ImportEpic(text);
     Log("Epic: библиотека обновлена, игр: "+count+" ("+note+")");
     if(count>0){try{Accounts.MarkEpic(count);}catch{}}
     nextEpic=DateTime.Now.AddMinutes(3);
    }
   }
   if(gog){
    var text=await Fetch(GogUrl,GogScript,"G:","www.gog.com","/");
    if(text==null){
     Log("GOG: обновить не вышло (возможно, нужен новый вход)");
     nextGog=DateTime.Now.AddMinutes(20);
    }else{
     int count=StoreAccounts.ImportGog(text);
     Log("GOG: библиотека обновлена, игр: "+count);
     if(count>0){try{Accounts.MarkGog(count);}catch{}}
     nextGog=DateTime.Now.AddMinutes(3);
    }
   }
   if(!Ids().SetEquals(before)&&window!=null)refresh?.Invoke(window,null);
  }catch(Exception ex){Log("ошибка: "+ex.GetType().Name+": "+ex.Message);}
  finally{busy=false;}
 }
 static void OnActivated(){
  try{
   if((DateTime.Now-deactivated).TotalSeconds<10||!Idle())return;
   var owned=StoreAccounts.Get();
   bool epic=DateTime.Now>=nextEpic&&owned.Any(item=>item.Store=="Epic Games");
   bool gog=DateTime.Now>=nextGog&&owned.Any(item=>item.Store=="GOG");
   if(epic||gog)_=Sync(epic,gog);
  }catch{}
 }
 static void DbTick(){
  try{
   var file=Db;
   if(!File.Exists(file))return;
   var stamp=File.GetLastWriteTime(file);
   var wal=file+"-wal";
   if(File.Exists(wal)){
    var other=File.GetLastWriteTime(wal);
    if(other>stamp)stamp=other;
   }
   if(dbSeen==DateTime.MinValue){dbSeen=stamp;return;}
   if(stamp<=dbSeen)return;
   if(DateTime.Now<nextGog||!Idle()||!StoreAccounts.Get().Any(item=>item.Store=="GOG"))return;
   dbSeen=stamp;
   _=Sync(false,true);
  }catch{}
 }
 public static void Attach(MainWindow target){
  if(window!=null)return;
  window=target;
  refresh=typeof(MainWindow).GetMethod("RefreshGames",BindingFlags.NonPublic|BindingFlags.Instance,null,Type.EmptyTypes,null);
  deactivated=DateTime.Now;
  target.Deactivated+=(_,_)=>deactivated=DateTime.Now;
  target.Activated+=(_,_)=>OnActivated();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
  timer.Tick+=(_,_)=>DbTick();
  timer.Start();
 }
}
