using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
namespace ConsoleLauncher;
public static class BackMenu{
 static MainWindow? window;
 static readonly BindingFlags Instance=BindingFlags.NonPublic|BindingFlags.Instance;
 static object? Read(string name){
  try{return typeof(MainWindow).GetField(name,Instance)?.GetValue(window);}catch{return null;}
 }
 static bool Flag(string name)=>Read(name) is true;
 static bool IsOpen(string name){
  try{
   var item=Read(name);
   return item?.GetType().GetProperty("IsOpen")?.GetValue(item) is true;
  }catch{return false;}
 }
 static int Where(){
  if(window==null)return -1;
  if(Flag("splashing")||Flag("saver")||Flag("inDetails"))return -1;
  if(IsOpen("web")||IsOpen("keyboard")||IsOpen("popup")||IsOpen("menu"))return -1;
  return Read("tab") is int tab?tab:-1;
 }
 static void Back(){
  var tab=Where();
  if(tab!=0&&tab!=2)return;
  window!.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
   try{
    if(Where()!=tab)return;
    var type=typeof(MainWindow);
    if(tab==0)type.GetMethod("Press",Instance)?.Invoke(window,new object[]{6});
    else type.GetMethod("SelectTab",Instance)?.Invoke(window,new object[]{0});
   }catch{}
  }));
 }
 public static void Attach(MainWindow target){
  if(window!=null)return;
  window=target;
  Gamepad.Pressed+=code=>{if(code==1)Back();};
  EventManager.RegisterClassHandler(typeof(MainWindow),Keyboard.PreviewKeyDownEvent,new KeyEventHandler((_,e)=>{if(e.Key==Key.Back)Back();}));
 }
}
