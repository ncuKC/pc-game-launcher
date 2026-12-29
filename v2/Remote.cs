using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using QRCoder;
namespace ConsoleLauncher;
public static class Remote{
 sealed class Settings{public bool Enabled{get;set;}public int Port{get;set;}=47831;public string Token{get;set;}="";}
 const long ActiveFlags=256|512|1024|262144|524288|1048576|2097152|4194304;
 static readonly string SettingsFile=Path.Combine(Library.Root,"remote.json");
 static readonly string CertFile=Path.Combine(Library.Root,"remote.pfx");
 static readonly HashSet<int> Allowed=new(){0,1,2,3,4,6,9,10,11,12,13,14,103,104};
 static readonly object CertGate=new();
 static Settings settings=Load();
 static TcpListener? listener;
 static CancellationTokenSource? stop;
 static X509Certificate2? certificate;
 static long lastNet;
 static DateTime lastNetAt=DateTime.MinValue;
 static double lastSpeed;
 public static bool Running=>listener!=null;
 public static bool Enabled{
  get=>settings.Enabled;
  set{
   settings.Enabled=value;
   Save();
   if(value)Start();else Stop();
  }
 }
 public static string Url=>"http://"+Address()+":"+settings.Port+"/"+settings.Token+"/";
 public static string NameUrl=>"http://"+Environment.MachineName.ToLowerInvariant()+".local:"+settings.Port+"/"+settings.Token+"/";
 static string NewToken()=>Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
 static Settings Load(){
  Settings result;
  try{result=File.Exists(SettingsFile)?JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsFile))??new Settings():new Settings();}
  catch{result=new Settings();}
  if(result.Token.Length<8){
   result.Token=NewToken();
   try{
    Directory.CreateDirectory(Library.Root);
    File.WriteAllText(SettingsFile,JsonSerializer.Serialize(result));
   }catch{}
  }
  return result;
 }
 static void Save(){
  try{
   Directory.CreateDirectory(Library.Root);
   File.WriteAllText(SettingsFile,JsonSerializer.Serialize(settings));
  }catch{}
 }
 public static void ResetToken(){
  settings.Token=NewToken();
  Save();
 }
 public static byte[] Qr(){
  using var generator=new QRCodeGenerator();
  using var data=generator.CreateQrCode(Url,QRCodeGenerator.ECCLevel.M);
  return new PngByteQRCode(data).GetGraphic(14);
 }
 public static void Init(){
  if(settings.Enabled)Start();
 }
 static string Address(){
  try{
   using var socket=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
   socket.Connect("8.8.8.8",65530);
   if(socket.LocalEndPoint is IPEndPoint endpoint)return endpoint.Address.ToString();
  }catch{}
  try{
   foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
    if(nic.OperationalStatus!=OperationalStatus.Up||nic.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
    foreach(var address in nic.GetIPProperties().UnicastAddresses){
     if(address.Address.AddressFamily==AddressFamily.InterNetwork)return address.Address.ToString();
    }
   }
  }catch{}
  return "127.0.0.1";
 }
 static X509Certificate2 Cert(){
  lock(CertGate){
   if(certificate!=null)return certificate;
   try{
    if(File.Exists(CertFile)){
     var loaded=new X509Certificate2(CertFile,(string?)null,X509KeyStorageFlags.Exportable);
     if(loaded.NotAfter>DateTime.Now.AddDays(30)){certificate=loaded;return loaded;}
    }
   }catch{}
   using var rsa=RSA.Create(2048);
   var machine=Environment.MachineName.ToLowerInvariant();
   var request=new CertificateRequest("CN="+machine,rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
   var names=new SubjectAlternativeNameBuilder();
   names.AddDnsName(machine);
   names.AddDnsName(machine+".local");
   names.AddDnsName("localhost");
   try{names.AddIpAddress(IPAddress.Parse(Address()));}catch{}
   request.CertificateExtensions.Add(names.Build());
   request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,false));
   request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,false));
   request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection{new Oid("1.3.6.1.5.5.7.3.1")},false));
   using var created=request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1),DateTimeOffset.Now.AddDays(397));
   var pfx=created.Export(X509ContentType.Pfx);
   try{
    Directory.CreateDirectory(Library.Root);
    File.WriteAllBytes(CertFile,pfx);
   }catch{}
   certificate=new X509Certificate2(pfx,(string?)null,X509KeyStorageFlags.Exportable);
   return certificate;
  }
 }
 public static void Start(){
  Stop();
  for(int offset=0;offset<10;offset++){
   int port=settings.Port+offset;
   try{
    var server=new TcpListener(IPAddress.Any,port);
    server.Start();
    listener=server;
    if(port!=settings.Port){settings.Port=port;Save();}
    stop=new CancellationTokenSource();
    _=Accept(server,stop.Token);
    return;
   }catch{}
  }
 }
 public static void Stop(){
  try{stop?.Cancel();}catch{}
  try{listener?.Stop();}catch{}
  listener=null;
  stop=null;
 }
 static async Task Accept(TcpListener server,CancellationToken token){
  try{
   while(!token.IsCancellationRequested){
    var client=await server.AcceptTcpClientAsync(token);
    _=Handle(client,token);
   }
  }catch{}
 }
 static bool Local(IPAddress? address){
  if(address==null)return false;
  if(address.IsIPv4MappedToIPv6)address=address.MapToIPv4();
  if(IPAddress.IsLoopback(address))return true;
  var bytes=address.GetAddressBytes();
  if(bytes.Length!=4)return false;
  return bytes[0]==10||(bytes[0]==172&&bytes[1]>=16&&bytes[1]<=31)||(bytes[0]==192&&bytes[1]==168)||(bytes[0]==169&&bytes[1]==254);
 }
 static async Task Reply(Stream stream,int code,string type,string body){
  var bytes=Encoding.UTF8.GetBytes(body);
  var head="HTTP/1.1 "+code+(code==200?" OK":" Not Found")+"\r\nContent-Type: "+type+"; charset=utf-8\r\nCache-Control: no-store\r\nContent-Length: "+bytes.Length+"\r\nConnection: close\r\n\r\n";
  var headBytes=Encoding.ASCII.GetBytes(head);
  await stream.WriteAsync(headBytes,0,headBytes.Length);
  await stream.WriteAsync(bytes,0,bytes.Length);
  await stream.FlushAsync();
 }
 static async Task Handle(TcpClient client,CancellationToken token){
  using(client){
   try{
    if(!Local((client.Client.RemoteEndPoint as IPEndPoint)?.Address))return;
    client.SendTimeout=10000;
    Stream stream=client.GetStream();
    var peek=new byte[1];
    using(var first=CancellationTokenSource.CreateLinkedTokenSource(token)){
     first.CancelAfter(5000);
     int got=await client.Client.ReceiveAsync(peek.AsMemory(),SocketFlags.Peek,first.Token);
     if(got<=0)return;
    }
    if(peek[0]==0x16){
     var secure=new SslStream(stream,false);
     using var handshake=CancellationTokenSource.CreateLinkedTokenSource(token);
     handshake.CancelAfter(8000);
     var own=await Task.Run(Cert);
     await secure.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{ServerCertificate=own,EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13,ClientCertificateRequired=false},handshake.Token);
     stream=secure;
    }
    var buffer=new byte[8192];
    int total=0;
    string request="";
    using var wait=CancellationTokenSource.CreateLinkedTokenSource(token);
    wait.CancelAfter(5000);
    while(total<buffer.Length){
     int read=await stream.ReadAsync(buffer,total,buffer.Length-total,wait.Token);
     if(read<=0)break;
     total+=read;
     request=Encoding.ASCII.GetString(buffer,0,total);
     if(request.Contains("\r\n\r\n"))break;
    }
    var lines=request.Split("\r\n");
    var firstLine=lines[0].Split(' ');
    if(firstLine.Length<2){await Reply(stream,404,"text/plain","Not found");return;}
    string method=firstLine[0],target=firstLine[1];
    bool marked=lines.Any(line=>line.StartsWith("X-Remote:",StringComparison.OrdinalIgnoreCase));
    int mark=target.IndexOf('?');
    string path=mark>=0?target.Substring(0,mark):target;
    string query=mark>=0?target.Substring(mark+1):"";
    string prefix="/"+settings.Token+"/";
    if(!path.StartsWith(prefix,StringComparison.Ordinal)){await Reply(stream,404,"text/plain","Not found");return;}
    string route=path.Substring(prefix.Length);
    if(method=="GET"&&route.Length==0)await Reply(stream,200,"text/html",Page);
    else if(method=="GET"&&route=="state")await Reply(stream,200,"application/json",JsonSerializer.Serialize(State()));
    else if(method=="POST"&&route=="k"&&marked){
     foreach(var pair in query.Split('&')){
      if(pair.StartsWith("c=")&&int.TryParse(pair.Substring(2),out var code)&&Allowed.Contains(code))Gamepad.Inject(code);
     }
     await Reply(stream,200,"text/plain","ok");
    }else if(method=="POST"&&route=="power"&&marked){
     string action=query.StartsWith("a=")?query.Substring(2):"";
     string? flag=action=="shutdown"?"/s /t 10":action=="restart"?"/r /t 10":action=="cancel"?"/a":null;
     if(flag!=null){
      try{Process.Start(new ProcessStartInfo("shutdown",flag){CreateNoWindow=true,UseShellExecute=false});}catch{}
     }
     await Reply(stream,200,"text/plain","ok");
    }else await Reply(stream,404,"text/plain","Not found");
   }catch{}
  }
 }
 static Dictionary<string,string> Fields(string text){
  var map=new Dictionary<string,string>();
  foreach(var line in text.Split('\n')){
   var parts=line.Split('"');
   if(parts.Length>=4)map.TryAdd(parts[1],parts[3]);
  }
  return map;
 }
 static long Number(Dictionary<string,string> map,string key)=>map.TryGetValue(key,out var value)&&long.TryParse(value,out var number)?number:0;
 static double NetSpeed(){
  var now=DateTime.Now;
  if((now-lastNetAt).TotalSeconds<1.5)return lastSpeed;
  long bytes=0;
  try{
   foreach(var item in NetworkInterface.GetAllNetworkInterfaces()){
    if(item.OperationalStatus!=OperationalStatus.Up)continue;
    if(item.NetworkInterfaceType==NetworkInterfaceType.Loopback||item.NetworkInterfaceType==NetworkInterfaceType.Tunnel)continue;
    try{bytes+=item.GetIPv4Statistics().BytesReceived;}catch{}
   }
  }catch{}
  if(lastNetAt!=DateTime.MinValue){
   var seconds=(now-lastNetAt).TotalSeconds;
   lastSpeed=seconds>0?Math.Max(0,bytes-lastNet)/seconds:0;
  }
  lastNet=bytes;
  lastNetAt=now;
  return lastSpeed;
 }
 static object State(){
  long running=0;
  try{running=Convert.ToInt64(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0));}catch{}
  string game="";
  if(running!=0)game=Art.Names.TryGetValue(running.ToString(),out var known)?known:"Игра "+running;
  var list=new List<object>();
  double speed=0;
  if((DateTime.Now-Downloads.LatestAt).TotalSeconds<8){
   foreach(var item in Downloads.Latest.ToList()){
    list.Add(new{name=item.Name,percent=item.Percent,paused=false,done=item.Done,total=item.Total});
    speed=Math.Max(speed,item.Speed);
   }
  }else{
   speed=NetSpeed();
   try{
    foreach(var folder in SteamUninstall.Folders()){
     string[] files;
     try{files=Directory.GetFiles(folder,"appmanifest_*.acf");}catch{continue;}
     foreach(var manifest in files){
      try{
       string text;
       using(var stream=new FileStream(manifest,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
       using(var reader=new StreamReader(stream))text=reader.ReadToEnd();
       var map=Fields(text);
       long flags=Number(map,"StateFlags");
       if((flags&ActiveFlags)==0)continue;
       long size=Number(map,"BytesToDownload"),done=Number(map,"BytesDownloaded");
       list.Add(new{name=map.TryGetValue("name",out var title)?title:"?",percent=size>0?(int)Math.Clamp(done*100/size,0,99):-1,paused=(flags&512)!=0,done,total=size});
      }catch{}
     }
    }
   }catch{}
  }
  return new{game,downloads=list,speed=(long)speed};
 }
 const string Page="""
<!doctype html><html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,maximum-scale=1,user-scalable=no"><meta name="apple-mobile-web-app-capable" content="yes"><meta name="apple-mobile-web-app-title" content="Пульт"><meta name="theme-color" content="#0b0f15"><title>Пульт</title>
<style>
*{-webkit-tap-highlight-color:transparent}
body{margin:0;font-family:-apple-system,Segoe UI,Roboto,sans-serif;background:#0b0f15;color:#fff;-webkit-user-select:none;user-select:none;touch-action:manipulation}
.wrap{max-width:520px;margin:auto;padding:12px}
.card{background:#141c26;border-radius:20px;padding:14px;margin-bottom:12px}
button{border:0;background:#2a3a4c;color:#fff;font-family:inherit}
button:active{background:#66C0F4;color:#0b0f15}
.shoulders{display:grid;grid-template-columns:1fr 1fr 1fr 1fr;gap:8px;margin-bottom:16px}
.shoulders button{padding:14px 0;font-size:18px;border-radius:12px}
.deck{display:grid;grid-template-columns:1fr 1fr;gap:18px;align-items:center}
.g3{display:grid;grid-template-columns:repeat(3,1fr);gap:6px}
.g3 button{aspect-ratio:1;padding:0;font-size:26px}
.dpad button{border-radius:16px}
.face button{border-radius:50%;font-size:24px;font-weight:700}
.a{background:#3a8f4f}.b{background:#b04040}.x{background:#2f6fb0}.y{background:#a58a22}
.mid{display:flex;gap:10px;justify-content:center;margin-top:16px}
.mid button{flex:0 1 160px;padding:14px 0;font-size:17px;border-radius:24px}
.row{display:flex;gap:10px;margin:8px 0}
.row button{flex:1;padding:16px 0;font-size:18px;border-radius:14px}
.danger{background:#7a2a2a}
.muted{color:#9fb3c8;font-size:15px;margin-top:4px}
.bar{height:8px;border-radius:4px;background:#33445a;margin:6px 0}
.bar div{height:8px;border-radius:4px;background:#66C0F4}
.dl{margin:10px 0}
</style></head><body><div class="wrap">
<div class="card">
<div class="shoulders"><button data-c="103">LT</button><button data-c="9">LB</button><button data-c="10">RB</button><button data-c="104">RT</button></div>
<div class="deck">
<div class="g3 dpad"><span></span><button data-c="11" data-r="1">▲</button><span></span><button data-c="13" data-r="1">◄</button><span></span><button data-c="14" data-r="1">►</button><span></span><button data-c="12" data-r="1">▼</button><span></span></div>
<div class="g3 face"><span></span><button data-c="3" class="y">Y</button><span></span><button data-c="2" class="x">X</button><span></span><button data-c="1" class="b">B</button><span></span><button data-c="0" class="a">A</button><span></span></div>
</div>
<div class="mid"><button data-c="4">Back</button><button data-c="6">≡ Меню</button></div>
</div>
<div class="card"><div id="st" class="muted">Подключение…</div><div id="game"></div><div id="dl"></div></div>
<div class="card"><div class="row"><button onclick="power('restart')">Перезагрузить ПК</button><button class="danger" onclick="power('shutdown')">Выключить ПК</button></div>
<div class="muted">Действие начнётся через 10 секунд, её можно отменить.</div>
<div class="row"><button onclick="power('cancel')">Отменить выключение</button></div></div>
</div>
<script>
const H={'X-Remote':'1'};
function send(c){fetch('k?c='+c,{method:'POST',headers:H}).catch(()=>{});if(navigator.vibrate)navigator.vibrate(12)}
function power(a){const t={shutdown:'Выключить ПК?',restart:'Перезагрузить ПК?',cancel:'Отменить выключение?'};if(confirm(t[a]))fetch('power?a='+a,{method:'POST',headers:H}).catch(()=>{})}
document.querySelectorAll('[data-c]').forEach(b=>{const c=b.dataset.c,rep=b.dataset.r==='1';let t=null;
b.addEventListener('pointerdown',e=>{e.preventDefault();send(c);if(rep)t=setTimeout(()=>{t=setInterval(()=>send(c),130)},380)});
const end=()=>{clearTimeout(t);clearInterval(t);t=null};
['pointerup','pointerleave','pointercancel'].forEach(n=>b.addEventListener(n,end))});
function fmt(n){return n>1073741824?(n/1073741824).toFixed(1)+' ГБ':(n/1048576).toFixed(0)+' МБ'}
function add(box,cls,text){const d=document.createElement('div');d.className=cls;d.textContent=text;box.appendChild(d);return d}
function render(s){
document.getElementById('st').textContent='Подключено';
document.getElementById('game').textContent=s.game?('Сейчас запущено: '+s.game):'Игра не запущена';
const box=document.getElementById('dl');box.textContent='';
if(!s.downloads.length){add(box,'muted','Загрузок нет');return}
s.downloads.forEach(d=>{const w=add(box,'dl','');add(w,'',d.name+(d.paused?' (пауза)':'')+(d.percent>=0?' — '+d.percent+'%':''));
const bar=add(w,'bar','');const f=document.createElement('div');f.style.width=(d.percent>=0?d.percent:0)+'%';bar.appendChild(f);
add(w,'muted',d.total>0?fmt(d.done)+' из '+fmt(d.total):'Подготовка…')});
if(s.speed>0)add(box,'muted','Скорость сети: '+(s.speed/1048576).toFixed(1)+' МБ/с')}
async function poll(){try{const r=await fetch('state');render(await r.json())}catch(e){document.getElementById('st').textContent='Нет связи с ПК'}setTimeout(poll,2000)}
poll();
</script></body></html>
""";
}
