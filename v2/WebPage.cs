using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace ConsoleLauncher;
public sealed class WebPage:Grid{
 const string ImportPath="/my/games/?tab=all";
 const double Zoom=1.6;
 const string Script="""
(()=>{
 if(window.top!==window||window.__padInit)return;
 window.__padInit=true;
 let x=Math.round(innerWidth/2),y=Math.round(innerHeight/2);
 try{const s=sessionStorage.getItem('__padPos');if(s){const p=JSON.parse(s);x=Math.min(p[0],innerWidth-2);y=Math.min(p[1],innerHeight-2);}}catch(e){}
 const cursor=document.createElement('div');
 cursor.style.cssText='position:fixed;left:0;top:0;width:30px;height:30px;z-index:2147483647;pointer-events:none;will-change:transform;';
 cursor.innerHTML='<svg width="30" height="30" viewBox="0 0 30 30"><path d="M4 2 L4 23 L9.5 18 L13.5 27 L17.5 25 L13.5 16 L21 16 Z" fill="#fff" stroke="#000" stroke-width="2" stroke-linejoin="round"/></svg>';
 const bar=document.createElement('div');
 bar.style.cssText='position:fixed;left:0;right:0;bottom:0;height:46px;background:rgba(0,0,0,.82);color:#fff;font:600 17px Segoe UI,sans-serif;display:flex;align-items:center;padding:0 32px;z-index:2147483646;pointer-events:none;';
 const place=()=>{cursor.style.transform='translate('+x+'px,'+y+'px)';try{sessionStorage.setItem('__padPos',JSON.stringify([x,y]));}catch(e){}};
 const attach=()=>{if(document.body){document.body.appendChild(bar);document.body.appendChild(cursor);place();}else requestAnimationFrame(attach);};
 attach();
 window.__setHint=t=>{bar.textContent=t;};
 const clamp=(v,max)=>Math.min(Math.max(0,v),max);
 const target=()=>document.elementFromPoint(x,y);
 const fire=(el,type)=>el.dispatchEvent(new MouseEvent(type,{bubbles:true,cancelable:true,view:window,clientX:x,clientY:y}));
 const hover=()=>{const el=target();if(el){fire(el,'mousemove');fire(el,'mouseover');}};
 const sel='a[href],button,input,select,textarea,summary,label,[role=button],[role=link],[onclick],[tabindex]:not([tabindex="-1"])';
 window.__pad={
  nav(dx,dy,step){
   let best=null,score=1e12;
   for(const el of document.querySelectorAll(sel)){
    const r=el.getBoundingClientRect();
    if(r.width<10||r.height<10||r.bottom<0||r.top>innerHeight||r.right<0||r.left>innerWidth)continue;
    const cx=r.left+r.width/2,cy=r.top+r.height/2;
    const vx=cx-x,vy=cy-y;
    const along=vx*dx+vy*dy;
    if(along<14)continue;
    const across=Math.abs(vx*dy-vy*dx);
    if(across>along*2.2+40)continue;
    const s=along+across*2.5;
    if(s<score){score=s;best=[cx,cy];}
   }
   if(best){x=Math.round(best[0]);y=Math.round(best[1]);}
   else{
    x=clamp(x+dx*step,innerWidth-2);
    y=clamp(y+dy*step,innerHeight-2);
    if(dy!==0)scrollBy(0,dy*step);
   }
   place();
   hover();
  },
  click(){
   const el=target();
   if(!el)return;
   fire(el,'mousedown');
   fire(el,'mouseup');
   if(el.focus)el.focus();
   el.click();
  },
  scroll(dy){scrollBy({top:dy,behavior:'smooth'});}
 };
 window.addEventListener('keydown',e=>{if(e.key==='Escape'&&window.chrome&&window.chrome.webview)window.chrome.webview.postMessage('close');});
})();
""";
 const string ImportScript="""
(async()=>{
 if(window.__importRun)return;
 window.__importRun=true;
 let cfg=document.querySelector('#gameslist_config');
 for(let i=0;i<24&&!cfg;i++){await new Promise(r=>setTimeout(r,300));cfg=document.querySelector('#gameslist_config');}
 if(cfg){
  try{
   const data=JSON.parse(cfg.getAttribute('data-profile-gameslist'));
   const games=(data.rgGames||[]).map(g=>({appid:g.appid,name:g.name}));
   if(games.length){chrome.webview.postMessage('J:'+JSON.stringify(games));return;}
  }catch(e){}
 }
 try{
  const text=await (await fetch(location.pathname+'?tab=all&xml=1',{credentials:'include'})).text();
  if(text.indexOf('<gamesList')>=0){chrome.webview.postMessage('G:'+text);return;}
 }catch(e){}
 window.__importRun=false;
 chrome.webview.postMessage('N:');
})();
""";
 WebView2? view;
 bool ready,importing;
 int streak,lastCode,attempt;
 DateTime lastAt=DateTime.MinValue;
 readonly TextBlock note=new(){Text="Загрузка страницы…",FontSize=32,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
 public bool IsOpen{get;private set;}
 public event Action? Closed;
 public event Action<string>? Failed;
 public event Action<int>? Imported;
 public event Action? SignedOut;
 public WebPage(){
  Background=Brushes.Black;
  Visibility=Visibility.Collapsed;
  Children.Add(note);
  Accounts.SteamRequested+=()=>Dispatcher.BeginInvoke(new Action(SignIn));
  Accounts.SteamSignOutRequested+=()=>Dispatcher.BeginInvoke(new Action(SignOut));
 }
 static string Hint()=>"Крестовина — переход по элементам   ·   "+Controller.Label("A")+" — клик   ·   "+Controller.Label("LB/RB")+" — прокрутка   ·   "+Controller.Label("B")+" — назад   ·   "+Controller.Label("Y")+" — закрыть";
 static void AddCookie(CoreWebView2 core,string name,string value){
  try{
   var cookie=core.CookieManager.CreateCookie(name,value,"store.steampowered.com","/");
   cookie.Expires=DateTime.Now.AddYears(1);
   core.CookieManager.AddOrUpdateCookie(cookie);
  }catch{}
 }
 static void AgeCookies(CoreWebView2 core){
  AddCookie(core,"birthtime","631152001");
  AddCookie(core,"lastagecheckage","1-0-1990");
  AddCookie(core,"wants_mature_content","1");
 }
 static string? NextUrl(int step){
  if(step==1){
   var id=OwnedGames.LocalId();
   return id!=null?"https://steamcommunity.com/profiles/"+id+"/games/?tab=all":NextUrl(2);
  }
  if(step==2)return "https://steamcommunity.com/login/home/?goto="+Uri.EscapeDataString(ImportPath);
  return null;
 }
 public void SignIn(){
  if(IsOpen)return;
  importing=true;
  attempt=0;
  Open("https://steamcommunity.com"+ImportPath);
 }
 async void SignOut(){
  if(IsOpen)return;
  var was=Visibility;
  Visibility=Visibility.Visible;
  note.Visibility=Visibility.Collapsed;
  try{
   await Setup();
   view!.CoreWebView2.CookieManager.DeleteAllCookies();
   AgeCookies(view.CoreWebView2);
  }catch{}
  Visibility=was;
  Accounts.ClearSteam();
  SignedOut?.Invoke();
 }
 void Navigated(CoreWebView2 core){
  note.Visibility=Visibility.Collapsed;
  if(view!=null&&Math.Abs(view.ZoomFactor-Zoom)>0.01)view.ZoomFactor=Zoom;
  _=core.ExecuteScriptAsync("window.__setHint&&window.__setHint("+JsonSerializer.Serialize(Hint())+")");
  if(!importing)return;
  if(!Uri.TryCreate(core.Source,UriKind.Absolute,out var uri))return;
  if(uri.Host!="steamcommunity.com"||!uri.AbsolutePath.Contains("/games"))return;
  _=core.ExecuteScriptAsync(ImportScript);
 }
 void FinishCount(int count){
  importing=false;
  Close();
  if(count>0)Accounts.MarkSteam(count);
  Imported?.Invoke(count);
 }
 void Completed(CoreWebView2 core,bool success){
  if(!success&&importing){
   var next=NextUrl(++attempt);
   if(next!=null){
    core.Navigate(next);
    return;
   }
   note.Text="Не удалось открыть страницу входа в Steam";
   note.Visibility=Visibility.Visible;
   return;
  }
  Navigated(core);
 }
 void OnMessage(string text){
  if(text=="close")Close();
  else if(text.StartsWith("J:")&&importing)FinishCount(OwnedGames.ImportJson(text.Substring(2)));
  else if(text.StartsWith("G:")&&importing&&text.Contains("<gamesList"))FinishCount(OwnedGames.ImportXml(text.Substring(2)));
  else if(text=="N:"&&importing)FinishCount(0);
 }
 async Task Setup(){
  if(view==null){
   view=new WebView2{CreationProperties=new CoreWebView2CreationProperties{UserDataFolder=Path.Combine(Library.Root,"webview")}};
   Children.Add(view);
  }
  if(ready)return;
  await view.EnsureCoreWebView2Async();
  var core=view.CoreWebView2;
  core.Settings.AreDevToolsEnabled=false;
  core.Settings.AreDefaultContextMenusEnabled=false;
  core.Settings.IsStatusBarEnabled=false;
  core.Settings.IsZoomControlEnabled=false;
  core.NewWindowRequested+=(_,e)=>{e.Handled=true;core.Navigate(e.Uri);};
  core.WebMessageReceived+=(_,e)=>OnMessage(e.TryGetWebMessageAsString());
  core.NavigationCompleted+=(_,e)=>Completed(core,e.IsSuccess);
  await core.AddScriptToExecuteOnDocumentCreatedAsync(Script);
  AgeCookies(core);
  view.ZoomFactor=Zoom;
  ready=true;
 }
 public async void Open(string url){
  if(IsOpen)return;
  IsOpen=true;
  Visibility=Visibility.Visible;
  note.Text="Загрузка страницы…";
  note.Visibility=Visibility.Visible;
  try{
   await Setup();
   if(!IsOpen)return;
   view!.CoreWebView2.Navigate(url);
  }catch(Exception ex){
   Close();
   Failed?.Invoke(ex.Message);
  }
 }
 public void Close(){
  if(!IsOpen)return;
  IsOpen=false;
  importing=false;
  Visibility=Visibility.Collapsed;
  try{view?.CoreWebView2?.Navigate("about:blank");}catch{}
  Closed?.Invoke();
 }
 void Run(string script){
  if(view?.CoreWebView2!=null)_=view.CoreWebView2.ExecuteScriptAsync(script);
 }
 public void Press(int code){
  if(view?.CoreWebView2==null){
   if(code==1||code==3||code==6)Close();
   return;
  }
  var now=DateTime.Now;
  if(code>=11&&code<=14){
   streak=code==lastCode&&(now-lastAt).TotalMilliseconds<400?streak+1:0;
   lastCode=code;
   lastAt=now;
  }
  int step=Math.Min(90+streak*40,420);
  switch(code){
   case 11:Run("window.__pad&&window.__pad.nav(0,-1,"+step+")");break;
   case 12:Run("window.__pad&&window.__pad.nav(0,1,"+step+")");break;
   case 13:Run("window.__pad&&window.__pad.nav(-1,0,"+step+")");break;
   case 14:Run("window.__pad&&window.__pad.nav(1,0,"+step+")");break;
   case 0:Run("window.__pad&&window.__pad.click()");break;
   case 9:Run("window.__pad&&window.__pad.scroll(-700)");break;
   case 10:Run("window.__pad&&window.__pad.scroll(700)");break;
   case 1:
    if(view.CoreWebView2.CanGoBack)view.CoreWebView2.GoBack();
    else Close();
    break;
   case 3:
   case 6:
    Close();
    break;
  }
 }
}
