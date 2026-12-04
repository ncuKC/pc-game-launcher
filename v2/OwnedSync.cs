using System.Text.Json;
using System.Xml.Linq;
namespace ConsoleLauncher;
public static class OwnedSync{
 public static event Action? Requested;
 public static void Request()=>Requested?.Invoke();
 public static async Task<int> Refresh(){
  if(Accounts.SignedOut)return 0;
  var id=OwnedGames.LocalId();
  if(id==null)return 0;
  try{
   using var client=new HttpClient{Timeout=TimeSpan.FromSeconds(15)};
   var text=await client.GetStringAsync("https://steamcommunity.com/profiles/"+id+"/games/?tab=all&xml=1");
   var list=new List<object>();
   foreach(var game in XDocument.Parse(text).Descendants("game")){
    var appId=((string?)game.Element("appID"))?.Trim();
    var name=((string?)game.Element("name"))?.Trim();
    if(!string.IsNullOrEmpty(appId)&&!string.IsNullOrEmpty(name))list.Add(new{Id=appId,Name=name});
   }
   if(list.Count==0)return 0;
   Directory.CreateDirectory(Library.Root);
   await File.WriteAllTextAsync(Path.Combine(Library.Root,"owned.json"),JsonSerializer.Serialize(new{When=DateTime.Now,Games=list}));
   return list.Count;
  }catch{return 0;}
 }
}
