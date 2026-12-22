using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Collections.Generic;

partial class Studio {
 readonly WindowChrome chrome=new WindowChrome{CaptionHeight=41,GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),ResizeBorderThickness=new Thickness(6),UseAeroCaptionButtons=false};
 readonly List<string> history=new List<string>();
 readonly HashSet<string> pinned=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 bool keepHistory=true;
 string HistoryPath {get{return Path.Combine(Path.GetDirectoryName(prefs),"recent.txt");}}
 void ConfigureShell(){
  InitBounds();
  foreach(string id in new[]{"AllTools","Edit","Crop","Pen","Mark","Undo","Fit","CopyText","FindNext","Remove","Append"}){
   var b=Button(id);Icons.Apply(b,b.Content.ToString(),b.ToolTip as string);
  }
  window.SourceInitialized+=(s,e)=>{RoundWindow(window);window.WindowState=WindowState.Maximized;};
  WindowChrome.SetWindowChrome(window,chrome);
  window.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent,new MouseButtonEventHandler(PressFeedback),true);
  window.Loaded+=(s,e)=>Reveal(Find<ScrollViewer>("Empty"));
  Bind("MinimizeWindow",()=>window.WindowState=WindowState.Minimized);
  Bind("MaximizeWindow",()=>window.WindowState=window.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized);
  Bind("CloseWindow",()=>window.Close());
  window.StateChanged+=(s,e)=>{
   bool max=window.WindowState==WindowState.Maximized;
   window.Padding=new Thickness(0);
   Button("MaximizeWindow").Content=max?"\uE923":"\uE922";
   Button("MaximizeWindow").ToolTip=max?"Restore":"Maximize";
  };
  Bind("Home",()=>{if(!loading)tabs.SelectedIndex=-1;});
  Bind("ClearRecent",ClearHistory);
  if(!argsTesting&&keepHistory&&File.Exists(HistoryPath))try{
   foreach(var line in File.ReadLines(HistoryPath).Take(16)){
    if(line.Length<3)continue;
    string file=line.Substring(1);
    if(!Path.IsPathRooted(file)||file.StartsWith(@"\\")||history.Contains(file,StringComparer.OrdinalIgnoreCase))continue;
    history.Add(file);if(line[0]=='*')pinned.Add(file);
   }
  }catch(IOException){Status("History unavailable.");}catch(UnauthorizedAccessException){}
  DisplayHistory();
  window.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Tab && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&tabs.Items.Count>0){
    var i=tabs.SelectedIndex+(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?-1:1);
    tabs.SelectedIndex=(i+tabs.Items.Count)%tabs.Items.Count;tabs.ScrollIntoView(tabs.SelectedItem);e.Handled=true;
   }
  };
 }
 void Remember(string file){
  if(!keepHistory||file.StartsWith(@"\\")||!File.Exists(file))return;
  history.RemoveAll(f=>string.Equals(file,f,StringComparison.OrdinalIgnoreCase));history.Insert(0,file);
  while(history.Count>16)history.RemoveAt(history.FindLastIndex(f=>!pinned.Contains(f)));
  StoreHistory();
 }
 void ClearHistory(){history.Clear();pinned.Clear();StoreHistory();DisplayHistory();}
 void StoreHistory(){
  if(argsTesting)return;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(prefs));
   if(history.Count==0){File.Delete(HistoryPath);return;}
   File.WriteAllLines(HistoryPath,history.Select(f=>(pinned.Contains(f)?"*":"-")+f));
  }catch(Exception){Status("Unable to update local history.");}
 }
 void DisplayHistory(){
  var stack=Find<StackPanel>("RecentRows");stack.Children.Clear();
  Show("ClearRecent",history.Count>0);
  if(history.Count==0)stack.Children.Add(new TextBlock{Margin=new Thickness(14,21,14,21),Text=keepHistory?"Files you open will appear here.":"File history is turned off."});
  foreach(var file in history.OrderByDescending(f=>pinned.Contains(f))){
   var line=new DockPanel{Margin=new Thickness(3,0,3,0)};
   var remove=new Button{Content="\uE711",FontFamily=new FontFamily("Segoe MDL2 Assets"),ToolTip="Remove from history",FontSize=11,Width=32,Height=32};
   remove.Click+=(s,e)=>{history.Remove(file);pinned.Remove(file);StoreHistory();DisplayHistory();};
   var pin=new Button{Content=pinned.Contains(file)?"\uE77A":"\uE718",FontFamily=new FontFamily("Segoe MDL2 Assets"),ToolTip=pinned.Contains(file)?"Unpin":"Pin file",Width=32,Height=32};
   pin.SetResourceReference(Control.ForegroundProperty,pinned.Contains(file)?"Accent":"Muted");
   pin.Click+=(s,e)=>{if(!pinned.Remove(file)&&pinned.Count<8)pinned.Add(file);StoreHistory();DisplayHistory();};
   DockPanel.SetDock(remove,Dock.Right);DockPanel.SetDock(pin,Dock.Right);line.Children.Add(remove);line.Children.Add(pin);
   var body=new DockPanel{Width=480};
   var type=new TextBlock{Text=Path.GetExtension(file).TrimStart('.').ToUpperInvariant(),VerticalAlignment=VerticalAlignment.Center,Width=61,FontWeight=FontWeights.SemiBold,FontSize=12};
   type.SetResourceReference(TextBlock.ForegroundProperty,"Accent");body.Children.Add(type);
   var labels=new StackPanel();labels.Children.Add(new TextBlock{Text=Path.GetFileName(file),FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});
   var folder=new TextBlock{Text=Path.GetDirectoryName(file),FontSize=12,TextTrimming=TextTrimming.CharacterEllipsis};folder.SetResourceReference(TextBlock.ForegroundProperty,"Muted");labels.Children.Add(folder);body.Children.Add(labels);
   var open=new Button{Content=body,ToolTip=file,Padding=new Thickness(10,8,10,8),HorizontalContentAlignment=HorizontalAlignment.Left};
   open.Click+=(s,e)=>{
    if(!File.Exists(file)){folder.Text="File moved or unavailable";return;}
    var doc=tabs.Items.Cast<Document>().FirstOrDefault(d=>d.SourcePath==file);
    if(doc!=null){tabs.SelectedItem=doc;tabs.ScrollIntoView(doc);Remember(file);}else Add(new[]{file});
   };
   line.Children.Add(open);stack.Children.Add(line);
  }
 }
 void PressFeedback(object sender,MouseButtonEventArgs e){
  if(!animated||!SystemParameters.ClientAreaAnimation)return;
  var node=e.OriginalSource as DependencyObject;
  while(node is Visual && !(node is Button))node=VisualTreeHelper.GetParent(node);
  var button=node as Button;
  if(button==null || !button.IsEnabled || button.ActualWidth>250 || button==Button("Theme"))return;
  var scale=new ScaleTransform();button.RenderTransform=scale;button.RenderTransformOrigin=new Point(.5,.5);
  var anim=new DoubleAnimation(.89,1,TimeSpan.FromMilliseconds(290)){EasingFunction=new BackEase{Amplitude=1.3,EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,anim);scale.BeginAnimation(ScaleTransform.ScaleYProperty,anim);
 }
 void Reveal(FrameworkElement el){
  if(!animated||!SystemParameters.ClientAreaAnimation||el==null)return;
  var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
  var move=new TranslateTransform();el.RenderTransform=move;
  move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(9,0,TimeSpan.FromMilliseconds(320)){EasingFunction=new BackEase{Amplitude=.85,EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
  el.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.45,1,TimeSpan.FromMilliseconds(155)){FillBehavior=FillBehavior.Stop});
 }
}




