using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

partial class Studio {
 static readonly string[] Palettes={"Cinder","Cobalt","Amber","Rose","Graphite"};
 static readonly string[] Dark={"#FF854D","#8AC6FF","#FFD08D","#FFACC4","#D6DAE2"};
 static readonly string[] Deep={"#AF3811","#185F9E","#894600","#A03056","#4B5363"};
 static readonly int[] Sizes={0,2560,1920,1280,960};
 static readonly string[] SizeNames={"No additional resizing","2560 px","1920 px","1280 px","960 px"};
 int palette,quality=78,sizeIndex=2;
 bool animated=true;
 readonly string prefs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Diskbound","preferences.txt");

 void LoadPreferences(){
  if(!argsTesting && File.Exists(prefs)){
   try{
    var fields=File.ReadAllLines(prefs);
    if(fields.Length>=5){
     keepHistory=fields.Length==5||fields[5]=="on";
     int color=int.Parse(fields[0]),q=int.Parse(fields[3]),size=int.Parse(fields[4]);
     if(color>=0 && color<Palettes.Length && q>=20 && q<=95 && size>=0 && size<Sizes.Length){
      palette=color;light=fields[1]=="light";animated=fields[2]=="on";quality=q;sizeIndex=size;
     }
    }
   }catch(Exception){Status("Using default settings.");}
  }
  Paint(false);
 }
 void Persist(){
  if(argsTesting)return;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(prefs));
   string temp=prefs+Guid.NewGuid().ToString("N");
   File.WriteAllLines(temp,new[]{palette.ToString(),light?"light":"dark",animated?"on":"off",quality.ToString(),sizeIndex.ToString(),keepHistory?"on":"off"});
   if(File.Exists(prefs))File.Replace(temp,prefs,null);else File.Move(temp,prefs);
  }catch(Exception ex){Status("Settings could not be saved. "+ex.Message);}
 }
 void ToggleTheme(){light=!light;Paint(true);Persist();}
 void Paint(bool transition){
  string[] keys={"Bar","Ink","Surface","Hover","Muted","Accent","AccentInk","Selected"};
  string[] colors=light?
   new[]{"#FFFEFA","#1B1E20","#F1EFE9","#E5E2DB","#555B60",Deep[palette],"#FFFFFF",Deep[palette]}:
   new[]{"#222528","#FAF7F1","#151719","#3A4045","#BEC3C7",Dark[palette],"#151719",Deep[palette]};
  for(int i=0;i<keys.Length;i++){
   var brush=(SolidColorBrush)window.Resources[keys[i]];
   bool replace=brush==null || brush.IsFrozen;
   if(replace){
    brush=brush==null?new SolidColorBrush():brush.CloneCurrentValue();
   }
   var destination=(Color)ColorConverter.ConvertFromString(colors[i]);
   var current=brush.Color;
   brush.Color=destination;
   ColorAnimation fade=null;
   if(current!=destination && transition && animated && SystemParameters.ClientAreaAnimation){
    fade=new ColorAnimation(current,destination,TimeSpan.FromMilliseconds(240)){
     EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop};
   }
   brush.BeginAnimation(SolidColorBrush.ColorProperty,fade);
   if(replace)window.Resources[keys[i]]=brush;
  }
  bool motion=animated && SystemParameters.ClientAreaAnimation;
  if(!Equals(window.Resources["Motion"],motion))window.Resources["Motion"]=motion;
  var toggle=Button("Theme");
  toggle.Content=light?"\uE708":"\uE706";
  toggle.ToolTip=light?"Switch to dark mode":"Switch to light mode";
  if(transition && animated && SystemParameters.ClientAreaAnimation){
   var spin=toggle.RenderTransform as RotateTransform ?? new RotateTransform();
   toggle.RenderTransformOrigin=new Point(.5,.5);
   toggle.RenderTransform=spin;
   spin.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(spin.Angle,light?40:0,TimeSpan.FromMilliseconds(240)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
  }
 }
 Window Options(bool settings,bool pdf){
  var panel=new StackPanel{Margin=new Thickness(22,17,22,18)};
  var dialog=new Window{Title=settings?"Settings":"Compress a copy",Owner=window,Width=424,SizeToContent=SizeToContent.Height,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Content=panel,FontSize=13,
   Background=Brushes.Transparent,Foreground=window.Foreground,Resources=window.Resources,WindowStyle=WindowStyle.None,AllowsTransparency=true};
  dialog.MaxHeight=SystemParameters.WorkArea.Height-20;
  var shell=new DockPanel();
  var titlebar=new DockPanel{Height=40,Background=Brushes.Transparent,LastChildFill=true};
  var close=new Button{Style=(Style)window.Resources["Caption"],Content="\uE8BB",ToolTip="Close",Name="CloseWindow"};
  close.Click+=(s,e)=>dialog.Close();
  DockPanel.SetDock(close,Dock.Right);titlebar.Children.Add(close);
  titlebar.Children.Add(new TextBlock{Text=dialog.Title,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(18,0,0,0)});
  titlebar.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)dialog.DragMove();};
  var cap=new Border{CornerRadius=new CornerRadius(11,11,0,0),Background=(Brush)window.Resources["Surface"],Child=titlebar};
  DockPanel.SetDock(cap,Dock.Top);shell.Children.Add(cap);
  dialog.Content=null;
  shell.Children.Add(new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  // Leave enough transparent space for the whole surface to move without clipping.
  var card=new Border{Margin=new Thickness(12),CornerRadius=new CornerRadius(12),Background=window.Background,
   BorderBrush=(Brush)window.Resources["Hover"],BorderThickness=new Thickness(1),Child=shell};
  dialog.Content=card;
  if(animated&&SystemParameters.ClientAreaAnimation){
   var offset=new TranslateTransform(0,10);
   card.RenderTransform=offset;
   card.Opacity=0;
   var intro=new ParallelTimeline();
   ClockGroup clock=null;
   var duration=new Duration(TimeSpan.FromMilliseconds(240));
   var ease=new SineEase{EasingMode=EasingMode.EaseOut};
   var lift=new DoubleAnimation(10,0,duration){EasingFunction=ease};
   var fade=new DoubleAnimation(0,1,duration){EasingFunction=ease};
   intro.Children.Add(lift);
   intro.Children.Add(fade);
   // Wait for layout before starting both tracks on the same clock.
   EventHandler start=null;
   start=(s,e)=>{
    dialog.ContentRendered-=start;
    card.Opacity=1;
    offset.Y=0;
    clock=(ClockGroup)intro.CreateClock(true);
    offset.ApplyAnimationClock(TranslateTransform.YProperty,(AnimationClock)clock.Children[0]);
    card.ApplyAnimationClock(UIElement.OpacityProperty,(AnimationClock)clock.Children[1]);
    clock.Controller.Begin();
    if(argsTesting)card.Tag=clock;
   };
   dialog.ContentRendered+=start;
   dialog.Closed+=(s,e)=>{if(clock!=null)clock.Controller.Remove();};
  }
  var heading=new TextBlock{Text=settings?"Appearance":pdf?"Compress PDF":"Compress image",FontSize=18,FontWeight=FontWeights.SemiBold};
  panel.Children.Add(heading);
  int choice=palette;
  var mode=new ComboBox{ItemsSource=new[]{"Dark","Light"},SelectedIndex=light?1:0,Width=100,Padding=new Thickness(6,4,6,4)};
  var recent=new CheckBox{Content="Remember recent files on this device",Foreground=window.Foreground,IsChecked=keepHistory,Margin=new Thickness(0,0,0,14),ToolTip="Turning off clears all recent and pinned paths when saved"};
  var motion=new CheckBox{Content="Animate controls and transitions",Foreground=window.Foreground,IsChecked=animated,Margin=new Thickness(0,14,0,16)};
  var ocr=new CheckBox{Content="Add searchable text with OCR",Foreground=window.Foreground,Margin=new Thickness(0,12,0,0),ToolTip="Western European text. Recognition may make mistakes."};
  if(settings){
   var modes=new DockPanel{Margin=new Thickness(0,14,0,10)};
   DockPanel.SetDock(mode,Dock.Right);modes.Children.Add(mode);
   modes.Children.Add(new TextBlock{Text="Color palette",VerticalAlignment=VerticalAlignment.Center});
   panel.Children.Add(modes);
   var row=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
   for(int i=0;i<Palettes.Length;i++){
    int index=i;
    var label=new StackPanel();
    label.Children.Add(new System.Windows.Shapes.Ellipse{Fill=new SolidColorBrush((Color)ColorConverter.ConvertFromString(light?Deep[i]:Dark[i])),Width=19,Height=19});
    label.Children.Add(new TextBlock{Text=Palettes[i],FontSize=12,Margin=new Thickness(0,4,0,0)});
    var swatch=new Button{Content=label,Padding=new Thickness(3,7,3,7),Background=i==choice?(Brush)window.Resources["Hover"]:Brushes.Transparent};
    swatch.Click+=(s,e)=>{
     choice=index;
     foreach(Button item in row.Children)item.Background=item==swatch?(Brush)window.Resources["Hover"]:Brushes.Transparent;
    };
    row.Children.Add(swatch);
   }
   panel.Children.Add(row);panel.Children.Add(motion);
   panel.Children.Add(new TextBlock{Text="Privacy and recovery",FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8)});
   recent.Margin=new Thickness(0,0,0,6);
   panel.Children.Add(recent);
   panel.Children.Add(new TextBlock{
    Text="Turn this off and save to clear recent and pinned paths. Office saves recovery copies separately every 30 seconds while you edit. Only closed drafts appear for review.",
    Foreground=(Brush)window.Resources["Muted"],TextWrapping=TextWrapping.Wrap,
    ToolTip=HistoryPath+Environment.NewLine+OfficeDesk.RecoveryFolder});
   var review=new Button{Content="Review recovery copies…",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,9,0,16)};
   review.Click+=(s,e)=>ReviewDrafts(dialog,true);
   panel.Children.Add(review);
   panel.Children.Add(new TextBlock{Text="Compression defaults",FontSize=16,FontWeight=FontWeights.SemiBold});
  }else{
   panel.Children.Add(new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,4),Foreground=(Brush)window.Resources["Muted"],
    Text=pdf?"Each page becomes a JPEG. Text selection, forms, links and signatures are lost. Use regular PDF export to retain page text.":"Saves the current image as JPEG. Transparent areas become white. Smaller dimensions can reduce detail."});
  }
  if(pdf)panel.Children.Add(ocr);
  var value=new TextBlock{Margin=new Thickness(0,14,0,6),Text="JPEG quality   "+quality+"%"};
  var slider=new Slider{Minimum=20,Maximum=95,Value=quality,TickFrequency=1,IsSnapToTickEnabled=true};
  slider.ValueChanged+=(s,e)=>value.Text="JPEG quality   "+(int)slider.Value+"%";
  panel.Children.Add(value);panel.Children.Add(slider);
  panel.Children.Add(new TextBlock{Text="Longest edge",Margin=new Thickness(0,12,0,6)});
  var sizes=new ComboBox{ItemsSource=SizeNames,SelectedIndex=sizeIndex,Padding=new Thickness(6,4,6,4)};
  panel.Children.Add(sizes);
  if(settings){
   var about=new Button{Content="About",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,8,0,0)};
   about.Click+=(sender,args)=>ShowAbout(dialog);
   panel.Children.Add(about);
  }
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,20,0,0)};
  buttons.Children.Add(new Button{Content="Cancel",IsCancel=true});
  var submit=new Button{Content=settings?"Save settings":"Choose location…",IsDefault=true,Background=(Brush)window.Resources["Accent"],Foreground=(Brush)window.Resources["AccentInk"],Padding=new Thickness(13,7,13,7)};
  submit.Click+=(s,e)=>{
   dialog.Tag=new[]{(int)slider.Value,sizes.SelectedIndex,ocr.IsChecked==true?1:0};
   if(settings){
    palette=choice;light=mode.SelectedIndex==1;animated=motion.IsChecked==true;
    keepHistory=recent.IsChecked==true;if(!keepHistory)ClearHistory();else DisplayHistory();
    quality=(int)slider.Value;sizeIndex=sizes.SelectedIndex;
   }
   dialog.DialogResult=true;
  };
  buttons.Children.Add(submit);panel.Children.Add(buttons);
  return dialog;
 }
 void Settings(){
  if(Options(true,false).ShowDialog()==true){Paint(true);Persist();}
 }
 static string Bytes(long n){return n>=1048576?(n/1048576.0).ToString("0.00")+" MB":(n/1024.0).ToString("0.0")+" KB";}
 async void Compress(){
  if(Current==null||worker!=null||loading)return;
  bool pdf=Current.Index>=0||active.Items.Count>1;
  var options=Options(false,pdf);
  if(options.ShowDialog()!=true)return;
  int[] values=(int[])options.Tag;
  string ext=pdf?"pdf":"jpg";
  var dialog=new SaveFileDialog{Filter=pdf?"PDF|*.pdf":"JPEG|*.jpg",DefaultExt="."+ext,FileName=Path.GetFileNameWithoutExtension(Current.FileName)+" - compressed."+ext};
  if(dialog.ShowDialog(window)!=true)return;
  if(tabs.Items.Cast<Document>().SelectMany(d=>d.Items).Any(p=>string.Equals(p.FileName,dialog.FileName,StringComparison.OrdinalIgnoreCase))){Status("Choose a new name to preserve the source.");return;}
  try{
   var items=active.Items.ToList();
   long before=items.Select(p=>p.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Sum(f=>new FileInfo(f).Length);
   await Run(items,dialog.FileName,values[2]==1?"ocr":ext,values[0],Sizes[values[1]]);
   long after=new FileInfo(dialog.FileName).Length;
   Status("Source files "+Bytes(before)+"   →   Copy "+Bytes(after)+(after>=before?"   ·   No size reduction":"   ·   "+(1-after/(double)before).ToString("P0")+" smaller"));
  }catch(Exception ex){Status(cancelled?"Compression cancelled.":ex.Message);}
 }
}













