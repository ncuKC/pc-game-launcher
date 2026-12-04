using System.Text.Json;
namespace ConsoleLauncher;
public static class Accounts{
 sealed class State{public bool Steam{get;set;}public DateTime SteamWhen{get;set;}public int SteamCount{get;set;}}
 static string FilePath=>Path.Combine(Library.Root,"accounts.json");
 static string OutFlag=>Path.Combine(Library.Root,"signed_out.flag");
 public static bool SignedOut=>File.Exists(OutFlag);
 public static event Action? SteamRequested;
 public static event Action? SteamSignOutRequested;
 public static void RequestSteam()=>SteamRequested?.Invoke();
 public static void RequestSteamSignOut()=>SteamSignOutRequested?.Invoke();
 static State Read(){
  try{if(File.Exists(FilePath))return JsonSerializer.Deserialize<State>(File.ReadAllText(FilePath))??new State();}catch{}
  return new State();
 }
 public static (bool Linked,DateTime When,int Count) SteamStatus(){
  var state=Read();
  return (state.Steam,state.SteamWhen,state.SteamCount);
 }
 public static void MarkSteam(int count){
  try{
   Directory.CreateDirectory(Library.Root);
   File.WriteAllText(FilePath,JsonSerializer.Serialize(new State{Steam=true,SteamWhen=DateTime.Now,SteamCount=count}));
   if(File.Exists(OutFlag))File.Delete(OutFlag);
  }catch{}
 }
 public static void ClearSteam(){
  try{if(File.Exists(FilePath))File.Delete(FilePath);}catch{}
  try{
   var owned=Path.Combine(Library.Root,"owned.json");
   if(File.Exists(owned))File.Delete(owned);
  }catch{}
  try{
   Directory.CreateDirectory(Library.Root);
   File.WriteAllText(OutFlag,DateTime.Now.ToString("O"));
  }catch{}
  OwnedGames.ClearSession();
 }
}
