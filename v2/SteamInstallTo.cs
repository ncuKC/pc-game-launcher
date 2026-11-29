using System.Text;
namespace ConsoleLauncher;
public static class SteamInstallTo{
 public static List<(string Folder,string Label)> Targets(){
  var list=new List<(string,string)>();
  try{
   foreach(var folder in SteamUninstall.Folders()){
    var root=Path.GetPathRoot(folder)??folder;
    string free="";
    try{
     var drive=new DriveInfo(root);
     if(drive.IsReady)free=" — свободно "+(drive.AvailableFreeSpace/1073741824L)+" ГБ";
    }catch{}
    list.Add((folder,root.TrimEnd('\\')+free));
   }
  }catch{}
  return list;
 }
 static string Clean(string name,string id){
  var bad=Path.GetInvalidFileNameChars().Concat(new[]{'\u2122','\u00ae','\u00a9'}).ToHashSet();
  var builder=new StringBuilder();
  foreach(var ch in name)if(!bad.Contains(ch))builder.Append(ch);
  var text=builder.ToString().Trim().TrimEnd('.');
  return text.Length>0?text:id;
 }
 static string Quote(string text)=>text.Replace("\\","\\\\").Replace("\"","");
 public static (bool Ok,string Message) Prepare(string id,string name,string folder){
  try{
   if(id.Length==0||!id.All(char.IsDigit))return (false,"Неверный номер игры.");
   if(SteamUninstall.ManifestExists(id))return (false,"У Steam уже есть запись об этой игре. Устанавливайте в обычном порядке.");
   Directory.CreateDirectory(folder);
   var dir=Clean(name,id);
   var text=new StringBuilder();
   text.AppendLine("\"AppState\"");
   text.AppendLine("{");
   text.AppendLine("\t\"appid\"\t\t\""+id+"\"");
   text.AppendLine("\t\"Universe\"\t\t\"1\"");
   text.AppendLine("\t\"name\"\t\t\""+Quote(name)+"\"");
   text.AppendLine("\t\"StateFlags\"\t\t\"1026\"");
   text.AppendLine("\t\"installdir\"\t\t\""+Quote(dir)+"\"");
   text.AppendLine("\t\"LastUpdated\"\t\t\"0\"");
   text.AppendLine("\t\"SizeOnDisk\"\t\t\"0\"");
   text.AppendLine("\t\"buildid\"\t\t\"0\"");
   text.AppendLine("\t\"AutoUpdateBehavior\"\t\t\"0\"");
   text.AppendLine("}");
   File.WriteAllText(Path.Combine(folder,"appmanifest_"+id+".acf"),text.ToString(),new UTF8Encoding(false));
   return (true,"Манифест создан: "+folder);
  }catch(Exception ex){
   return (false,"Не удалось подготовить установку: "+ex.Message);
  }
 }
}
