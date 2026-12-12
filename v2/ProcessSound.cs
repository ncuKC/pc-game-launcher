using System.Runtime.InteropServices;
namespace ConsoleLauncher;
[ComImport,Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IProcActivateOperation{
 [PreserveSig] int GetActivateResult(out int activateResult,[MarshalAs(UnmanagedType.IUnknown)] out object activatedInterface);
}
[ComImport,Guid("41D949AB-9862-444A-80F6-C261334DA5EB"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IProcActivateHandler{
 void ActivateCompleted(IProcActivateOperation activateOperation);
}
[ComImport,Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IProcAgile{}
[ComImport,Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IProcAudioClient{
 [PreserveSig] int Initialize(int shareMode,int streamFlags,long bufferDuration,long periodicity,IntPtr format,IntPtr sessionGuid);
 [PreserveSig] int GetBufferSize(out uint bufferFrames);
 [PreserveSig] int GetStreamLatency(out long latency);
 [PreserveSig] int GetCurrentPadding(out uint padding);
 [PreserveSig] int IsFormatSupported(int shareMode,IntPtr format,out IntPtr closest);
 [PreserveSig] int GetMixFormat(out IntPtr format);
 [PreserveSig] int GetDevicePeriod(out long defaultPeriod,out long minimumPeriod);
 [PreserveSig] int Start();
 [PreserveSig] int Stop();
 [PreserveSig] int Reset();
 [PreserveSig] int SetEventHandle(IntPtr eventHandle);
 [PreserveSig] int GetService([MarshalAs(UnmanagedType.LPStruct)] Guid riid,[MarshalAs(UnmanagedType.IUnknown)] out object service);
}
[ComImport,Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IProcCaptureClient{
 [PreserveSig] int GetBuffer(out IntPtr data,out uint frames,out uint flags,out ulong devicePosition,out ulong qpcPosition);
 [PreserveSig] int ReleaseBuffer(uint frames);
 [PreserveSig] int GetNextPacketSize(out uint frames);
}
[ClassInterface(ClassInterfaceType.None)]
internal sealed class ProcActivationHandler:IProcActivateHandler,IProcAgile{
 readonly ManualResetEventSlim done=new(false);
 public IProcActivateOperation? Operation;
 public void ActivateCompleted(IProcActivateOperation activateOperation){
  Operation=activateOperation;
  done.Set();
 }
 public bool Wait(int milliseconds)=>done.Wait(milliseconds);
}
internal sealed class ProcessSound:ISound{
 [DllImport("Mmdevapi.dll",ExactSpelling=true,PreserveSig=false)]
 static extern void ActivateAudioInterfaceAsync([MarshalAs(UnmanagedType.LPWStr)] string deviceInterfacePath,[MarshalAs(UnmanagedType.LPStruct)] Guid riid,IntPtr activationParams,IProcActivateHandler completionHandler,out IProcActivateOperation activationOperation);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateEventW(IntPtr attributes,bool manualReset,bool initialState,string? name);
 [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 readonly int pid;
 readonly ManualResetEventSlim ready=new(false);
 volatile bool stop;
 bool ok;
 string error="";
 Thread? thread;
 public string Format=>"s16le";
 public int Rate{get;private set;}=48000;
 public int Channels=>2;
 public int Bits=>16;
 public string Name{get;}
 public event Action<byte[],int>? Data;
 ProcessSound(int pid){
  this.pid=pid;
  string label=pid.ToString();
  try{using var process=System.Diagnostics.Process.GetProcessById(pid);label=pid+" ("+process.ProcessName+")";}catch{}
  Name="процесс "+label;
 }
 public static ProcessSound? TryCreate(int pid,out string error){
  var sound=new ProcessSound(pid);
  var thread=new Thread(sound.Run){IsBackground=true,Name="process-audio"};
  thread.SetApartmentState(ApartmentState.MTA);
  sound.thread=thread;
  thread.Start();
  if(!sound.ready.Wait(8000)||!sound.ok){
   error=sound.error.Length>0?sound.error:"таймаут активации";
   sound.Dispose();
   return null;
  }
  error="";
  return sound;
 }
 public void Start(){}
 static void WriteFormat(IntPtr format,int rate){
  Marshal.WriteInt16(format,0,1);
  Marshal.WriteInt16(format,2,2);
  Marshal.WriteInt32(format,4,rate);
  Marshal.WriteInt32(format,8,rate*4);
  Marshal.WriteInt16(format,12,4);
  Marshal.WriteInt16(format,14,16);
  Marshal.WriteInt16(format,16,0);
 }
 void Run(){
  IntPtr blob=IntPtr.Zero,spec=IntPtr.Zero,format=IntPtr.Zero,evt=IntPtr.Zero;
  IProcAudioClient? client=null;
  IProcCaptureClient? capture=null;
  try{
   blob=Marshal.AllocHGlobal(12);
   Marshal.WriteInt32(blob,0,1);
   Marshal.WriteInt32(blob,4,pid);
   Marshal.WriteInt32(blob,8,0);
   spec=Marshal.AllocHGlobal(24);
   for(int i=0;i<24;i++)Marshal.WriteByte(spec,i,0);
   Marshal.WriteInt16(spec,0,65);
   Marshal.WriteInt32(spec,8,12);
   Marshal.WriteIntPtr(spec,16,blob);
   var handler=new ProcActivationHandler();
   ActivateAudioInterfaceAsync("VAD\\Process_Loopback",typeof(IProcAudioClient).GUID,spec,handler,out var operation);
   if(!handler.Wait(6000)){error="активация не завершилась (нужна Windows 11 или Windows 10 сборки 20348+)";return;}
   int status=handler.Operation!.GetActivateResult(out int result,out object activated);
   if(status!=0||result!=0||activated==null){error="код активации 0x"+(status!=0?status:result).ToString("X8");return;}
   client=(IProcAudioClient)activated;
   format=Marshal.AllocHGlobal(18);
   int initialized=-1;
   foreach(int rate in new[]{48000,44100}){
    WriteFormat(format,rate);
    initialized=client.Initialize(0,0x00020000|0x00040000,200000,0,format,IntPtr.Zero);
    if(initialized==0){Rate=rate;break;}
   }
   if(initialized!=0){error="Initialize 0x"+initialized.ToString("X8");return;}
   evt=CreateEventW(IntPtr.Zero,false,false,null);
   int bind=client.SetEventHandle(evt);
   if(bind!=0){error="SetEventHandle 0x"+bind.ToString("X8");return;}
   int serviceCode=client.GetService(typeof(IProcCaptureClient).GUID,out object service);
   if(serviceCode!=0){error="GetService 0x"+serviceCode.ToString("X8");return;}
   capture=(IProcCaptureClient)service;
   int started=client.Start();
   if(started!=0){error="Start 0x"+started.ToString("X8");return;}
   ok=true;
   ready.Set();
   while(!stop){
    WaitForSingleObject(evt,200);
    while(!stop){
     if(capture.GetNextPacketSize(out uint size)!=0||size==0)break;
     if(capture.GetBuffer(out IntPtr data,out uint frames,out uint flags,out _,out _)!=0)break;
     int bytes=checked((int)frames*4);
     var buffer=new byte[bytes];
     if((flags&2)==0&&data!=IntPtr.Zero)Marshal.Copy(data,buffer,0,bytes);
     capture.ReleaseBuffer(frames);
     Data?.Invoke(buffer,bytes);
    }
   }
   client.Stop();
  }catch(Exception ex){
   error=ex.GetType().Name+": "+ex.Message;
  }finally{
   ready.Set();
   try{if(capture!=null)Marshal.ReleaseComObject(capture);}catch{}
   try{if(client!=null)Marshal.ReleaseComObject(client);}catch{}
   if(evt!=IntPtr.Zero)CloseHandle(evt);
   if(format!=IntPtr.Zero)Marshal.FreeHGlobal(format);
   if(spec!=IntPtr.Zero)Marshal.FreeHGlobal(spec);
   if(blob!=IntPtr.Zero)Marshal.FreeHGlobal(blob);
  }
 }
 public void Dispose(){
  stop=true;
  try{thread?.Join(2000);}catch{}
 }
}
