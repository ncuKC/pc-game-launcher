using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace ConsoleLauncher;
public static class Ui{
 public static Brush B(string color)=>(Brush)new BrushConverter().ConvertFromString(color)!;
 public static Brush Gradient(Point from,Point to,byte a1,byte a2)=>new LinearGradientBrush(new GradientStopCollection{new GradientStop(Color.FromArgb(a1,11,15,21),0),new GradientStop(Color.FromArgb(a2,11,15,21),1)},from,to);
 public static void Hints(Panel panel,params (string Glyph,string Text)[] items){
  panel.Children.Clear();
  foreach(var (glyph,text) in items){
   var tint=Controller.Tint(glyph);
   var group=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,30,0)};
   group.Children.Add(new Border{MinWidth=28,Height=28,CornerRadius=new CornerRadius(14),BorderBrush=tint,BorderThickness=new Thickness(1.5),Child=new TextBlock{Text=Controller.Label(glyph),FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=tint,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0)}});
   group.Children.Add(new TextBlock{Text=text,FontSize=16,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)});
   panel.Children.Add(group);
  }
 }
}
