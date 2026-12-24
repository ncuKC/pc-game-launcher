using System.Text.Json;
namespace ConsoleLauncher;
public static class EpicProgress{
 static readonly object Gate=new();
 static readonly Dictionary<string,long> Done=new(),Totals=new();
 static readonly Dictionary<string,DateTime> SizedAt=new(),TotalAt=new();
 static readonly HashSet<string> Sizing=new(),Logged=new();
 static string ItemOf(string launch){
  try{
   const string prefix="com.epicgames.launcher://apps/";
   if(!launch.StartsWith(prefix))return "";
   var rest=launch.Substring(prefix.Length);
   var query=rest.IndexOf('?');
   if(query>=0)rest=rest.Substring(0,query);
   var parts=rest.Split(new[]{"%3A","%3a",":"},StringSplitOptions.None);
   return parts.Length>=3?parts[1]:"";
  }catch{return "";}
 }
 static void Log(string text){
  try{
   Directory.CreateDirectory(Library.Root);
   var file=Path.Combine(Library.Root,"stores.log");
   if(File.Exists(file)&&new FileInfo(file).Length>100000)File.Delete(file);
   File.AppendAllText(file,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  загрузка Epic: "+text+"\n");
  }catch{}
 }
 static long Largest(JsonElement record){
  long best=0;
  try{
   foreach(var property in record.EnumerateObject()){
    if(property.Name.IndexOf("size",StringComparison.OrdinalIgnoreCase)<0)continue;
    long number=0;
    if(property.Value.ValueKind==JsonValueKind.Number)property.Value.TryGetInt64(out number);
    else if(property.Value.ValueKind==JsonValueKind.String)long.TryParse(property.Value.GetString(),out number);
    if(number>best)best=number;
   }
  }catch{}
  return best;
 }
 static long FindTotal(Game game){
  long found=0;
  var item=ItemOf(game.Launch);
  try{
   var manifests=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"Epic","EpicGamesLauncher","Data","Manifests");
   if(item.Length>0&&Directory.Exists(manifests)){
    foreach(var file in Directory.GetFiles(manifests,"*.item")){
     try{
      using var doc=JsonDocument.Parse(File.ReadAllText(file));
      var root=doc.RootElement;
      if(root.TryGetProperty("CatalogItemId",out var id)&&id.ValueKind==JsonValueKind.String&&id.GetString()==item)found=Math.Max(found,Largest(root));
     }catch{}
    }
   }
  }catch{}
  try{
   var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
   var file=Path.Combine(local,"com.epicgames.eglv2","installations.jsonl");
   if(File.Exists(file)){
    using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
    using var reader=new StreamReader(stream);
    string? line;
    while((line=reader.ReadLine())!=null){
     try{
      using var doc=JsonDocument.Parse(line);
      var root=doc.RootElement;
      string Text(string name)=>root.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString()??"":"";
      bool same=(item.Length>0&&Text("itemId")==item)||(Text("dir").Length>0&&string.Equals(Text("dir").TrimEnd('\\','/'),game.Dir.TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase));
      if(!same)continue;
      found=Math.Max(found,Largest(root));
      lock(Gate){
       if(Logged.Add(game.Id))Log(game.Name+": поля записи установки: "+string.Join(", ",root.EnumerateObject().Select(property=>{var value=property.Value.ToString();return property.Name+"="+(value.Length>60?value.Substring(0,60):value);})));
      }
     }catch{}
    }
   }
  }catch{}
  return found;
 }
 public static (long Done,long Total) Get(Game game){
  long done,total;
  bool size=false,find=false;
  lock(Gate){
   Done.TryGetValue(game.Id,out done);
   Totals.TryGetValue(game.Id,out total);
   if(!Sizing.Contains(game.Id)&&(!SizedAt.TryGetValue(game.Id,out var at)||(DateTime.Now-at).TotalSeconds>4)){Sizing.Add(game.Id);size=true;}
   if(total<=0&&(!TotalAt.TryGetValue(game.Id,out var tried)||(DateTime.Now-tried).TotalSeconds>30)){TotalAt[game.Id]=DateTime.Now;find=true;}
  }
  if(find){
   var value=FindTotal(game);
   if(value>0){lock(Gate)Totals[game.Id]=value;total=value;}
  }
  if(size){
   var folder=game.Dir;
   var id=game.Id;
   _=Task.Run(()=>{
    long sum=0;
    try{
     foreach(var file in new DirectoryInfo(folder).EnumerateFiles("*",SearchOption.AllDirectories)){
      try{sum+=file.Length;}catch{}
     }
    }catch{}
    lock(Gate){Done[id]=sum;SizedAt[id]=DateTime.Now;Sizing.Remove(id);}
   });
  }
  return (done,total);
 }
}
