using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Win32;
namespace ConsoleLauncher;
public static class OwnedGames{
 sealed class Item{public string Id{get;set;}="";public string Name{get;set;}="";}
 sealed class Saved{public DateTime When{get;set;}public List<Item> Games{get;set;}=new();}
 static readonly HttpClient Web=new(){Timeout=TimeSpan.FromSeconds(8)};
 static DateTime failedAt=DateTime.MinValue;
 static string SessionFile=>Path.Combine(Library.Root,"owned_session.json");
 static string SteamPath()=>Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
 static string? SteamId(){
  try{
   var steam=SteamPath();
   var users=Path.Combine(steam,"config","loginusers.vdf");
   if(File.Exists(users)){
    string? current=null;
    foreach(var line in File.ReadAllLines(users)){
     var parts=line.Split((char)34);
     if(parts.Length<4&&parts.Length>=2&&parts[1].Length==17&&parts[1].All(char.IsDigit))current=parts[1];
     else if(parts.Length>=4&&parts[1]=="MostRecent"&&parts[3]=="1"&&current!=null)return current;
    }
   }
   var userdata=Path.Combine(steam,"userdata");
   if(Directory.Exists(userdata)){
    var dir=Directory.GetDirectories(userdata).Select(path=>new DirectoryInfo(path)).Where(info=>long.TryParse(info.Name,out var number)&&number>0).OrderByDescending(info=>info.LastWriteTimeUtc).FirstOrDefault();
    if(dir!=null)return (76561197960265728L+long.Parse(dir.Name)).ToString();
   }
  }catch{}
  return null;
 }
 public static string? LocalId()=>SteamId();
 public static void ClearSession(){
  try{if(File.Exists(SessionFile))File.Delete(SessionFile);}catch{}
 }
 static List<Item> Parse(XDocument doc){
  var list=new List<Item>();
  foreach(var game in doc.Descendants("game")){
   var appId=(string?)game.Element("appID");
   var name=(string?)game.Element("name");
   if(!string.IsNullOrWhiteSpace(appId)&&!string.IsNullOrWhiteSpace(name))list.Add(new Item{Id=appId.Trim(),Name=name.Trim()});
  }
  return list;
 }
 static async Task<List<Item>?> Fetch(){
  var id=SteamId();
  if(id==null)return null;
  try{
   var text=await Web.GetStringAsync("https://steamcommunity.com/profiles/"+id+"/games/?tab=all&xml=1");
   var list=Parse(XDocument.Parse(text));
   return list.Count>0?list:null;
  }catch{return null;}
 }
 static int Save(List<Item> list){
  if(list.Count==0)return 0;
  try{
   Directory.CreateDirectory(Library.Root);
   File.WriteAllText(SessionFile,JsonSerializer.Serialize(new Saved{When=DateTime.Now,Games=list}));
   return list.Count;
  }catch{return 0;}
 }
 public static int ImportXml(string text){
  try{return Save(Parse(XDocument.Parse(text)));}catch{return 0;}
 }
 public static int ImportJson(string json){
  try{
   using var doc=JsonDocument.Parse(json);
   var list=new List<Item>();
   foreach(var entry in doc.RootElement.EnumerateArray()){
    var id=entry.TryGetProperty("appid",out var appid)?appid.ToString():"";
    var name=entry.TryGetProperty("name",out var title)?title.GetString()??"":"";
    if(id.Length>0&&name.Length>0)list.Add(new Item{Id=id,Name=name});
   }
   return Save(list);
  }catch{return 0;}
 }
 public static int ImportAny(string json){
  try{
   using var doc=JsonDocument.Parse(json);
   List<Item>? best=null;
   void Walk(JsonElement element){
    if(element.ValueKind==JsonValueKind.Array){
     var list=new List<Item>();
     foreach(var entry in element.EnumerateArray()){
      if(entry.ValueKind==JsonValueKind.Object&&entry.TryGetProperty("appid",out var appid)&&entry.TryGetProperty("name",out var title)&&title.ValueKind==JsonValueKind.String){
       var name=title.GetString()??"";
       if(name.Length>0)list.Add(new Item{Id=appid.ToString(),Name=name});
      }
     }
     if(list.Count>0&&(best==null||list.Count>best.Count))best=list;
     foreach(var entry in element.EnumerateArray())Walk(entry);
    }else if(element.ValueKind==JsonValueKind.Object){
     foreach(var property in element.EnumerateObject())Walk(property.Value);
    }
   }
   Walk(doc.RootElement);
   return best!=null&&best.Count>=30?Save(best):0;
  }catch{return 0;}
 }
 static string? FromToken(string token){
  try{
   var parts=token.Split('.');
   if(parts.Length<2)return null;
   var body=parts[1].Replace('-','+').Replace('_','/');
   body=body.PadRight(body.Length+(4-body.Length%4)%4,'=');
   using var doc=JsonDocument.Parse(Convert.FromBase64String(body));
   return doc.RootElement.TryGetProperty("sub",out var sub)?sub.GetString():null;
  }catch{return null;}
 }
 public static async Task<(int Count,string Note)> ImportApi(string json){
  try{
   using var doc=JsonDocument.Parse(json);
   var token=doc.RootElement.TryGetProperty("token",out var tokenValue)?tokenValue.GetString()??"":"";
   var steamId=doc.RootElement.TryGetProperty("steamid",out var idValue)?idValue.GetString()??"":"";
   if(steamId.Length!=17)steamId=FromToken(token)??SteamId()??"";
   if(token.Length==0)return (0,"notoken");
   if(steamId.Length==0)return (0,"nosteamid");
   using var client=new HttpClient{Timeout=TimeSpan.FromSeconds(30)};
   var url="https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?access_token="+Uri.EscapeDataString(token)+"&steamid="+steamId+"&include_appinfo=true&include_played_free_games=true&include_free_sub=true&skip_unvalidated_accounts=true";
   var text=await client.GetStringAsync(url);
   using var result=JsonDocument.Parse(text);
   if(!result.RootElement.TryGetProperty("response",out var response))return (0,"noresponse");
   if(!response.TryGetProperty("games",out var games))return (0,"nogames count="+(response.TryGetProperty("game_count",out var total)?total.ToString():"?"));
   var list=new List<Item>();
   foreach(var entry in games.EnumerateArray()){
    var id=entry.TryGetProperty("appid",out var appid)?appid.ToString():"";
    var name=entry.TryGetProperty("name",out var title)?title.GetString()??"":"";
    if(id.Length>0&&name.Length>0)list.Add(new Item{Id=id,Name=name});
   }
   return (Save(list),"ok");
  }catch(HttpRequestException ex){
   return (0,"http "+(ex.StatusCode.HasValue?((int)ex.StatusCode.Value).ToString():ex.Message));
  }catch(Exception ex){
   return (0,ex.GetType().Name);
  }
 }
 static List<Item> Session(){
  try{
   if(File.Exists(SessionFile))return JsonSerializer.Deserialize<Saved>(File.ReadAllText(SessionFile))?.Games??new List<Item>();
  }catch{}
  return new List<Item>();
 }
 static List<(string Id,string Name)> Merge(IEnumerable<Item> main){
  var map=new Dictionary<string,string>();
  foreach(var item in Session())map[item.Id]=item.Name;
  foreach(var item in main)map[item.Id]=item.Name;
  return map.Select(pair=>(Id:pair.Key,Name:pair.Value)).ToList();
 }
 public static async Task<List<(string Id,string Name)>> Get(){
  var file=Path.Combine(Library.Root,"owned.json");
  Saved? saved=null;
  try{
   if(File.Exists(file))saved=JsonSerializer.Deserialize<Saved>(await File.ReadAllTextAsync(file));
  }catch{}
  if(saved!=null&&(DateTime.Now-saved.When).TotalMinutes<10)return Merge(saved.Games);
  if((DateTime.Now-failedAt).TotalMinutes>3){
   var fresh=await Fetch();
   if(fresh!=null){
    try{
     Directory.CreateDirectory(Library.Root);
     await File.WriteAllTextAsync(file,JsonSerializer.Serialize(new Saved{When=DateTime.Now,Games=fresh}));
    }catch{}
    return Merge(fresh);
   }
   failedAt=DateTime.Now;
  }
  return Merge(saved!=null?saved.Games:new List<Item>());
 }
}
