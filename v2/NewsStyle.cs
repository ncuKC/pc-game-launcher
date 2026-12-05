using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
namespace ConsoleLauncher;
public static class NewsStyle{
 const char Mark='\u2063';
 static bool busy;
 static Dictionary<string,string>? seen;
 static string SeenFile=>Path.Combine(Library.Root,"news_seen.json");
 static Dictionary<string,string> Seen(){
  if(seen!=null)return seen;
  try{
   if(File.Exists(SeenFile))seen=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(SeenFile));
  }catch{}
  seen??=new Dictionary<string,string>();
  return seen;
 }
 static void MarkSeen(string id,string gid){
  var map=Seen();
  map[id]=gid;
  try{
   Directory.CreateDirectory(Library.Root);
   File.WriteAllText(SeenFile,JsonSerializer.Serialize(map));
  }catch{}
 }
 public static string Pack(string id,long date,string gid,string title)=>Mark+id+Mark+date+Mark+gid+Mark+title;
 public static void Attach(MainWindow window){
  try{
   var field=typeof(MainWindow).GetField("detailNews",BindingFlags.NonPublic|BindingFlags.Instance);
   if(field?.GetValue(window) is not TextBlock block)return;
   var descriptor=DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty,typeof(TextBlock));
   descriptor.AddValueChanged(block,(_,_)=>Restyle(block));
  }catch{}
 }
 static string DateText(long unix){
  if(unix<=0)return "";
  var when=DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime;
  var culture=CultureInfo.GetCultureInfo("ru-RU");
  var text=when.ToString(when.Year==DateTime.Now.Year?"d MMM":"d MMM yyyy",culture);
  return text.Replace(".","");
 }
 static void Restyle(TextBlock block){
  if(busy)return;
  var text=block.Text;
  int start=text.IndexOf(Mark);
  if(start<0)return;
  var parts=text.Substring(start+1).Split(Mark,4);
  if(parts.Length<4)return;
  var id=parts[0];
  long.TryParse(parts[1],out var date);
  var gid=parts[2];
  var title=parts[3].Trim();
  if(title.Length==0)return;
  bool fresh=!Seen().TryGetValue(id,out var known)||known!=gid;
  busy=true;
  try{
   block.Inlines.Clear();
   if(fresh){
    block.Inlines.Add(new Run(" НОВОЕ "){FontSize=15,FontWeight=FontWeights.Bold,Background=Ui.B("#66C0F4"),Foreground=Ui.B("#0B0F15")});
    block.Inlines.Add(new Run("   "));
   }
   var dateText=DateText(date);
   if(dateText.Length>0){
    block.Inlines.Add(new Run(dateText){FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=Ui.B(fresh?"#9BD6F7":"#7F93A8")});
    block.Inlines.Add(new Run("   ·   "){FontSize=18,Foreground=Ui.B("#52667A")});
   }
   block.Inlines.Add(new Run(title){FontSize=21,FontWeight=fresh?FontWeights.Bold:FontWeights.SemiBold,Foreground=fresh?Brushes.White:Ui.B("#C6D4DF")});
  }finally{busy=false;}
  if(fresh){
   var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(2500)};
   timer.Tick+=(_,_)=>{
    timer.Stop();
    if(block.IsVisible)MarkSeen(id,gid);
   };
   timer.Start();
  }
 }
}
