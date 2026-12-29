using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using QRCoder;
namespace ConsoleLauncher;
public sealed class ClipShare:IDisposable{
 readonly TcpListener listener;
 readonly string file;
 readonly string token=Guid.NewGuid().ToString("N").Substring(0,10);
 readonly CancellationTokenSource stop=new();
 bool disposed;
 public string Url{get;}
 public byte[] Qr{get;}
 public ClipShare(string path){
  file=path;
  listener=new TcpListener(IPAddress.Any,0);
  listener.Start();
  int port=((IPEndPoint)listener.LocalEndpoint).Port;
  Url="http://"+LocalAddress()+":"+port+"/"+token+"/";
  using var generator=new QRCodeGenerator();
  using var data=generator.CreateQrCode(Url,QRCodeGenerator.ECCLevel.M);
  Qr=new PngByteQRCode(data).GetGraphic(14);
  _=Loop();
  _=Task.Delay(TimeSpan.FromMinutes(20)).ContinueWith(_=>Dispose());
 }
 static string LocalAddress(){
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
 static X509Certificate2? Certificate(){
  try{
   return typeof(Remote).GetMethod("Cert",BindingFlags.NonPublic|BindingFlags.Static)?.Invoke(null,null) as X509Certificate2;
  }catch{return null;}
 }
 async Task Loop(){
  try{
   while(!stop.IsCancellationRequested){
    var client=await listener.AcceptTcpClientAsync(stop.Token);
    _=Handle(client);
   }
  }catch{}
 }
 static async Task Reply(Stream stream,int code,string type,string body){
  var bytes=Encoding.UTF8.GetBytes(body);
  var head="HTTP/1.1 "+code+(code==200?" OK":" Not Found")+"\r\nContent-Type: "+type+"; charset=utf-8\r\nContent-Length: "+bytes.Length+"\r\nConnection: close\r\n\r\n";
  var headBytes=Encoding.ASCII.GetBytes(head);
  await stream.WriteAsync(headBytes,0,headBytes.Length);
  await stream.WriteAsync(bytes,0,bytes.Length);
  await stream.FlushAsync();
 }
 async Task Handle(TcpClient client){
  using(client){
   try{
    client.ReceiveTimeout=15000;
    client.SendTimeout=60000;
    Stream stream=client.GetStream();
    var peek=new byte[1];
    using(var first=CancellationTokenSource.CreateLinkedTokenSource(stop.Token)){
     first.CancelAfter(5000);
     int got=await client.Client.ReceiveAsync(peek.AsMemory(),SocketFlags.Peek,first.Token);
     if(got<=0)return;
    }
    if(peek[0]==0x16){
     var own=await Task.Run(Certificate);
     if(own==null)return;
     var secure=new SslStream(stream,false);
     using var handshake=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
     handshake.CancelAfter(8000);
     await secure.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{ServerCertificate=own,EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13,ClientCertificateRequired=false},handshake.Token);
     stream=secure;
    }
    var buffer=new byte[4096];
    int total=0;
    string request="";
    using var wait=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
    wait.CancelAfter(5000);
    while(total<buffer.Length){
     int read=await stream.ReadAsync(buffer,total,buffer.Length-total,wait.Token);
     if(read<=0)break;
     total+=read;
     request=Encoding.ASCII.GetString(buffer,0,total);
     if(request.Contains("\r\n\r\n"))break;
    }
    var line=request.Split("\r\n")[0].Split(' ');
    if(line.Length<2||line[0]!="GET"){await Reply(stream,404,"text/plain","Not found");return;}
    var path=line[1];
    var name=Path.GetFileName(file);
    if(path=="/"+token+"/"){
     var size=new FileInfo(file).Length/1048576.0;
     var html="<html><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>Клип</title></head><body style='font-family:sans-serif;background:#0b0f15;color:#fff;text-align:center;padding:40px'><h2>"+WebUtility.HtmlEncode(name)+"</h2><p>"+size.ToString("0.0")+" МБ</p><a href='clip.mp4' style='display:inline-block;padding:18px 32px;background:#66C0F4;color:#0b0f15;border-radius:12px;font-size:22px;text-decoration:none'>Скачать клип</a></body></html>";
     await Reply(stream,200,"text/html",html);
    }else if(path=="/"+token+"/clip.mp4"&&File.Exists(file)){
     var info=new FileInfo(file);
     var head="HTTP/1.1 200 OK\r\nContent-Type: video/mp4\r\nContent-Length: "+info.Length+"\r\nContent-Disposition: attachment; filename*=UTF-8''"+Uri.EscapeDataString(name)+"\r\nConnection: close\r\n\r\n";
     var headBytes=Encoding.ASCII.GetBytes(head);
     await stream.WriteAsync(headBytes,0,headBytes.Length);
     using var source=File.OpenRead(file);
     await source.CopyToAsync(stream,81920,stop.Token);
     await stream.FlushAsync();
    }else await Reply(stream,404,"text/plain","Not found");
   }catch{}
  }
 }
 public void Dispose(){
  if(disposed)return;
  disposed=true;
  try{stop.Cancel();}catch{}
  try{listener.Stop();}catch{}
 }
}
