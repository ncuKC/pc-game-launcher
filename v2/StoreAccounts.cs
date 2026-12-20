using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ConsoleLauncher;
public sealed record OwnedItem(string Store,string Id,string Name,string Launch,string Image="");
public static class StoreAccounts{
 const string EpicClient="34a02cf8f4414e29b15921876da36f9a";
 const string EpicSecret="daafbccc737745039dffe53d94fc76cf";
 const string TokenUrl="https://account-public-service-prod03.ol.epicgames.com/account/api/oauth/token";
 const string LibraryUrl="https://library-service.live.use1a.on.epicgames.com/library/api/public/items";
 const string CatalogUrl="https://catalog-public-service-prod06.ol.epicgames.com/catalog/api/shared/namespace/";
 const string Agent="UELauncher/11.0.1-14907503+++Portal+Release-Live Windows/10.0.19041.1.256.64bit";
 static string DataFile(string store)=>Path.Combine(Library.Root,"owned_"+store+".json");
 static string Safe(string text)=>new string(text.Select(c=>char.IsLetterOrDigit(c)?c:'_').ToArray());
 static void Log(string text){
  try{
   Directory.CreateDirectory(Library.Root);
   var file=Path.Combine(Library.Root,"stores.log");
   if(File.Exists(file)&&new FileInfo(file).Length>100000)File.Delete(file);
   File.AppendAllText(file,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+text+"\n");
  }catch{}
 }
 static void Save(string store,List<OwnedItem> list){
  try{
   Directory.CreateDirectory(Library.Root);
   File.WriteAllText(DataFile(store),JsonSerializer.Serialize(list));
  }catch{}
 }
 static List<OwnedItem> Read(string store){
  try{
   var file=DataFile(store);
   if(File.Exists(file))return JsonSerializer.Deserialize<List<OwnedItem>>(File.ReadAllText(file))??new List<OwnedItem>();
  }catch{}
  return new List<OwnedItem>();
 }
 public static List<OwnedItem> Get(){
  var list=new List<OwnedItem>();
  list.AddRange(Read("epic"));
  list.AddRange(Read("gog"));
  return list;
 }
 public static void Clear(string store){
  try{
   var file=DataFile(store);
   if(File.Exists(file))File.Delete(file);
  }catch{}
 }
 public static int ImportGog(string json){
  try{
   using var doc=JsonDocument.Parse(json);
   var list=new List<OwnedItem>();
   var seen=new HashSet<string>();
   foreach(var entry in doc.RootElement.EnumerateArray()){
    var id=entry.TryGetProperty("id",out var idValue)?idValue.ToString():"";
    var title=entry.TryGetProperty("title",out var titleValue)&&titleValue.ValueKind==JsonValueKind.String?titleValue.GetString()??"":"";
    if(id.Length==0||title.Length==0||!id.All(char.IsDigit)||!seen.Add(id))continue;
    list.Add(new OwnedItem("GOG","gog_"+id,title,"goggalaxy://openGameView/"+id));
   }
   if(list.Count>0)Save("gog",list);
   Log("GOG: получено игр: "+list.Count);
   return list.Count;
  }catch(Exception ex){
   Log("GOG: ошибка разбора: "+ex.Message);
   return 0;
  }
 }
 static string Str(JsonElement element,string name)=>element.ValueKind==JsonValueKind.Object&&element.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString()??"":"";
 static string BestImage(JsonElement entry){
  try{
   if(!entry.TryGetProperty("keyImages",out var images)||images.ValueKind!=JsonValueKind.Array)return "";
   var map=new Dictionary<string,string>();
   foreach(var image in images.EnumerateArray()){
    var type=Str(image,"type");
    var link=Str(image,"url");
    if(type.Length>0&&link.Length>0)map[type]=link;
   }
   foreach(var type in new[]{"DieselStoreFrontWide","OfferImageWide","DieselGameBox","Thumbnail","DieselGameBoxTall"}){
    if(map.TryGetValue(type,out var found))return found;
   }
  }catch{}
  return "";
 }
 static async Task<string> Get(HttpClient http,string url,string token){
  using var request=new HttpRequestMessage(HttpMethod.Get,url);
  request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
  using var response=await http.SendAsync(request);
  var body=await response.Content.ReadAsStringAsync();
  if(!response.IsSuccessStatusCode)throw new HttpRequestException(((int)response.StatusCode).ToString()+" "+url.Substring(0,Math.Min(70,url.Length)));
  return body;
 }
 public static async Task<(int Count,string Note)> ImportEpic(string text){
  try{
   string? code=null;
   try{
    using var page=JsonDocument.Parse(text.Trim());
    code=Str(page.RootElement,"authorizationCode");
   }catch{}
   if(string.IsNullOrEmpty(code)){
    var match=Regex.Match(text,"\"authorizationCode\"\\s*:\\s*\"([^\"]+)\"");
    if(match.Success)code=match.Groups[1].Value;
   }
   if(string.IsNullOrEmpty(code))return (0,"вход не завершён (нет кода)");
   using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(40)};
   http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent",Agent);
   string token;
   using(var request=new HttpRequestMessage(HttpMethod.Post,TokenUrl)){
    request.Content=new FormUrlEncodedContent(new Dictionary<string,string>{{"grant_type","authorization_code"},{"code",code},{"token_type","eg1"}});
    request.Headers.Authorization=new AuthenticationHeaderValue("Basic",Convert.ToBase64String(Encoding.ASCII.GetBytes(EpicClient+":"+EpicSecret)));
    using var response=await http.SendAsync(request);
    var body=await response.Content.ReadAsStringAsync();
    if(!response.IsSuccessStatusCode){
     Log("Epic: обмен кода на токен: "+(int)response.StatusCode+" "+body.Substring(0,Math.Min(300,body.Length)));
     return (0,"Epic отклонил вход (код "+(int)response.StatusCode+")");
    }
    using var doc=JsonDocument.Parse(body);
    token=Str(doc.RootElement,"access_token");
   }
   if(token.Length==0)return (0,"нет токена");
   var records=new List<(string Ns,string Item,string App)>();
   string cursor="";
   for(int page=0;page<60;page++){
    var url=LibraryUrl+"?includeMetadata=true&platform=Windows"+(cursor.Length>0?"&cursor="+Uri.EscapeDataString(cursor):"");
    var body=await Get(http,url,token);
    using var doc=JsonDocument.Parse(body);
    if(doc.RootElement.TryGetProperty("records",out var list)&&list.ValueKind==JsonValueKind.Array){
     foreach(var record in list.EnumerateArray()){
      var ns=Str(record,"namespace");
      var item=Str(record,"catalogItemId");
      var app=Str(record,"appName");
      if(ns.Length==0||item.Length==0||app.Length==0||ns=="ue")continue;
      records.Add((ns,item,app));
     }
    }
    cursor=doc.RootElement.TryGetProperty("responseMetadata",out var meta)?Str(meta,"nextCursor"):"";
    if(cursor.Length==0)break;
   }
   Log("Epic: записей в библиотеке: "+records.Count);
   var result=new List<OwnedItem>();
   var gate=new SemaphoreSlim(6);
   var tasks=new List<Task>();
   foreach(var group in records.GroupBy(item=>item.Ns)){
    foreach(var chunk in group.Chunk(20)){
     var ns=group.Key;
     var ids=chunk;
     tasks.Add(Task.Run(async()=>{
      await gate.WaitAsync();
      try{
       var url=CatalogUrl+ns+"/bulk/items?"+string.Join("&",ids.Select(item=>"id="+item.Item))+"&country=US&locale=en-US&includeMainGameDetails=true";
       var body=await Get(http,url,token);
       using var doc=JsonDocument.Parse(body);
       foreach(var item in ids){
        if(!doc.RootElement.TryGetProperty(item.Item,out var entry))continue;
        var title=Str(entry,"title");
        bool game=false;
        if(entry.TryGetProperty("categories",out var categories)&&categories.ValueKind==JsonValueKind.Array){
         foreach(var category in categories.EnumerateArray()){
          if(Str(category,"path")=="games"){game=true;break;}
         }
        }
        bool dlc=entry.TryGetProperty("mainGameItem",out var main)&&main.ValueKind==JsonValueKind.Object;
        if(!game||dlc||title.Length==0)continue;
        var launch="com.epicgames.launcher://apps/"+item.Ns+"%3A"+item.Item+"%3A"+item.App+"?action=launch&silent=true";
        var image=BestImage(entry);
        lock(result)result.Add(new OwnedItem("Epic Games","epic_"+Safe(item.App),title,launch,image));
       }
      }catch(Exception ex){Log("Epic: каталог "+ns+": "+ex.Message);}
      finally{gate.Release();}
     }));
    }
   }
   await Task.WhenAll(tasks);
   var unique=result.GroupBy(item=>item.Id).Select(group=>group.First()).OrderBy(item=>item.Name).ToList();
   Log("Epic: игр после фильтра: "+unique.Count+", с обложкой: "+unique.Count(item=>item.Image.Length>0));
   if(unique.Count>0)Save("epic",unique);
   return (unique.Count,unique.Count>0?"ok":"в аккаунте не нашлось игр");
  }catch(Exception ex){
   Log("Epic: ошибка: "+ex.GetType().Name+": "+ex.Message);
   return (0,ex.Message);
  }
 }
}
