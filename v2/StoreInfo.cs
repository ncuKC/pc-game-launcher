using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ConsoleLauncher;
public sealed record GogData(string Title,string Image,string Description,string Developer,string Year);
public static class StoreInfo{
 static readonly HttpClient Web=new(){Timeout=TimeSpan.FromSeconds(12)};
 static readonly ConcurrentDictionary<string,bool> Started=new();
 static readonly object MatchGate=new();
 static Dictionary<string,string>? matches;
 static StoreInfo(){
  Web.DefaultRequestHeaders.UserAgent.ParseAdd("SteamConsoleLauncher/1.0");
 }
 static string Folder=>Path.Combine(Library.Root,"info");
 static string Norm(string text)=>new string(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
 static string Str(JsonElement element,string name)=>element.ValueKind==JsonValueKind.Object&&element.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString()??"":"";
 static string Plain(string raw){
  var text=Regex.Replace(System.Net.WebUtility.HtmlDecode(raw),"<.*?>"," ");
  text=Regex.Replace(text,@"\s+"," ").Trim();
  return text.Length<=420?text:text.Substring(0,420).TrimEnd()+"…";
 }
 static void Note(string text){
  try{
   Directory.CreateDirectory(Library.Root);
   var file=Path.Combine(Library.Root,"stores.log");
   if(File.Exists(file)&&new FileInfo(file).Length>100000)File.Delete(file);
   File.AppendAllText(file,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+text+"\n");
  }catch{}
 }
 public static void Prefetch(IEnumerable<Game> games){
  foreach(var game in games){
   if(game.Store!="GOG")continue;
   if(!Started.TryAdd(game.Id,true))continue;
   _=Task.Run(()=>PrefetchGog(game));
  }
 }
 public static void PrefetchImage(Game game,string url){
  if(url.Length==0||!Started.TryAdd("img_"+game.Id,true))return;
  _=Task.Run(async()=>{
   try{
    var steam=await SteamMatch(game.Name);
    if(steam.Length>0)return;
    var folder=Path.Combine(Library.Root,"artwork");
    var path=Path.Combine(folder,"store_"+game.Id+".img");
    if(!File.Exists(path)){
     Directory.CreateDirectory(folder);
     var bytes=await Web.GetByteArrayAsync(url);
     await File.WriteAllBytesAsync(path,bytes);
    }
    Stores.ArtPath[game.Id]=path;
   }catch(Exception ex){Note("Обложка "+game.Name+": "+ex.Message);}
  });
 }
 static async Task PrefetchGog(Game game){
  try{
   var numeric=game.Id.Length>4?game.Id.Substring(4):"";
   if(numeric.Length==0)return;
   var data=await Gog(numeric);
   if(data==null||data.Image.Length==0)return;
   var steam=await SteamMatch(game.Name);
   if(steam.Length>0)return;
   var folder=Path.Combine(Library.Root,"artwork");
   var path=Path.Combine(folder,"gog_"+numeric+".img");
   if(!File.Exists(path)){
    Directory.CreateDirectory(folder);
    var bytes=await Web.GetByteArrayAsync(data.Image);
    await File.WriteAllBytesAsync(path,bytes);
   }
   Stores.ArtPath[game.Id]=path;
  }catch(Exception ex){Note("GOG обложка "+game.Name+": "+ex.Message);}
 }
 static async Task<GogData?> Gog(string numeric){
  var file=Path.Combine(Folder,"gog_"+numeric+".json");
  try{
   if(File.Exists(file)){
    var saved=JsonSerializer.Deserialize<GogData>(await File.ReadAllTextAsync(file));
    if(saved!=null)return saved;
   }
  }catch{}
  try{
   var json=await Web.GetStringAsync("https://api.gog.com/products/"+numeric+"?expand=description&locale=ru-RU");
   using var doc=JsonDocument.Parse(json);
   var root=doc.RootElement;
   string image="";
   if(root.TryGetProperty("images",out var images)){
    image=Str(images,"background");
    if(image.Length==0)image=Str(images,"logo2x");
    if(image.StartsWith("//"))image="https:"+image;
   }
   string lead="";
   if(root.TryGetProperty("description",out var description)){
    lead=Str(description,"lead");
    if(lead.Length==0)lead=Str(description,"full");
   }
   string developer="";
   if(root.TryGetProperty("developers",out var devs)&&devs.ValueKind==JsonValueKind.Array&&devs.GetArrayLength()>0)developer=Str(devs[0],"name");
   string year="";
   var released=Regex.Match(Str(root,"release_date"),@"\d{4}");
   if(released.Success)year=released.Value;
   var data=new GogData(Str(root,"title"),image,Plain(lead),developer,year);
   try{
    Directory.CreateDirectory(Folder);
    await File.WriteAllTextAsync(file,JsonSerializer.Serialize(data));
   }catch{}
   return data;
  }catch(Exception ex){
   Note("GOG API "+numeric+": "+ex.Message);
   return null;
  }
 }
 static async Task<string> SteamMatch(string name){
  var key=Norm(name);
  if(key.Length==0)return "";
  var file=Path.Combine(Folder,"store_steam_match.json");
  lock(MatchGate){
   if(matches==null){
    matches=new Dictionary<string,string>();
    try{if(File.Exists(file))matches=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(file))??matches;}catch{}
   }
   if(matches.TryGetValue(key,out var known))return known;
  }
  string found="";
  try{
   var json=await Web.GetStringAsync("https://store.steampowered.com/api/storesearch/?term="+Uri.EscapeDataString(name)+"&l=english&cc=US");
   using var doc=JsonDocument.Parse(json);
   if(doc.RootElement.TryGetProperty("items",out var items)&&items.ValueKind==JsonValueKind.Array){
    foreach(var item in items.EnumerateArray()){
     var title=Str(item,"name");
     if(Norm(title)==key&&item.TryGetProperty("id",out var idValue)&&idValue.ValueKind==JsonValueKind.Number){
      found=idValue.GetInt64().ToString();
      break;
     }
    }
   }
  }catch{return "";}
  lock(MatchGate){
   matches![key]=found;
   try{
    Directory.CreateDirectory(Folder);
    File.WriteAllText(file,JsonSerializer.Serialize(matches));
   }catch{}
  }
  return found;
 }
 public static async Task<GameInfo?> For(Game game){
  try{
   if(game.Store=="GOG"&&game.Id.Length>4){
    var data=await Gog(game.Id.Substring(4));
    if(data!=null&&(data.Description.Length>0||data.Developer.Length>0))return new GameInfo(data.Description,"",data.Developer,data.Year);
   }
   var steam=await SteamMatch(game.Name);
   if(steam.Length>0)return await Details.Get(steam);
  }catch{}
  return null;
 }
}
