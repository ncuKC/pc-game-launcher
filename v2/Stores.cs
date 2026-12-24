using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;
namespace ConsoleLauncher;
public static class Stores{
 sealed record EgHit(string Folder,string App,string Item,string Space);
 public static readonly string OwnDir=Path.Combine(Library.Root,"Own");
 public static readonly ConcurrentDictionary<string,string> ArtPath=new();
 public static List<Game> Known=new();
 public static List<Game> Pending=new();
 static string lastEpicLog="";
 static DateTime deepAt=DateTime.MinValue;
 static List<EgHit> deepCache=new();
 static string Safe(string text)=>new string(text.Select(c=>char.IsLetterOrDigit(c)?c:'_').ToArray());
 static bool Downloading(string folder){
  try{
   var pending=Path.Combine(folder,".egstore","Pending");
   return Directory.Exists(pending)&&Directory.EnumerateFileSystemEntries(pending).Any();
  }catch{return false;}
 }
 public static List<Game> Scan(){
  var list=new List<Game>();
  var waiting=new List<Game>();
  try{
   var notes=new List<string>();
   foreach(var game in Epic()){
    if(Downloading(game.Dir)){
     notes.Add(game.Name+" — ещё загружается (.egstore\\Pending), в список установленных не включена");
     waiting.Add(game);
     continue;
    }
    list.Add(game);
   }
   if(notes.Count>0)EpicLog(notes);
  }catch{}
  Pending=waiting;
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
 static string EpicAppData(){
  foreach(var path in new[]{@"SOFTWARE\WOW6432Node\Epic Games\EpicGamesLauncher",@"SOFTWARE\Epic Games\EpicGamesLauncher"}){
   try{
    using var key=Registry.LocalMachine.OpenSubKey(path);
    if(key?.GetValue("AppDataPath") is string value&&value.Length>0)return value;
   }catch{}
  }
  return "";
 }
 static string HandlerCommand(){
  try{
   using var key=Registry.ClassesRoot.OpenSubKey(@"com.epicgames.launcher\shell\open\command");
   return key?.GetValue("") as string??"";
  }catch{return "";}
 }
 static string HandlerRoot(){
  try{
   var command=HandlerCommand();
   if(command.Length==0)return "";
   var exe=command.StartsWith("\"")?command.Substring(1,Math.Max(0,command.IndexOf('"',1)-1)):command.Split(' ')[0];
   var marker="\\Epic Games\\";
   int index=exe.IndexOf(marker,StringComparison.OrdinalIgnoreCase);
   if(index<0)return "";
   var root=exe.Substring(0,index+marker.Length-1);
   return Directory.Exists(root)?root:"";
  }catch{return "";}
 }
 static void Diagnose(List<string> notes,string common){
  try{
   var epic=Path.Combine(common,"Epic");
   if(!Directory.Exists(epic))notes.Add("ProgramData\\Epic: папки нет или нет доступа");
   else notes.Add("ProgramData\\Epic: "+string.Join(", ",Directory.GetDirectories(epic).Select(item=>Path.GetFileName(item))));
  }catch(Exception ex){notes.Add("ProgramData\\Epic: ошибка "+ex.Message);}
  var handler=HandlerCommand();
  notes.Add("обработчик com.epicgames.launcher: "+(handler.Length>0?handler:"не зарегистрирован"));
  try{
   foreach(var name in new[]{"EpicGamesLauncher","EpicWebHelper"}){
    foreach(var process in Process.GetProcessesByName(name)){
     try{notes.Add("процесс "+name+": "+process.MainModule?.FileName);}
     catch(Exception ex){notes.Add("процесс "+name+" запущен (путь недоступен: "+ex.Message+")");}
     finally{process.Dispose();}
     break;
    }
   }
  }catch{}
  try{notes.Add("локальные диски: "+string.Join(", ",DriveInfo.GetDrives().Where(item=>item.DriveType==DriveType.Fixed).Select(item=>item.Name)));}catch{}
 }
 static void FromNewClient(Dictionary<string,OwnedItem> byItem,List<Game> list,List<string> notes){
  try{
   var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
   var file=Path.Combine(local,"com.epicgames.eglv2","installations.jsonl");
   if(!File.Exists(file))notes.Add("новый клиент: installations.jsonl не найден ("+file+")");
   else{
    var latest=new Dictionary<string,JsonElement>();
    using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
    using(var reader=new StreamReader(stream)){
     string? line;
     while((line=reader.ReadLine())!=null){
      try{
       using var doc=JsonDocument.Parse(line);
       if(doc.RootElement.ValueKind==JsonValueKind.Object&&doc.RootElement.TryGetProperty("installationId",out var idValue)&&idValue.ValueKind==JsonValueKind.String)latest[idValue.GetString()??""]=doc.RootElement.Clone();
      }catch{}
     }
    }
    notes.Add("новый клиент: записей об установках: "+latest.Count);
    foreach(var record in latest.Values){
     string Text(string field)=>record.TryGetProperty(field,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString()??"":"";
     if(record.TryGetProperty("deleted",out var deleted)&&deleted.ValueKind!=JsonValueKind.False&&deleted.ValueKind!=JsonValueKind.Null)continue;
     if(!(record.TryGetProperty("complete",out var complete)&&complete.ValueKind==JsonValueKind.True))continue;
     if(Text("parentInstallationId").Length>0)continue;
     var dir=Text("dir");
     var item=Text("itemId");
     var space=Text("namespace");
     var artifact=Text("artifactId");
     if(dir.Length==0||!Directory.Exists(dir)){notes.Add("новый клиент: "+item+" — папки нет ("+dir+")");continue;}
     OwnedItem? owned=null;
     if(item.Length>0&&byItem.TryGetValue(item,out var found))owned=found;
     if(owned==null)continue;
     if(list.Any(game=>game.Id==owned.Id))continue;
     list.Add(new Game(owned.Id,owned.Name,true,0,"Epic Games",owned.Launch,"",dir,dir));
     notes.Add("новый клиент: "+owned.Name+" — установлена, "+dir+", id "+owned.Id);
    }
   }
  }catch(Exception ex){notes.Add("новый клиент: ошибка "+ex.Message);}
  try{
   using var root=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall");
   if(root==null)return;
   foreach(var name in root.GetSubKeyNames()){
    if(!name.StartsWith("EpicGames-",StringComparison.OrdinalIgnoreCase))continue;
    try{
     using var key=root.OpenSubKey(name);
     if(key==null)continue;
     var location=key.GetValue("InstallLocation") as string??"";
     var display=key.GetValue("DisplayName") as string??"";
     var appId=key.GetValue("EpicAppId") as string??"";
     var parts=appId.Split(':');
     var item=parts.Length>=3?parts[1]:"";
     if(location.Length==0||!Directory.Exists(location)){notes.Add("реестр: "+name+" — папки нет ("+location+")");continue;}
     OwnedItem? owned=null;
     if(item.Length>0&&byItem.TryGetValue(item,out var found))owned=found;
     var id=owned!=null?owned.Id:"epic_"+Safe(parts.Length>=3?parts[2]:name);
     if(list.Any(game=>game.Id==id))continue;
     var title=owned!=null?owned.Name:display;
     if(title.Length==0)continue;
     var launch=owned!=null?owned.Launch:(parts.Length>=3?"com.epicgames.launcher://apps/"+parts[0]+"%3A"+parts[1]+"%3A"+parts[2]+"?action=launch&silent=true":"");
     if(launch.Length==0)continue;
     list.Add(new Game(id,title,true,0,"Epic Games",launch,"",location,location));
     notes.Add("реестр: "+title+" — установлена, "+location+", id "+id);
    }catch{}
   }
  }catch(Exception ex){notes.Add("реестр удаления: ошибка "+ex.Message);}
 }
 static bool Probe(string folder,List<EgHit> found){
  try{
   var store=Path.Combine(folder,".egstore");
   if(!Directory.Exists(store))return false;
   foreach(var file in Directory.GetFiles(store,"*.mancpn")){
    using var doc=JsonDocument.Parse(File.ReadAllText(file));
    var root=doc.RootElement;
    string Text(string name)=>root.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString()??"":"";
    var app=Text("AppName");
    var item=Text("CatalogItemId");
    if(app.Length>0||item.Length>0){
     found.Add(new EgHit(folder,app,item,Text("CatalogNamespace")));
     return true;
    }
   }
  }catch{}
  return false;
 }
 static List<EgHit> DeepScan(){
  if((DateTime.Now-deepAt).TotalMinutes<3)return deepCache;
  var found=new List<EgHit>();
  try{
   var skip=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"Windows","Program Files","Program Files (x86)","ProgramData","Users","System Volume Information","Recovery","PerfLogs"};
   var extra=HandlerRoot();
   var home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
   foreach(var drive in DriveInfo.GetDrives()){
    try{
     if(drive.DriveType!=DriveType.Fixed||!drive.IsReady)continue;
     var root=drive.RootDirectory.FullName;
     var places=new List<string>{root,Path.Combine(root,"Games"),Path.Combine(root,"Program Files","Epic Games"),Path.Combine(root,"Program Files (x86)","Epic Games"),Path.Combine(root,"Epic Games"),Path.Combine(root,"Games","Epic Games")};
     if(extra.Length>0&&extra.StartsWith(root,StringComparison.OrdinalIgnoreCase))places.Add(extra);
     if(home.Length>0&&home.StartsWith(root,StringComparison.OrdinalIgnoreCase))places.Add(Path.Combine(home,"Epic Games"));
     foreach(var place in places){
      if(!Directory.Exists(place))continue;
      string[] children;
      try{children=Directory.GetDirectories(place);}catch{continue;}
      foreach(var child in children){
       var childName=Path.GetFileName(child);
       if(place==root&&(skip.Contains(childName)||childName.StartsWith("$")))continue;
       if(Probe(child,found))continue;
       try{
        foreach(var grand in Directory.GetDirectories(child))Probe(grand,found);
       }catch{}
      }
     }
    }catch{}
   }
  }catch{}
  deepAt=DateTime.Now;
  deepCache=found;
  return found;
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
  var appData=EpicAppData();
  notes.Add("путь данных Epic из реестра: "+(appData.Length>0?appData:"не найден"));
  var dirs=new List<string>{Path.Combine(common,"Epic","EpicGamesLauncher","Data","Manifests")};
  if(appData.Length>0)dirs.Add(Path.Combine(appData,"Manifests"));
  foreach(var dir in dirs.Distinct(StringComparer.OrdinalIgnoreCase)){
   if(!Directory.Exists(dir)){notes.Add("папки манифестов нет: "+dir);continue;}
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
   var dats=new List<string>{Path.Combine(common,"Epic","UnrealEngineLauncher","LauncherInstalled.dat")};
   if(appData.Length>0)dats.Add(Path.GetFullPath(Path.Combine(appData,"..","..","UnrealEngineLauncher","LauncherInstalled.dat")));
   var dat=dats.Distinct(StringComparer.OrdinalIgnoreCase).FirstOrDefault(File.Exists);
   if(dat!=null){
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
  FromNewClient(byItem,list,notes);
  try{
   foreach(var hit in DeepScan()){
    OwnedItem? owned=null;
    if(hit.Item.Length>0&&byItem.TryGetValue(hit.Item,out var found))owned=found;
    var id=owned!=null?owned.Id:"epic_"+Safe(hit.App.Length>0?hit.App:hit.Item);
    if(list.Any(game=>game.Id==id))continue;
    var name=owned!=null?owned.Name:Path.GetFileName(hit.Folder.TrimEnd('\\'));
    var launch=owned!=null?owned.Launch:"com.epicgames.launcher://apps/"+hit.Space+"%3A"+hit.Item+"%3A"+hit.App+"?action=launch&silent=true";
    list.Add(new Game(id,name,true,0,"Epic Games",launch,"",hit.Folder,hit.Folder));
    notes.Add("найдена по папке .egstore: "+name+" ("+hit.Folder+"), id "+id);
   }
  }catch(Exception ex){notes.Add("поиск .egstore: ошибка "+ex.Message);}
  if(list.Count==0)Diagnose(notes,common);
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
