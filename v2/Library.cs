using System.Text.Json;
using Microsoft.Win32;
namespace ConsoleLauncher;
public sealed record Game(string Id,string Name,bool Installed,long LastPlayed,string Store="Steam",string Launch="",string Args="",string Dir="",string Watch="");
public static class Library{
 static string LocalData=>Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 static string LegacyRoot=>Path.Combine(LocalData,"PCGameLauncher");
 public static readonly string Root=FindRoot();
 public static event Action<string>? Launching;
 static string FindRoot(){
  try{
   var exe=Environment.ProcessPath;
   var dir=string.IsNullOrEmpty(exe)?null:Path.GetDirectoryName(exe);
   if(dir!=null&&string.Equals(Path.GetFileName(dir),"current",StringComparison.OrdinalIgnoreCase)){
    var parent=Path.GetDirectoryName(dir);
    if(parent!=null&&File.Exists(Path.Combine(parent,"Update.exe")))return Path.Combine(parent,"data");
   }
  }catch{}
  return LegacyRoot;
 }
 static Library(){
  Migrate();
 }
 static void MoveAll(string from,string to,bool installFolder){
  foreach(var path in Directory.GetFileSystemEntries(from)){
   var name=Path.GetFileName(path);
   if(installFolder){
    if(name.Equals("data",StringComparison.OrdinalIgnoreCase)||name.Equals("current",StringComparison.OrdinalIgnoreCase)||name.Equals("packages",StringComparison.OrdinalIgnoreCase))continue;
    if(name.StartsWith("Update",StringComparison.OrdinalIgnoreCase)||name.StartsWith(".")||name.StartsWith("sq.",StringComparison.OrdinalIgnoreCase))continue;
    if(name.StartsWith("velopack",StringComparison.OrdinalIgnoreCase)||name.StartsWith("app-",StringComparison.OrdinalIgnoreCase))continue;
    if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))continue;
   }
   var target=Path.Combine(to,name);
   if(File.Exists(target)||Directory.Exists(target))continue;
   try{
    if(Directory.Exists(path))Directory.Move(path,target);
    else File.Move(path,target);
   }catch{}
  }
 }
 static void Migrate(){
  try{
   using var mutex=new Mutex(false,"Local\\PCGameLauncherMigrate");
   bool held=false;
   try{held=mutex.WaitOne(5000);}catch(AbandonedMutexException){held=true;}
   try{
    Directory.CreateDirectory(Root);
    var legacy=LegacyRoot;
    if(!string.Equals(Path.GetFullPath(legacy),Path.GetFullPath(Root),StringComparison.OrdinalIgnoreCase)&&Directory.Exists(legacy)){
     MoveAll(legacy,Root,false);
     try{Directory.Delete(legacy);}catch{}
    }
    var old=Path.Combine(LocalData,"SteamConsoleLauncher");
    if(Directory.Exists(old))MoveAll(old,Root,true);
   }finally{
    if(held){try{mutex.ReleaseMutex();}catch{}}
   }
  }catch{}
 }
 sealed class Saved{public string Id{get;set;}="";public string Name{get;set;}="";public long LastPlayed{get;set;}}
 static string SteamPath()=>Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
 static Dictionary<string,string> Fields(string text){
  var map=new Dictionary<string,string>();
  foreach(var line in text.Split('\n')){
   var parts=line.Split('"');
   if(parts.Length>=4)map.TryAdd(parts[1],parts[3]);
  }
  return map;
 }
 static List<Game> Scan(){
  var steam=SteamPath();
  var folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase){Path.Combine(steam,"steamapps")};
  var vdf=Path.Combine(steam,"steamapps","libraryfolders.vdf");
  if(File.Exists(vdf)){
   foreach(var line in File.ReadAllText(vdf).Split('\n')){
    var parts=line.Split('"');
    if(parts.Length>=4&&parts[1]=="path")folders.Add(Path.Combine(parts[3].Replace("\\\\","\\"),"steamapps"));
   }
  }
  var result=new List<Game>();
  foreach(var folder in folders){
   try{
    if(!Directory.Exists(folder))continue;
    foreach(var manifest in Directory.GetFiles(folder,"appmanifest_*.acf")){
     try{
      var fields=Fields(File.ReadAllText(manifest));
      if(fields.TryGetValue("appid",out var id)&&fields.TryGetValue("StateFlags",out var rawFlags)&&int.TryParse(rawFlags,out var flags)&&(flags&4)!=0){
       result.Add(new Game(id,fields.TryGetValue("name",out var name)?name:id,true,0));
      }
     }catch(IOException){}catch(UnauthorizedAccessException){}
    }
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  return result;
 }
 public static bool IsInstalled(string id)=>Scan().Any(item=>item.Id==id);
 static async Task<Dictionary<string,long>> FirstSeen(List<string> ids,int ownedCount){
  var file=Path.Combine(Root,"first_seen.json");
  Dictionary<string,long>? known=null;
  try{if(File.Exists(file))known=JsonSerializer.Deserialize<Dictionary<string,long>>(await File.ReadAllTextAsync(file));}catch{}
  bool baseline=known==null;
  if(baseline&&ownedCount==0)return new Dictionary<string,long>();
  known??=new Dictionary<string,long>();
  var fresh=ids.Where(id=>!known.ContainsKey(id)).ToList();
  if(fresh.Count==0)return known;
  long stamp=baseline||fresh.Count>15?0:DateTimeOffset.UtcNow.ToUnixTimeSeconds();
  foreach(var id in fresh)known[id]=stamp;
  try{
   Directory.CreateDirectory(Root);
   await File.WriteAllTextAsync(file,JsonSerializer.Serialize(known));
  }catch{}
  return known;
 }
 static string NormName(string text)=>new string(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
 static string EpicItem(string launch){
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
 public static async Task<List<Game>> Load(){
  bool signedOut=!Accounts.SteamStatus().Linked;
  var local=signedOut?new List<Game>():await Task.Run(Scan);
  var steamLast=signedOut?new Dictionary<string,long>():await Task.Run(Stats.LastPlayedAll);
  var saved=new List<Saved>();
  var file=Path.Combine(Root,"library.json");
  if(!signedOut&&File.Exists(file)){
   try{saved=JsonSerializer.Deserialize<List<Saved>>(await File.ReadAllTextAsync(file),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??new List<Saved>();}catch(JsonException){}
  }
  var played=new Dictionary<string,long>();
  var playedFile=Path.Combine(Root,"last_played.json");
  if(File.Exists(playedFile)){
   try{played=JsonSerializer.Deserialize<Dictionary<string,long>>(await File.ReadAllTextAsync(playedFile))??new Dictionary<string,long>();}catch(JsonException){}
  }
  var savedLast=new Dictionary<string,long>();
  foreach(var item in saved)savedLast[item.Id]=Math.Max(item.LastPlayed,savedLast.TryGetValue(item.Id,out var before)?before:0);
  var installed=local.Select(item=>item.Id).ToHashSet();
  var owned=signedOut?new List<(string Id,string Name)>():await OwnedGames.Get();
  var all=saved.Select(item=>new Game(item.Id,item.Name,false,0)).Concat(owned.Select(item=>new Game(item.Id,item.Name,false,0))).Concat(local).ToList();
  var ids=all.Where(item=>item.Id.Length>0&&item.Id!="228980").Select(item=>item.Id).Distinct().ToList();
  var firstSeen=await FirstSeen(ids,owned.Count);
  var steamGames=all
   .Where(item=>item.Id.Length>0&&item.Id!="228980")
   .GroupBy(item=>item.Id)
   .Select(group=>{
    long fromSaved=savedLast.TryGetValue(group.Key,out var savedStamp)?savedStamp:0;
    long fromPlayed=played.TryGetValue(group.Key,out var playedStamp)?playedStamp:0;
    long fromSteam=steamLast.TryGetValue(group.Key,out var steamStamp)?steamStamp:0;
    long last=Math.Max(fromSaved,Math.Max(fromPlayed,fromSteam));
    bool isInstalled=installed.Contains(group.Key);
    long added=firstSeen.TryGetValue(group.Key,out var seenStamp)?seenStamp:0;
    long order=isInstalled?last:Math.Max(last,added);
    return new Game(group.Key,group.Last().Name,isInstalled,order);
   })
   .ToList();
  var extra=await Task.Run(Stores.Scan);
  foreach(var item in steamGames)Art.Names[item.Id]=item.Name;
  foreach(var item in extra)Art.Names[item.Id]=item.Name;
  var others=extra.Select(item=>item with{LastPlayed=Math.Max(item.LastPlayed,played.TryGetValue(item.Id,out var lastStamp)?lastStamp:0)});
  var haveIds=extra.Select(item=>item.Id).ToHashSet();
  var haveNames=extra.Select(item=>item.Store+"|"+NormName(item.Name)).ToHashSet();
  var haveEpicItems=extra.Select(item=>EpicItem(item.Launch)).Where(item=>item.Length>0).ToHashSet();
  var storeOwned=new List<Game>();
  try{
   foreach(var item in StoreAccounts.Get()){
    var asGame=new Game(item.Id,item.Name,false,0,item.Store,item.Launch);
    try{
     if(item.Image.Length>0)StoreInfo.PrefetchImage(asGame,item.Image);
     else if(item.Store=="GOG")StoreInfo.Prefetch(new[]{asGame});
    }catch{}
    var epicItem=EpicItem(item.Launch);
    bool already=haveIds.Contains(item.Id)||haveNames.Contains(item.Store+"|"+NormName(item.Name))||(epicItem.Length>0&&haveEpicItems.Contains(epicItem));
    if(already||!haveIds.Add(item.Id))continue;
    Art.Names[item.Id]=item.Name;
    storeOwned.Add(asGame);
   }
  }catch{}
  return steamGames.Concat(others).Concat(storeOwned)
   .OrderByDescending(item=>item.LastPlayed)
   .ThenBy(item=>item.Name)
   .ToList();
 }
 public static void RecordPlayed(string id){
  try{
   if(id.Length>0&&id.All(char.IsDigit)&&!IsInstalled(id))return;
   if(id.Length>0&&!id.All(char.IsDigit)&&!Stores.Known.Any(item=>item.Id==id))return;
   var file=Path.Combine(Root,"last_played.json");
   var map=new Dictionary<string,long>();
   if(File.Exists(file))map=JsonSerializer.Deserialize<Dictionary<string,long>>(File.ReadAllText(file))??new Dictionary<string,long>();
   map[id]=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
   Directory.CreateDirectory(Root);
   File.WriteAllText(file,JsonSerializer.Serialize(map));
  }catch{}
  try{Launching?.Invoke(id);}catch{}
 }
}
