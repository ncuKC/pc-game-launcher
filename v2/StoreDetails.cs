using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace ConsoleLauncher;
public static class StoreDetails{
 static string shown="";
 static string? armed;
 static bool syncHidden,extended;
 static int ticks;
 static readonly Dictionary<string,(DateTime When,long Size)> Sizes=new();
 public static void Attach(MainWindow window){
  var instance=BindingFlags.NonPublic|BindingFlags.Instance;
  var statics=BindingFlags.NonPublic|BindingFlags.Static;
  var type=typeof(MainWindow);
  var inDetails=type.GetField("inDetails",instance);
  var detailGame=type.GetField("detailGame",instance);
  var detailDesc=type.GetField("detailDesc",instance);
  var detailMeta=type.GetField("detailMeta",instance);
  var detailStats=type.GetField("detailStats",instance);
  var detailTiles=type.GetField("detailTiles",instance);
  var detailTiles2=type.GetField("detailTiles2",instance);
  var detailSize=type.GetField("detailSize",instance);
  var detailState=type.GetField("detailState",instance);
  var detailSync=type.GetField("detailSync",instance);
  var popupField=type.GetField("popup",instance);
  var favChanged=type.GetField("favChanged",instance);
  var showState=type.GetMethod("ShowDetailState",instance);
  var playTime=type.GetMethod("PlayTime",statics);
  if(inDetails==null||detailGame==null||detailDesc==null||detailMeta==null||detailStats==null||detailTiles==null||detailSync==null||playTime==null)return;
  UIElement? SyncTile(){
   return detailSync.GetValue(window) is FrameworkElement sync&&sync.Parent is FrameworkElement panel?panel.Parent as UIElement:null;
  }
  bool Same(Game game)=>inDetails.GetValue(window) is true&&detailGame.GetValue(window) is Game current&&current.Id==game.Id;
  void ShowTime(Game game){
   var minutes=(int)(StorePlay.Seconds(game.Id)/60);
   if(playTime.Invoke(null,new object?[]{new PlayInfo(minutes,"")}) is string text&&detailStats.GetValue(window) is TextBlock stats)stats.Text=text;
  }
  void ApplyTiles(Game game){
   if(!game.Installed){
    if(Stores.Pending.Any(item=>item.Id==game.Id)){
     var (done,total)=EpicProgress.Get(game);
     if(detailTiles2?.GetValue(window) is Grid waitingTiles)waitingTiles.Visibility=Visibility.Visible;
     if(detailSize?.GetValue(window) is TextBlock waitingSize)waitingSize.Text=total>0?Storage.Format(done)+" из "+Storage.Format(total):Storage.Format(done);
     if(detailState?.GetValue(window) is TextBlock waitingState){
      waitingState.Text="Загружается из Epic Games Store";
      waitingState.TextWrapping=TextWrapping.Wrap;
      waitingState.TextTrimming=TextTrimming.None;
     }
    }
    return;
   }
   if(detailTiles2?.GetValue(window) is Grid tiles)tiles.Visibility=Visibility.Visible;
   if(detailSize?.GetValue(window) is TextBlock size)size.Text=Sizes.TryGetValue(game.Id,out var known)?Storage.Format(known.Size):"считаю…";
   if(detailState?.GetValue(window) is TextBlock state)state.Text="Установлена";
  }
  async Task LoadSize(Game game){
   if(!game.Installed||game.Dir.Length==0)return;
   if(Sizes.TryGetValue(game.Id,out var known)&&(DateTime.Now-known.When).TotalMinutes<10)return;
   var folder=game.Watch.Length>0?game.Watch:game.Dir;
   var size=await Task.Run(()=>Storage.Size(folder));
   Sizes[game.Id]=(DateTime.Now,size);
   if(Same(game))ApplyTiles(game);
  }
  async Task Fill(Game game){
   _=LoadSize(game);
   var info=await StoreInfo.For(game);
   if(!Same(game))return;
   if(detailTiles.GetValue(window) is Grid tiles)tiles.Visibility=Visibility.Visible;
   var tile=SyncTile();
   if(tile!=null){tile.Visibility=Visibility.Collapsed;syncHidden=true;}
   ShowTime(game);
   ApplyTiles(game);
   if(info==null)return;
   if(detailDesc.GetValue(window) is TextBlock desc){
    desc.Text=info.Description;
    desc.Visibility=info.Description.Length>0?Visibility.Visible:Visibility.Collapsed;
   }
   var parts=new[]{info.Genres,info.Developer,info.Year}.Where(part=>part.Length>0);
   if(detailMeta.GetValue(window) is TextBlock meta){
    meta.Text=string.Join(" · ",parts);
    meta.Visibility=meta.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
   }
  }
  string ActionUrl(Game game,string action){
   const string tail="action=launch&silent=true";
   if(game.Launch.Contains(tail))return game.Launch.Replace(tail,"action="+action);
   return game.Launch.Contains('?')?game.Launch+"&action="+action:game.Launch+"?action="+action;
  }
  void Extend(ListPopup popup,Game game){
   var items=new List<(Func<string>,Action<int>,string)>();
   items.Add((()=>Favorites.Has(game.Id)?"Убрать из избранного":"В избранное",_=>{
    Favorites.Toggle(game.Id);
    favChanged?.SetValue(window,true);
    showState?.Invoke(window,new object[]{game});
   },"\ue734"));
   if(game.Installed&&game.Store=="Epic Games"&&game.Launch.StartsWith("com.epicgames.launcher://")){
    items.Add((()=>"Проверить обновления в Epic Games",_=>{
     popup.Close();
     try{Process.Start(new ProcessStartInfo(ActionUrl(game,"updatecheck")){UseShellExecute=true});}catch{}
    },"\ue896"));
    items.Add((()=>armed==game.Id?"Удалить игру: нажмите ещё раз":"Удалить игру",_=>{
     if(armed==game.Id){
      armed=null;
      popup.Close();
      StoreClient.Manage(game,ActionUrl(game,"uninstall"));
     }else armed=game.Id;
    },"\ue74d"));
   }
   if(game.Installed&&game.Store=="GOG"&&game.Id.Length>4){
    var page="goggalaxy://openGameView/"+game.Id.Substring(4);
    items.Add((()=>"Страница игры в GOG Galaxy",_=>{
     popup.Close();
     StoreClient.Manage(game,page);
    },"\ue774"));
   }
   armed=null;
   popup.SetItems(items);
   popup.Refresh();
  }
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(700)};
  timer.Tick+=(_,_)=>{
   try{
    if(inDetails.GetValue(window) is not true){shown="";return;}
    if(detailGame.GetValue(window) is not Game game)return;
    if(game.Store=="Steam"){
     if(syncHidden){
      var tile=SyncTile();
      if(tile!=null)tile.Visibility=Visibility.Visible;
      syncHidden=false;
     }
     shown="";
     return;
    }
    if(shown!=game.Id){
     shown=game.Id;
     _=Fill(game);
    }else if(++ticks%3==0){
     ShowTime(game);
     ApplyTiles(game);
    }
   }catch{}
  };
  timer.Start();
  var actions=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
  actions.Tick+=(_,_)=>{
   try{
    if(popupField?.GetValue(window) is not ListPopup popup)return;
    if(!popup.IsOpen){extended=false;return;}
    if(extended||popup.Title!="Действия")return;
    if(inDetails.GetValue(window) is not true||detailGame.GetValue(window) is not Game game||game.Store=="Steam")return;
    extended=true;
    Extend(popup,game);
   }catch{}
  };
  actions.Start();
 }
}
