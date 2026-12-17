using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace ConsoleLauncher;
public static class StoreDetails{
 static string shown="";
 static bool syncHidden;
 static int ticks;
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
  var detailSync=type.GetField("detailSync",instance);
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
  async Task Fill(Game game){
   var info=await StoreInfo.For(game);
   if(!Same(game))return;
   if(detailTiles.GetValue(window) is Grid tiles)tiles.Visibility=Visibility.Visible;
   var tile=SyncTile();
   if(tile!=null){tile.Visibility=Visibility.Collapsed;syncHidden=true;}
   ShowTime(game);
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
    }else if(++ticks%7==0)ShowTime(game);
   }catch{}
  };
  timer.Start();
 }
}
