using System.Text.Json;
namespace ConsoleLauncher;
public static class Accounts{
 sealed class State{
  public bool Steam{get;set;}
  public DateTime SteamWhen{get;set;}
  public int SteamCount{get;set;}
  public bool Epic{get;set;}
  public int EpicCount{get;set;}
  public bool Gog{get;set;}
  public int GogCount{get;set;}
 }
 static string FilePath=>Path.Combine(Library.Root,"accounts.json");
 static string OutFlag=>Path.Combine(Library.Root,"signed_out.flag");
 public static bool SignedOut=>File.Exists(OutFlag);
 public static event Action? SteamRequested;
 public static event Action? SteamSignOutRequested;
 public static event Action? EpicRequested;
 public static event Action? EpicSignOutRequested;
 public static event Action? GogRequested;
 public static event Action? GogSignOutRequested;
 public static void RequestSteam()=>SteamRequested?.Invoke();
 public static void RequestSteamSignOut()=>SteamSignOutRequested?.Invoke();
 public static void RequestEpic()=>EpicRequested?.Invoke();
 public static void RequestEpicSignOut()=>EpicSignOutRequested?.Invoke();
 public static void RequestGog()=>GogRequested?.Invoke();
 public static void RequestGogSignOut()=>GogSignOutRequested?.Invoke();
 static State Read(){
  try{if(File.Exists(FilePath))return JsonSerializer.Deserialize<State>(File.ReadAllText(FilePath))??new State();}catch{}
  return new State();
 }
 static void Write(State state){
  try{
   Directory.CreateDirectory(Library.Root);
   File.WriteAllText(FilePath,JsonSerializer.Serialize(state));
  }catch{}
 }
 public static (bool Linked,DateTime When,int Count) SteamStatus(){
  var state=Read();
  return (state.Steam,state.SteamWhen,state.SteamCount);
 }
 public static (bool Linked,int Count) EpicStatus(){
  var state=Read();
  return (state.Epic,state.EpicCount);
 }
 public static (bool Linked,int Count) GogStatus(){
  var state=Read();
  return (state.Gog,state.GogCount);
 }
 public static void MarkSteam(int count){
  var state=Read();
  state.Steam=true;
  state.SteamWhen=DateTime.Now;
  state.SteamCount=count;
  Write(state);
  try{if(File.Exists(OutFlag))File.Delete(OutFlag);}catch{}
 }
 public static void ClearSteam(){
  var state=Read();
  state.Steam=false;
  state.SteamCount=0;
  Write(state);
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
 public static void MarkEpic(int count){
  var state=Read();
  state.Epic=true;
  state.EpicCount=count;
  Write(state);
 }
 public static void ClearEpic(){
  var state=Read();
  state.Epic=false;
  state.EpicCount=0;
  Write(state);
 }
 public static void MarkGog(int count){
  var state=Read();
  state.Gog=true;
  state.GogCount=count;
  Write(state);
 }
 public static void ClearGog(){
  var state=Read();
  state.Gog=false;
  state.GogCount=0;
  Write(state);
 }
}
