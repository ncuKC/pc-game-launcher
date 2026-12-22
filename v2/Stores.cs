using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;
namespace ConsoleLauncher;
public static class Stores{
 public static readonly string OwnDir=Path.Combine(Library.Root,"Own");
 public static readonly ConcurrentDictionary<string,string> ArtPath=new();
 public static List<Game> Known=new();
 static string lastEpicLog="";
 static string Safe(string text)=>new string(text.Select(c=>char.IsLetterOrDigit(c)?c:'_').ToArray());
 public static List<Game> Scan(){
  var list=new List<Game>();
  try{list.AddRange(Epic());}catch{}
  try{list.AddRange(Gog());}catch{}
  try{list.AddRange(Own());}catch{}
  Known=list;
  try{StoreInfo.Prefetch(list);}catch{}
  return list;
 }
 static void EpicLog(List<string> notes){
  try{
   var text=string.Join("\n",notes);
   if(text==lastEpicLog)return;
   lastEpicLog=text;
   Directory.CreateDirectory(Library.Root);
   var file=Path.Combine(Library.Root,"stores.log");
   if(File.Exists(file)&&new FileInfo(file).Length>100000)File.Delete(file);
   File.AppendAllText(file,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  Epic, установленные игры:\n"+text+"\n");
  }catch{}
 }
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
 static List<Game> Epic(){
  var list=new List<Game>();
  var notes=new List<string>();
  var byItem=new Dictionary<string,OwnedItem>();
  try{
   foreach(var owned in StoreAccounts.Get()){
    if(owned.Store!="Epic Games")continue;
    var key=ItemOf(owned.Launch);
    if(key.Length>0)byItem[key]=owned;
   }
  }catch{}
  var common=Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
  var dir=Path.Combine(common,"Epic","EpicGamesLauncher","Data","Manifests");
  if(!Directory.Exists(dir))notes.Add("папка манифестов не найдена: "+dir);
  else{
   foreach(var file in Directory.GetFiles(dir,"*.item")){
    string label=Path.GetFileName(file);
    try{
     using var doc=JsonDocument.Parse(File.ReadAllText(file));
     var root=doc.RootElement;
     string Text(string field)=>root.TryGetProperty(field,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString()??"":"";
     var app=Text("AppName");
     var name=Text("DisplayName");
     var main=Text("MainGameAppName");
     var exe=Text("LaunchExecutable");
     var location=Text("InstallLocation");
     var space=Text("CatalogNamespace");
     var item=Text("CatalogItemId");
     label=app+" | "+name+" | "+location;
     bool incomplete=root.TryGetProperty("bIsIncompleteInstall",out var flag)&&flag.ValueKind==JsonValueKind.True;
     bool mine=item.Length>0&&byItem.ContainsKey(item);
     if(app.Length==0){notes.Add(label+" — пропущен: нет имени");continue;}
     if(name.Length==0&&mine)name=byItem[item].Name;
     if(name.Length==0){notes.Add(label+" — пропущен: нет названия");continue;}
     if(incomplete){notes.Add(label+" — пропущен: установка не завершена");continue;}
     if(!mine){
      if(exe.Length==0){notes.Add(label+" — пропущен: нет исполняемого файла");continue;}
      if(main.Length>0&&main!=app){notes.Add(label+" — пропущен: дополнение к «"+main+"»");continue;}
     }
     if(location.Length==0||!Directory.Exists(location)){notes.Add(label+" — пропущен: папки нет");continue;}
     var path=space.Length>0&&item.Length>0?space+"%3A"+item+"%3A"+app:app;
     var id=mine?byItem[item].Id:"epic_"+Safe(app);
     if(list.Any(game=>game.Id==id))continue;
     list.Add(new Game(id,name,true,0,"Epic Games","com.epicgames.launcher://apps/"+path+"?action=launch&silent=true","",location,location));
     notes.Add(label+" — установлена, id "+id+(mine?" (совпала с библиотекой)":""));
    }catch(Exception ex){notes.Add(label+" — ошибка чтения: "+ex.Message);}
   }
  }
  try{
   var dat=Path.Combine(common,"Epic","UnrealEngineLauncher","LauncherInstalled.dat");
   if(File.Exists(dat)){
    using var doc=JsonDocument.Parse(File.ReadAllText(dat));
    if(doc.RootElement.TryGetProperty("InstallationList",out var installs)&&installs.ValueKind==JsonValueKind.Array){
     foreach(var entry in installs.EnumerateArray()){
      string Text(string field)=>entry.TryGetProperty(field,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString()??"":"";
      var item=Text("ItemId");
      var location=Text("InstallLocation");
      if(item.Length==0||!byItem.TryGetValue(item,out var owned))continue;
      if(list.Any(game=>game.Id==owned.Id))continue;
      if(location.Length==0||!Directory.Exists(location)){notes.Add("LauncherInstalled.dat: "+owned.Name+" — папки нет ("+location+")");continue;}
      list.Add(new Game(owned.Id,owned.Name,true,0,"Epic Games",owned.Launch,"",location,location));
      notes.Add("LauncherInstalled.dat: "+owned.Name+" — установлена, id "+owned.Id);
     }
    }
   }else notes.Add("LauncherInstalled.dat не найден");
  }catch(Exception ex){notes.Add("LauncherInstalled.dat: ошибка "+ex.Message);}
  notes.Add("игр в библиотеке Epic: "+byItem.Count+", опознано установленных: "+list.Count);
  EpicLog(notes);
  return list;
 }
 static List<Game> Gog(){
  var list=new List<Game>();
  using var games=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games")??Registry.LocalMachine.OpenSubKey(@"SOFTWARE\GOG.com\Games");
  if(games==null)return list;
  foreach(var sub in games.GetSubKeyNames()){
   try{
    using var key=games.OpenSubKey(sub);
    if(key==null)continue;
    var id=key.GetValue("gameID") as string??sub;
    var name=key.GetValue("gameName") as string??"";
    var path=key.GetValue("path") as string??"";
    var exe=key.GetValue("exe") as string??"";
    var args=key.GetValue("launchParam") as string??"";
    var depends=key.GetValue("dependsOn") as string??"";
    if(name.Length==0||exe.Length==0||depends.Length>0)continue;
    if(!Path.IsPathRooted(exe))exe=Path.Combine(path,exe);
    if(!File.Exists(exe))continue;
    list.Add(new Game("gog_"+Safe(id),name,true,0,"GOG",exe,args,path,path));
   }catch{}
  }
  return list;
 }
 static bool IsSystemFolder(string folder){
  var windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
  return folder.Length<=3||folder.StartsWith(windows,StringComparison.OrdinalIgnoreCase);
 }
 static string ShortcutTarget(string path){
  try{
   var type=Type.GetTypeFromProgID("WScript.Shell");
   if(type==null)return "";
   dynamic shell=Activator.CreateInstance(type)!;
   dynamic link=shell.CreateShortcut(path);
   string target=link.TargetPath;
   return target??"";
  }catch{return "";}
 }
 static List<Game> Own(){
  var list=new List<Game>();
  Directory.CreateDirectory(OwnDir);
  var allowed=new[]{".lnk",".exe",".url",".bat"};
  foreach(var file in Directory.GetFiles(OwnDir)){
   var ext=Path.GetExtension(file).ToLowerInvariant();
   if(!allowed.Contains(ext))continue;
   var name=Path.GetFileNameWithoutExtension(file);
   var id="own_"+Safe(name);
   foreach(var imageExt in new[]{".png",".jpg",".jpeg"}){
    var image=Path.Combine(OwnDir,name+imageExt);
    if(File.Exists(image)){ArtPath[id]=image;break;}
   }
   string watch="";
   try{
    string? folder=null;
    if(ext==".exe")folder=Path.GetDirectoryName(file);
    else if(ext==".lnk"){
     var target=ShortcutTarget(file);
     if(target.Length>0&&File.Exists(target))folder=Path.GetDirectoryName(target);
    }
    if(!string.IsNullOrEmpty(folder)&&!IsSystemFolder(folder))watch=folder;
   }catch{}
   list.Add(new Game(id,name,true,0,"Свои",file,"",OwnDir,watch));
  }
  return list;
 }
 public static void Start(Game game){
  try{
   if(!game.Installed){
    StoreClient.Open(game);
    return;
   }
   var info=new ProcessStartInfo(game.Launch){UseShellExecute=true};
   if(game.Args.Length>0)info.Arguments=game.Args;
   if(game.Dir.Length>0&&Directory.Exists(game.Dir))info.WorkingDirectory=game.Dir;
   Process.Start(info);
  }catch{}
 }
 public static void OpenOwn(){
  try{
   Directory.CreateDirectory(OwnDir);
   Process.Start(new ProcessStartInfo(OwnDir){UseShellExecute=true});
  }catch{}
 }
}
