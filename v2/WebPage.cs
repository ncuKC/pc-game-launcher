using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace ConsoleLauncher;
public sealed class WebPage:Grid{
 [StructLayout(LayoutKind.Sequential)]
 struct XState{public uint Packet;public ushort Buttons;public byte Left;public byte Right;public short LX;public short LY;public short RX;public short RY;}
 [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")]
 static extern uint XInputGetState(uint index,out XState state);
 const string ImportPath="/my/games/?tab=all";
 const string ApiHost="https://api.steampowered.com/";
 const string StoreLogin="https://login.steampowered.com/jwt/refresh?redir="+"https%3A%2F%2Fstore.steampowered.com%2F";
 const string EpicLogin="https://www.epicgames.com/id/login?redirectUrl="+"https%3A%2F%2Fwww.epicgames.com%2Fid%2Fapi%2Fredirect%3FclientId%3D34a02cf8f4414e29b15921876da36f9a%26responseType%3Dcode";
 const string GogStart="https://www.gog.com/account";
 const double Zoom=1.6;
 const double CursorSpeed=1000;
 const double ScrollSpeed=1400;
 static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
 const string Script="""
(()=>{
 const addStyle=()=>{
  const root=document.head||document.documentElement;
  if(!root){setTimeout(addStyle,5);return;}
  const st=document.createElement('style');
  st.textContent='*,*::before,*::after{cursor:none!important}';
  root.appendChild(st);
 };
 addStyle();
 if(window.top!==window||window.__padInit)return;
 window.__padInit=true;
 let x=Math.round(innerWidth/2),y=Math.round(innerHeight/2),hot=false;
 const sel='a[href],button,input,select,textarea,summary,label,[role=button],[role=link],[onclick],[tabindex]:not([tabindex="-1"])';
 const cursor=document.createElement('div');
 cursor.style.cssText='position:fixed;left:0;top:0;width:30px;height:30px;z-index:2147483647;pointer-events:none;will-change:transform;';
 cursor.innerHTML='<svg width="30" height="30" viewBox="0 0 30 30"><path d="M4 2 L4 23 L9.5 18 L13.5 27 L17.5 25 L13.5 16 L21 16 Z" fill="#fff" stroke="#000" stroke-width="2" stroke-linejoin="round"/></svg>';
 const ring=document.createElement('div');
 ring.style.cssText='position:fixed;display:none;border:3px solid #66C0F4;border-radius:8px;box-shadow:0 0 16px #66C0F4;pointer-events:none;z-index:2147483645;box-sizing:border-box;';
 const place=()=>{cursor.style.transform='translate('+(x-4)+'px,'+(y-2)+'px)';};
 const attach=()=>{if(document.body){document.body.appendChild(ring);document.body.appendChild(cursor);place();}else setTimeout(attach,10);};
 attach();
 const hit=el=>(el&&el.closest)?el.closest(sel):null;
 const mark=el=>{
  if(el){
   const r=el.getBoundingClientRect();
   ring.style.display='block';
   ring.style.left=(r.left-3)+'px';
   ring.style.top=(r.top-3)+'px';
   ring.style.width=(r.width+6)+'px';
   ring.style.height=(r.height+6)+'px';
  }else ring.style.display='none';
  const h=!!el;
  if(h!==hot){hot=h;try{chrome.webview.postMessage(h?'H:1':'H:0');}catch(e){}}
 };
 addEventListener('mousemove',e=>{x=e.clientX;y=e.clientY;place();mark(hit(e.target));},true);
 addEventListener('scroll',()=>mark(hit(document.elementFromPoint(x,y))),true);
 window.__pad={
  nav(dx,dy,px,py){
   let best=null,score=1e12;
   for(const el of document.querySelectorAll(sel)){
    const r=el.getBoundingClientRect();
    if(r.width<10||r.height<10||r.bottom<0||r.top>innerHeight||r.right<0||r.left>innerWidth)continue;
    const cx=r.left+r.width/2,cy=r.top+r.height/2;
    const ex=cx-px,ey=cy-py;
    const along=ex*dx+ey*dy;
    if(along<14)continue;
    const across=Math.abs(ex*dy-ey*dx);
    if(across>along*2.2+40)continue;
    const s=along+across*2.5;
    if(s<score){score=s;best=[Math.round(cx),Math.round(cy)];}
   }
   return best;
  }
 };
 window.__importSsr=()=>{
  try{
   const q=JSON.parse(window.SSR.renderContext.queryData).queries||[];
   const f=q.find(x=>x&&x.queryKey&&x.queryKey[0]==='OwnedGames');
   const d=f&&f.state&&f.state.data;
   const l=Array.isArray(d)?d:(d&&d.games)||(d&&d.rgGames)||null;
   if(l&&l.length)return l;
  }catch(e){}
  return null;
 };
 window.__ssrWhy=()=>{
  try{
   const q=JSON.parse(window.SSR.renderContext.queryData).queries||[];
   return 'ssr='+q.map(x=>x&&x.queryKey?String(x.queryKey[0]):'?').join(',');
  }catch(e){return 'ssr=none';}
 };
 window.__importToken=async()=>{
  let why='';
  try{
   const r=await fetch('/chat/clientjstoken',{credentials:'include'});
   const j=await r.json();
   why='ct='+r.status+' li='+(j.logged_in?1:0)+' tk='+(j.token?1:0);
   if(j.token){chrome.webview.postMessage('T:'+JSON.stringify({token:j.token,steamid:j.steamid||''}));return true;}
  }catch(e){why='cterr';}
  return why;
 };
 window.__importScan=async(why)=>{
  const pick=root=>{
   for(const el of root.querySelectorAll('*')){
    for(const a of el.attributes){
     if(a.value.length>2000&&a.value.indexOf('appid')>=0){
      try{
       const d=JSON.parse(a.value.replace(/[\x00-\x1f]/g,' '));
       const l=Array.isArray(d)?d:(d.rgGames||d.games||d.apps||[]);
       if(l.length&&l[0].appid!==undefined)return l;
      }catch(e){}
     }
    }
   }
   return null;
  };
  const list=pick(document);
  if(list){
   chrome.webview.postMessage('J:'+JSON.stringify(list.map(g=>({appid:g.appid,name:g.name||''}))));
   return;
  }
  window.__importRun=false;
  chrome.webview.postMessage('N:'+why+' '+location.pathname.slice(0,30));
 };
 window.addEventListener('keydown',e=>{if(e.key==='Escape'&&window.chrome&&window.chrome.webview)window.chrome.webview.postMessage('close');});
})();
""";
 const string ImportScript="""
(async()=>{
 if(window.__importRun||!window.__importSsr)return;
 window.__importRun=true;
 let list=null;
 for(let i=0;i<20&&!list;i++){
  list=window.__importSsr();
  if(!list)await new Promise(r=>setTimeout(r,300));
 }
 if(list){
  chrome.webview.postMessage('J:'+JSON.stringify(list.map(g=>({appid:g.appid,name:g.name||g.app_name||g.title||''}))));
  return;
 }
 const why=await window.__importToken();
 if(why===true)return;
 await new Promise(r=>setTimeout(r,6000));
 await window.__importScan(why+' '+window.__ssrWhy());
})();
""";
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
 WebView2? view;
 bool ready,importing,stickActive,hot,placed;
 int streak,lastCode,attempt;
 double px,py,vw=1200,vh=700,wheelAcc,hold;
 string capNote="",apiNote="",storeMode="";
 DateTime lastAt=DateTime.MinValue,lastTick=DateTime.Now;
 readonly List<string> seen=new();
 readonly HashSet<string> tried=new();
 readonly DispatcherTimer stickTimer=new(){Interval=TimeSpan.FromMilliseconds(16)};
 readonly TextBlock note=new(){Text="Загрузка страницы…",FontSize=32,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,MaxWidth=1100,TextAlignment=TextAlignment.Center};
 readonly WrapPanel hintPanel=new(){VerticalAlignment=VerticalAlignment.Center};
 readonly ScaleTransform hintScale=new(1,1);
 readonly Border hintBar=new(){Background=Ui.B("#E6000000"),Padding=new Thickness(40,10,40,10),HorizontalAlignment=HorizontalAlignment.Stretch};
 public bool IsOpen{get;private set;}
 public event Action? Closed;
 public event Action<string>? Failed;
 public event Action<int>? Imported;
 public event Action? SignedOut;
 public WebPage(){
  Background=Brushes.Black;
  Visibility=Visibility.Collapsed;
  Cursor=System.Windows.Input.Cursors.None;
  ForceCursor=true;
  RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
  RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  Children.Add(note);
  hintBar.Child=hintPanel;
  hintBar.LayoutTransform=hintScale;
  SetRow(hintBar,1);
  Children.Add(hintBar);
  stickTimer.Tick+=(_,_)=>Poll();
  Accounts.SteamRequested+=()=>Dispatcher.BeginInvoke(new Action(SignIn));
  Accounts.SteamSignOutRequested+=()=>Dispatcher.BeginInvoke(new Action(SignOut));
  Accounts.EpicRequested+=()=>Dispatcher.BeginInvoke(new Action(()=>StoreSignIn("epic")));
  Accounts.GogRequested+=()=>Dispatcher.BeginInvoke(new Action(()=>StoreSignIn("gog")));
  Accounts.EpicSignOutRequested+=()=>Dispatcher.BeginInvoke(new Action(()=>StoreSignOut("epic")));
  Accounts.GogSignOutRequested+=()=>Dispatcher.BeginInvoke(new Action(()=>StoreSignOut("gog")));
  OwnedSync.Requested+=()=>Dispatcher.BeginInvoke(new Action(QuickSync));
 }
 void ShowHints(){
  double scale=Math.Max(1,(Window.GetWindow(this)?.ActualHeight??1080)/1080.0);
  hintScale.ScaleX=scale;
  hintScale.ScaleY=scale;
  Ui.Hints(hintPanel,("LS","Курсор"),("RS","Прокрутка"),("A","Клик"),("B","Назад"),("Y","Закрыть"));
 }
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
 static (double,double) Stick(short x,short y,int dead){
  double fx=x,fy=y;
  double magnitude=Math.Sqrt(fx*fx+fy*fy);
  if(magnitude<dead)return (0,0);
  double norm=Math.Min(1,(magnitude-dead)/(32767.0-dead));
  double curve=Math.Pow(norm,1.6);
  return (fx/magnitude*curve,fy/magnitude*curve);
 }
 void Cdp(string json){
  var core=view?.CoreWebView2;
  if(core==null)return;
  try{_=core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",json);}catch{}
 }
 void SendMove()=>Cdp(string.Format(Inv,"{{\"type\":\"mouseMoved\",\"x\":{0:0.##},\"y\":{1:0.##},\"button\":\"none\",\"buttons\":0}}",px,py));
 void Wheel(double delta){
  wheelAcc+=delta;
  int whole=(int)wheelAcc;
  if(whole==0)return;
  wheelAcc-=whole;
  Cdp(string.Format(Inv,"{{\"type\":\"mouseWheel\",\"x\":{0:0.##},\"y\":{1:0.##},\"deltaX\":0,\"deltaY\":{2}}}",px,py,whole));
 }
 void Click(){
  Cdp(string.Format(Inv,"{{\"type\":\"mouseMoved\",\"x\":{0:0.##},\"y\":{1:0.##},\"button\":\"none\",\"buttons\":0}}",px,py));
  Cdp(string.Format(Inv,"{{\"type\":\"mousePressed\",\"x\":{0:0.##},\"y\":{1:0.##},\"button\":\"left\",\"buttons\":1,\"clickCount\":1}}",px,py));
  Cdp(string.Format(Inv,"{{\"type\":\"mouseReleased\",\"x\":{0:0.##},\"y\":{1:0.##},\"button\":\"left\",\"buttons\":0,\"clickCount\":1}}",px,py));
 }
 async void Measure(){
  try{
   var core=view?.CoreWebView2;
   if(core==null)return;
   var result=await core.ExecuteScriptAsync("[innerWidth,innerHeight]");
   var size=JsonSerializer.Deserialize<double[]>(result);
   if(size==null||size.Length!=2||size[0]<100||size[1]<100)return;
   vw=size[0];
   vh=size[1];
   if(!placed){px=vw/2;py=vh/2;placed=true;}
   px=Math.Clamp(px,0,vw-1);
   py=Math.Clamp(py,0,vh-1);
   SendMove();
  }catch{}
 }
 void Poll(){
  var now=DateTime.Now;
  double dt=Math.Min(0.05,(now-lastTick).TotalSeconds);
  lastTick=now;
  if(!IsOpen||view?.CoreWebView2==null){stickActive=false;return;}
  var window=Window.GetWindow(this);
  if(window==null||!window.IsActive)return;
  XState state=default;
  bool got=false;
  try{
   for(uint i=0;i<4&&!got;i++){
    if(XInputGetState(i,out var next)==0){state=next;got=true;}
   }
  }catch{stickTimer.Stop();return;}
  if(!got){stickActive=false;return;}
  var (lx,ly)=Stick(state.LX,state.LY,7849);
  var (rx,ry)=Stick(state.RX,state.RY,8689);
  double magnitude=Math.Sqrt(lx*lx+ly*ly);
  stickActive=magnitude>0;
  if(magnitude>.85)hold=Math.Min(1,hold+dt/.7);
  else if(magnitude==0)hold=0;
  double speed=CursorSpeed*(.6+.4*hold);
  if(state.Left>120)speed*=.35;
  if(state.Right>120)speed*=1.8;
  if(hot)speed*=.6;
  double mx=lx*speed*dt,my=-ly*speed*dt;
  if(mx!=0||my!=0){
   px=Math.Clamp(px+mx,0,vw-1);
   py=Math.Clamp(py+my,0,vh-1);
   SendMove();
   if(my>0&&py>vh-80)Wheel(my*.9);
   else if(my<0&&py<70)Wheel(my*.9);
  }
  double scroll=-ry*ScrollSpeed*dt;
  if(scroll!=0)Wheel(scroll);
 }
 public void SignIn(){
  if(IsOpen)return;
  storeMode="";
  importing=true;
  attempt=0;
  capNote="";
  apiNote="";
  seen.Clear();
  tried.Clear();
  Open("https://steamcommunity.com"+ImportPath);
 }
 void StoreSignIn(string mode){
  if(IsOpen)return;
  importing=false;
  storeMode=mode;
  Open(mode=="epic"?EpicLogin:GogStart);
 }
 async void StoreSignOut(string mode){
  if(IsOpen)return;
  var was=Visibility;
  Visibility=Visibility.Visible;
  note.Visibility=Visibility.Collapsed;
  try{
   await Setup();
   var manager=view!.CoreWebView2.CookieManager;
   var cookies=await manager.GetCookiesAsync(null);
   foreach(var cookie in cookies){
    var domain=(cookie.Domain??"").ToLowerInvariant();
    if(mode=="epic"?domain.Contains("epicgames"):domain.Contains("gog.com"))manager.DeleteCookie(cookie);
   }
  }catch{}
  Visibility=was;
  if(mode=="epic")Accounts.ClearEpic();
  else Accounts.ClearGog();
  StoreAccounts.Clear(mode);
  SignedOut?.Invoke();
 }
 async void QuickSync(){
  if(IsOpen)return;
  int count=0;
  try{count=await OwnedSync.Refresh();}catch{}
  if(count>0){
   Imported?.Invoke(count);
   return;
  }
  SignIn();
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
 void StorePage(CoreWebView2 core){
  if(!Uri.TryCreate(core.Source,UriKind.Absolute,out var uri))return;
  if(storeMode=="epic"&&uri.Host=="www.epicgames.com"&&uri.AbsolutePath.StartsWith("/id/api/redirect"))_=core.ExecuteScriptAsync(EpicScript);
  else if(storeMode=="gog"&&uri.Host=="www.gog.com")_=core.ExecuteScriptAsync(GogScript);
 }
 void Navigated(CoreWebView2 core){
  note.Visibility=storeMode=="epic"&&note.Text.StartsWith("Загружаю")?Visibility.Visible:Visibility.Collapsed;
  if(view!=null&&Math.Abs(view.ZoomFactor-Zoom)>0.01)view.ZoomFactor=Zoom;
  Measure();
  _=Task.Delay(900).ContinueWith(_=>Dispatcher.BeginInvoke(new Action(Measure)));
  if(storeMode.Length>0){StorePage(core);return;}
  if(!importing)return;
  if(!Uri.TryCreate(core.Source,UriKind.Absolute,out var uri))return;
  if(uri.Host!="steamcommunity.com"||!uri.AbsolutePath.Contains("/games"))return;
  _=core.ExecuteScriptAsync(ImportScript);
 }
 void FinishGog(string json){
  if(storeMode!="gog")return;
  int count=StoreAccounts.ImportGog(json);
  storeMode="";
  if(count>0)Accounts.MarkGog(count);
  Close();
  SignedOut?.Invoke();
 }
 async void FinishEpic(string text){
  if(storeMode!="epic")return;
  storeMode="epic-busy";
  note.Text="Загружаю библиотеку Epic Games…";
  note.Visibility=Visibility.Visible;
  var (count,reason)=(0,"");
  try{(count,reason)=await StoreAccounts.ImportEpic(text);}catch(Exception ex){reason=ex.Message;}
  if(count>0){
   Accounts.MarkEpic(count);
   storeMode="";
   Close();
   SignedOut?.Invoke();
   return;
  }
  storeMode="";
  note.Text="Не удалось получить библиотеку Epic Games: "+reason+". Нажмите B, чтобы закрыть.";
  note.Visibility=Visibility.Visible;
 }
 async void FinishCount(int count){
  if(!importing)return;
  importing=false;
  if(count>0){
   Accounts.MarkSteam(count);
   try{
    var core=view?.CoreWebView2;
    if(core!=null){
     note.Text="Завершаем вход в магазин Steam…";
     note.Visibility=Visibility.Visible;
     core.Navigate(StoreLogin);
     await Task.Delay(3500);
    }
   }catch{}
  }
  Close();
  Imported?.Invoke(count);
 }
 void ShowFailure(string why){
  importing=false;
  var text=why+" | запросы: "+string.Join(", ",seen)+" | "+apiNote+capNote;
  var body=WebUtility.HtmlEncode(text);
  var html="<html><body style='background:#0b0f15;color:#fff;font:24px Segoe UI,sans-serif;padding:40px'><h2>Не удалось прочитать список игр</h2><p style='color:#9fb3c8;word-break:break-all'>"+body+"</p><p>Нажмите B, чтобы закрыть.</p></body></html>";
  try{view?.CoreWebView2?.NavigateToString(html);}catch{Close();}
 }
 async void ImportApi(string json){
  var (count,reason)=(0,"");
  try{(count,reason)=await OwnedGames.ImportApi(json);}catch(Exception ex){reason=ex.GetType().Name;}
  if(!importing)return;
  if(count>0){FinishCount(count);return;}
  apiNote="api="+reason;
 }
 async void TryToken(string token){
  if(!tried.Add(token))return;
  var (count,reason)=(0,"");
  try{(count,reason)=await OwnedGames.ImportApi(JsonSerializer.Serialize(new{token,steamid=""}));}catch(Exception ex){reason=ex.GetType().Name;}
  if(!importing)return;
  if(count>0)FinishCount(count);
  else capNote+=" cap"+tried.Count+"="+reason;
 }
 void OnRequest(object? sender,CoreWebView2WebResourceRequestedEventArgs e){
  if(!importing)return;
  try{
   var uri=e.Request.Uri;
   var query=uri.IndexOf('?');
   var path=query>0?uri.Substring(0,query):uri;
   var shown=path.Replace(ApiHost,"/");
   if(seen.Count<14&&!seen.Contains(shown))seen.Add(shown);
   string? token=null;
   if(query>0){
    foreach(var part in uri.Substring(query+1).Split('&')){
     if(part.StartsWith("access_token=")){token=Uri.UnescapeDataString(part.Substring(13));break;}
    }
   }
   if(token==null&&e.Request.Headers.Contains("Authorization")){
    var header=e.Request.Headers.GetHeader("Authorization")??"";
    if(header.StartsWith("Bearer "))token=header.Substring(7);
   }
   if(!string.IsNullOrEmpty(token))TryToken(token);
  }catch{}
 }
 async void OnResponse(object? sender,CoreWebView2WebResourceResponseReceivedEventArgs e){
  if(!importing)return;
  try{
   if(!e.Request.Uri.StartsWith(ApiHost)||e.Response.StatusCode!=200)return;
   using var stream=await e.Response.GetContentAsync();
   if(stream==null)return;
   using var reader=new StreamReader(stream);
   var text=await reader.ReadToEndAsync();
   if(text.Length<200||text[0]!='{'&&text[0]!='[')return;
   int count=OwnedGames.ImportAny(text);
   if(count>0&&importing)FinishCount(count);
  }catch{}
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
  else if(text=="H:1")hot=true;
  else if(text=="H:0")hot=false;
  else if(text.StartsWith("E:"))FinishEpic(text.Substring(2));
  else if(text.StartsWith("G:"))FinishGog(text.Substring(2));
  else if(text.StartsWith("T:")&&importing)ImportApi(text.Substring(2));
  else if(text.StartsWith("J:")&&importing){
   int count=OwnedGames.ImportJson(text.Substring(2));
   if(count>0)FinishCount(count);
   else ShowFailure("список получен, но без названий игр");
  }
  else if(text.StartsWith("N:")&&importing)ShowFailure(text.Substring(2));
 }
 async Task Setup(){
  if(view==null){
   view=new WebView2{CreationProperties=new CoreWebView2CreationProperties{UserDataFolder=Path.Combine(Library.Root,"webview")},Cursor=System.Windows.Input.Cursors.None,ForceCursor=true};
   Children.Insert(0,view);
  }
  if(ready)return;
  await view.EnsureCoreWebView2Async();
  var core=view.CoreWebView2;
  core.Settings.AreDevToolsEnabled=false;
  core.Settings.AreDefaultContextMenusEnabled=false;
  core.Settings.IsStatusBarEnabled=false;
  core.Settings.IsZoomControlEnabled=false;
  core.NewWindowRequested+=(_,e)=>{e.Handled=true;core.Navigate(e.Uri);};
  try{core.LaunchingExternalUriScheme+=(_,e)=>{e.Cancel=true;};}catch{}
  core.WebMessageReceived+=(_,e)=>OnMessage(e.TryGetWebMessageAsString());
  core.NavigationCompleted+=(_,e)=>Completed(core,e.IsSuccess);
  core.AddWebResourceRequestedFilter(ApiHost+"*",CoreWebView2WebResourceContext.All);
  core.WebResourceRequested+=OnRequest;
  core.WebResourceResponseReceived+=OnResponse;
  await core.AddScriptToExecuteOnDocumentCreatedAsync(Script);
  AgeCookies(core);
  view.ZoomFactor=Zoom;
  ready=true;
 }
 public async void Open(string url){
  if(IsOpen)return;
  IsOpen=true;
  Visibility=Visibility.Visible;
  ShowHints();
  note.Text="Загрузка страницы…";
  note.Visibility=Visibility.Visible;
  hot=false;
  hold=0;
  placed=false;
  lastTick=DateTime.Now;
  stickTimer.Start();
  try{
   await Setup();
   if(!IsOpen)return;
   view!.CoreWebView2.Navigate(url);
   view.Focus();
  }catch(Exception ex){
   Close();
   Failed?.Invoke(ex.Message);
  }
 }
 public void Close(){
  if(!IsOpen)return;
  IsOpen=false;
  importing=false;
  storeMode="";
  stickActive=false;
  stickTimer.Stop();
  Visibility=Visibility.Collapsed;
  try{view?.CoreWebView2?.Navigate("about:blank");}catch{}
  Closed?.Invoke();
 }
 void Run(string script){
  if(view?.CoreWebView2!=null)_=view.CoreWebView2.ExecuteScriptAsync(script);
 }
 async void Nav(int dx,int dy,int step){
  var core=view?.CoreWebView2;
  if(core==null)return;
  double[]? target=null;
  try{
   var result=await core.ExecuteScriptAsync(string.Format(Inv,"window.__pad?window.__pad.nav({0},{1},{2},{3}):null",dx,dy,px,py));
   target=JsonSerializer.Deserialize<double[]>(result);
  }catch{}
  if(target!=null&&target.Length==2){
   px=Math.Clamp(target[0],0,vw-1);
   py=Math.Clamp(target[1],0,vh-1);
  }else{
   px=Math.Clamp(px+dx*step,0,vw-1);
   py=Math.Clamp(py+dy*step,0,vh-1);
   if(dy!=0)Wheel(dy*step);
  }
  SendMove();
 }
 public void Press(int code){
  if(view?.CoreWebView2==null){
   if(code==1||code==3||code==6)Close();
   return;
  }
  var now=DateTime.Now;
  if(code>=11&&code<=14){
   if(stickActive)return;
   streak=code==lastCode&&(now-lastAt).TotalMilliseconds<400?streak+1:0;
   lastCode=code;
   lastAt=now;
  }
  int step=Math.Min(90+streak*40,420);
  switch(code){
   case 11:Nav(0,-1,step);break;
   case 12:Nav(0,1,step);break;
   case 13:Nav(-1,0,step);break;
   case 14:Nav(1,0,step);break;
   case 0:Click();break;
   case 9:Wheel(-700);break;
   case 10:Wheel(700);break;
   case 1:
    Close();
    break;
   case 3:
   case 6:
    Close();
    break;
  }
 }
}
