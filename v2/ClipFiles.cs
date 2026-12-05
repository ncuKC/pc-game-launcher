using System.Text.RegularExpressions;
namespace ConsoleLauncher;
public static class ClipFiles{
 static readonly Regex ClipDir=new(@"^clip_",RegexOptions.IgnoreCase);
 public static string Target(Recording recording){
  try{
   if(recording.Clip){
    var up=new DirectoryInfo(recording.Dir);
    for(int level=0;level<4&&up!=null;level++){
     if(ClipDir.IsMatch(up.Name))return up.FullName;
     up=up.Parent;
    }
   }
  }catch{}
  return recording.Dir;
 }
 public static (bool Ok,string Message) Delete(Recording recording){
  try{
   var target=Target(recording);
   if(!Directory.Exists(target))return (true,"Уже удалено.");
   if(DateTime.Now-Directory.GetLastWriteTime(recording.Dir)<TimeSpan.FromSeconds(20))return (false,"Эта запись сейчас идёт. Дождитесь конца игры.");
   long size=Storage.Size(target);
   Directory.Delete(target,true);
   return (true,"Удалено, освобождено "+Storage.Format(size)+".");
  }catch(Exception ex){return (false,"Не удалось удалить: "+ex.Message);}
 }
}
