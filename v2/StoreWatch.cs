using System.Reflection;
using System.Windows.Threading;
namespace ConsoleLauncher;
public static class StoreWatch{
 static HashSet<string>? known;
 static bool busy,attached;
 public static void Attach(MainWindow window){
  if(attached)return;
  attached=true;
  var refresh=typeof(MainWindow).GetMethod("RefreshGames",BindingFlags.NonPublic|BindingFlags.Instance,null,Type.EmptyTypes,null);
  if(refresh==null)return;
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(20)};
  timer.Tick+=async(_,_)=>{
   if(busy)return;
   busy=true;
   try{
    var ids=await Task.Run(()=>Stores.Scan().Select(item=>item.Id).ToHashSet());
    if(known==null)known=ids;
    else if(!known.SetEquals(ids)){
     known=ids;
     refresh.Invoke(window,null);
    }
   }catch{}
   finally{busy=false;}
  };
  timer.Start();
 }
}
