using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace ConsoleLauncher;
public static class DownloadView{
 public static void Attach(MainWindow window){
  var flags=BindingFlags.NonPublic|BindingFlags.Instance;
  var type=typeof(MainWindow);
  var expanded=type.GetField("downloadExpanded",flags);
  var text=type.GetField("downloadText",flags);
  var list=type.GetField("downloadList",flags);
  if(expanded==null||text==null||list==null)return;
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
  timer.Tick+=(_,_)=>{
   try{
    expanded.SetValue(window,true);
    if(text.GetValue(window) is TextBlock title){
     title.FontSize=17;
     title.TextWrapping=TextWrapping.Wrap;
     title.TextTrimming=TextTrimming.None;
    }
    if(list.GetValue(window) is StackPanel panel){
     foreach(var child in panel.Children){
      if(child is TextBlock block){
       block.FontSize=16;
       block.TextWrapping=TextWrapping.Wrap;
       block.TextTrimming=TextTrimming.None;
      }
     }
    }
   }catch{}
  };
  timer.Start();
 }
}
