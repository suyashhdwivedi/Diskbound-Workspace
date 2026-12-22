using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Forms.Integration;
using Microsoft.Win32;

partial class Player : UserControl, IDisposable {
 readonly Window owner;
 readonly Action fullscreen;
 public string Title;
 public bool Paused {get{return player!=IntPtr.Zero && libvlc_media_player_get_state(player)==4;}}
 public Func<bool> Motion=()=>true;
 public Button Transport {get{return play;}}
 public void Suspend(){if(player!=IntPtr.Zero && libvlc_media_player_get_state(player)==3)libvlc_media_player_pause(player);}
 public void Dispose(){
  if(full)Cinema(false);
  timer.Stop();
  if(player!=IntPtr.Zero){libvlc_media_player_stop(player);libvlc_media_player_release(player);player=IntPtr.Zero;}
  if(lib!=IntPtr.Zero){libvlc_release(lib);lib=IntPtr.Zero;}
  screen.Dispose();
 }
 const string Lib="libvlc.dll";
 [DllImport(Lib)] static extern IntPtr libvlc_new(int n,IntPtr args);
 [DllImport(Lib)] static extern void libvlc_release(IntPtr lib);
 [DllImport(Lib)] static extern IntPtr libvlc_media_new_path(IntPtr lib,byte[] path);
 [DllImport(Lib)] static extern void libvlc_media_release(IntPtr media);
 [DllImport(Lib)] static extern IntPtr libvlc_media_player_new(IntPtr lib);
 [DllImport(Lib)] static extern void libvlc_media_player_set_media(IntPtr player,IntPtr media);
 [DllImport(Lib)] static extern void libvlc_media_player_set_hwnd(IntPtr player,IntPtr hwnd);
 [DllImport(Lib)] static extern void libvlc_media_player_release(IntPtr player);
 [DllImport(Lib)] static extern int libvlc_media_player_play(IntPtr player);
 [DllImport(Lib)] static extern void libvlc_media_player_pause(IntPtr player);
 [DllImport(Lib)] static extern void libvlc_media_player_stop(IntPtr player);
 [DllImport(Lib)] static extern int libvlc_media_player_get_state(IntPtr player);
 [DllImport(Lib)] static extern long libvlc_media_player_get_time(IntPtr player);
 [DllImport(Lib)] static extern long libvlc_media_player_get_length(IntPtr player);
 [DllImport(Lib)] static extern void libvlc_media_player_set_time(IntPtr player,long time);
 [DllImport(Lib)] static extern int libvlc_audio_set_volume(IntPtr player,int value);
 [DllImport(Lib)] static extern int libvlc_audio_get_mute(IntPtr player);
 [DllImport(Lib)] static extern void libvlc_audio_set_mute(IntPtr player,int muted);
 Button speaker;
 bool muted;
 void PaintSpeaker(bool silent){
  string tip=silent?"Muted • Unmute (M)":"Sound on • Mute (M)";
  if((string)speaker.ToolTip!=tip)Icons.Apply(speaker,silent?"Mute":"Unmute",tip);
 }
 internal void ToggleMute(){
  if(player==IntPtr.Zero)return;
  muted=!muted;
  libvlc_audio_set_mute(player,muted?1:0);PaintSpeaker(muted);
 }
 [DllImport(Lib)] static extern int libvlc_media_player_set_rate(IntPtr player,float rate);
 [DllImport(Lib)] static extern void libvlc_media_player_next_frame(IntPtr player);
 [DllImport(Lib)] static extern int libvlc_video_set_subtitle_file(IntPtr player,byte[] path);
 [DllImport(Lib)] static extern int libvlc_video_take_snapshot(IntPtr player,uint stream,byte[] path,uint w,uint h);
 [DllImport(Lib)] static extern int libvlc_video_set_spu(IntPtr player,int track);
 [DllImport(Lib)] static extern void libvlc_video_set_mouse_input(IntPtr player,int enable);
 [DllImport(Lib)] static extern void libvlc_video_set_key_input(IntPtr player,int enable);
 static byte[] PathBytes(string path){return Encoding.UTF8.GetBytes(path+"\0");}
 public const string Extensions="*.mp4;*.mov;*.mkv;*.webm;*.avi;*.m4v;*.wmv;*.flv;*.mpeg;*.mpg;*.ts;*.mp3;*.wav;*.flac;*.ogg;*.aac;*.m4a;*.opus";
 public static bool Supports(string path){return Extensions.Split(';').Contains("*"+Path.GetExtension(path).ToLowerInvariant());}
 readonly ListBox queue=new ListBox{Width=212,BorderThickness=new Thickness(0)};
 readonly Slider seek=new Slider{Minimum=0,Maximum=1,Margin=new Thickness(10,6,10,2)};
 readonly Slider volume=new Slider{Width=85,Maximum=125,Value=70,VerticalAlignment=VerticalAlignment.Center};
 readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
 readonly TextBlock clock=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,8,0)};
 readonly WrapPanel controls=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
 readonly Border playerTray=new Border{CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(1),Margin=new Thickness(10,5,10,9),Padding=new Thickness(7,2,7,5)};
 readonly StackPanel playerPanel=new StackPanel();
 readonly System.Windows.Forms.Panel screen=new System.Windows.Forms.Panel{BackColor=System.Drawing.Color.Black};
 IntPtr lib,player;
 bool updating,loop,full;
 int index=-1;
 float rate=1;
 Button play;
 readonly DockPanel queuePane=new DockPanel{Width=212};
 internal Action<string> TrackChanged;
 public bool Started {get;private set;}
 [DllImport(Lib)] static extern int libvlc_video_get_size(IntPtr player,uint num,out uint width,out uint height);
 public string Details(){uint w,h;libvlc_video_get_size(player,0,out w,out h);return w+"x"+h+" "+clock.Text+" "+Duration;}
 public long Duration {get{return libvlc_media_player_get_length(player);}}
 public Player(Window parent,string[] paths,Action expand){
  owner=parent;fullscreen=expand;screen.DoubleClick+=(s,e)=>Full();screen.Click+=(s,e)=>Focus();
  SetResourceReference(BackgroundProperty,"Bar");SetResourceReference(ForegroundProperty,"Ink");
  queue.SetResourceReference(BackgroundProperty,"Bar");queue.SetResourceReference(ForegroundProperty,"Ink");
  var root=new DockPanel();Content=root;
  playerTray.SetResourceReference(Border.BackgroundProperty,"Bar");playerTray.SetResourceReference(Border.BorderBrushProperty,"Hover");
  playerTray.Child=playerPanel;DockPanel.SetDock(playerTray,Dock.Bottom);root.Children.Add(playerTray);
  transport=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(10,2,10,1)};
  var strip=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};strip.Children.Add(transport);strip.Children.Add(controls);
  playerPanel.Children.Add(seek);playerPanel.Children.Add(strip);
  var queueBar=new DockPanel{Margin=new Thickness(6,4,3,2)};
  var plus=Icons.Apply(new Button(),"Add to queue");
  ScrollViewer.SetHorizontalScrollBarVisibility(queue,ScrollBarVisibility.Disabled);
  plus.Click+=(s,e)=>Choose();
  queue.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Delete){e.Handled=true;if(!e.IsRepeat)RemoveSelected();}};
  DockPanel.SetDock(plus,Dock.Right);queueBar.Children.Add(plus);
  queueBar.Children.Add(new TextBlock{Text="Queue",VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold,Margin=new Thickness(5,0,0,0)});
  DockPanel.SetDock(queueBar,Dock.Top);queuePane.Children.Add(queueBar);queuePane.Children.Add(queue);
  DockPanel.SetDock(queuePane,Dock.Right);root.Children.Add(queuePane);
  root.Children.Add(new WindowsFormsHost{Child=screen});
  TransportButton("Previous",()=>Start(index-1));
  play=new Button{Content="▶  Play",Width=38,Height=32,FontWeight=FontWeights.SemiBold,ToolTip="Play or pause (Space)"};
  Icons.Apply(play,"Play","Play (Space)");play.Width=38;play.Height=32;
  play.SetResourceReference(BackgroundProperty,"Accent");play.SetResourceReference(ForegroundProperty,"AccentInk");
  play.Click+=(s,e)=>Toggle();transport.Children.Add(play);
  TransportButton("Next",()=>Start(index+1));
  transport.Children.Add(clock);
  speaker=TransportButton("Unmute",ToggleMute);PaintSpeaker(false);transport.Children.Add(volume);
  var speeds=new ComboBox{ItemsSource=new[]{"0.25×","0.5×","0.75×","1×","1.25×","1.5×","2×","3×"},SelectedIndex=3,VerticalAlignment=VerticalAlignment.Center};
  speeds.SelectionChanged+=(s,e)=>{rate=new float[]{.25f,.5f,.75f,1,1.25f,1.5f,2,3}[speeds.SelectedIndex];libvlc_media_player_set_rate(player,rate);};
  controls.Children.Add(speeds);
  Button repeat=Add("Repeat",()=>{});
  repeat.Click+=(s,e)=>{loop=!loop;repeat.SetResourceReference(BackgroundProperty,loop?"Selected":"Bar");repeat.ToolTip=loop?"Disable repeat":"Repeat current track";};
  Add("Audio",()=>Tracks(true));Add("Subtitles",()=>Tracks(false));
  var aspect=new ComboBox{ItemsSource=new[]{"Original","16:9","4:3","1:1","21:9"},SelectedIndex=0,VerticalAlignment=VerticalAlignment.Center};
  aspect.SelectionChanged+=(s,e)=>libvlc_video_set_aspect_ratio(player,aspect.SelectedIndex==0?null:aspect.SelectedItem.ToString());
  controls.Children.Add(aspect);Add("Snapshot",Snapshot);
  Add("Trim",()=>{if(index>=0&&index<queue.Items.Count)TrimDialog.Show(owner,(string)((ListBoxItem)queue.Items[index]).Tag);}).ToolTip="Trim a clip locally with FFmpeg (saves a new copy)";
  Add("Queue",()=>{if(full){oldQueue=true;Full();}else queuePane.Visibility=queuePane.IsVisible?Visibility.Collapsed:Visibility.Visible;});
  expandButton=Add("Full screen",Full);
  
  volume.ValueChanged+=(s,e)=>libvlc_audio_set_volume(player,(int)volume.Value);
  seek.ValueChanged+=(s,e)=>{if(!updating)libvlc_media_player_set_time(player,(long)e.NewValue);};
  seek.IsMoveToPointEnabled=true;
  Focusable=true;
  PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Space){Toggle();e.Handled=true;}
   else if(e.Key==Key.Left||e.Key==Key.Right)seek.Value+=e.Key==Key.Left?-10000:10000;
   else if(e.Key==Key.F11 || (full && e.Key==Key.Escape)){Full();e.Handled=true;}
   else if(e.Key==Key.M){if(!e.IsRepeat)ToggleMute();}
   else if(e.Key==Key.E)libvlc_media_player_next_frame(player);
   else return;
   e.Handled=true;
  };
  timer.Tick+=(s,e)=>Update();
  Loaded+=(s,e)=>{
   if(lib!=IntPtr.Zero)return;
   try{
    lib=libvlc_new(0,IntPtr.Zero);
    if(lib==IntPtr.Zero)throw new Exception("Missing player plugins.");
    player=libvlc_media_player_new(lib);
    if(player==IntPtr.Zero)throw new Exception("Player initialization failed.");
    libvlc_media_player_set_hwnd(player,screen.Handle);
    libvlc_video_set_mouse_input(player,0);libvlc_video_set_key_input(player,0);
    foreach(var file in paths)Enqueue(file);
    Start(0);timer.Start();
   }catch(Exception ex){Title=ex.Message;clock.Text=ex.Message;root.IsEnabled=false;}
  };
 }
 Button Add(string text,Action action){
  var button=Icons.Apply(new Button{Content=text},text);button.Margin=new Thickness(1);
  button.Click+=(s,e)=>action();controls.Children.Add(button);return button;
 }
 Button TransportButton(string label,Action action){
  var button=Add(label,action);controls.Children.Remove(button);transport.Children.Add(button);return button;
 }
 StackPanel transport;
 bool oldQueue;
 public void Cinema(bool on){
  if(on==full)return;
  if(on)oldQueue=queuePane.Visibility==Visibility.Visible;
  full=on;
  ArrangeOverlay(on);
  queuePane.Visibility=!on && oldQueue?Visibility.Visible:Visibility.Collapsed;
  Focus();
 }
 public void TogglePlayback(){if(player!=IntPtr.Zero)Toggle();}
 void Full(){
  fullscreen();
 }
 void Enqueue(string path){
  var row=new DockPanel();
  var item=new ListBoxItem{Content=row,Tag=path,HorizontalContentAlignment=HorizontalAlignment.Stretch};
  var name=Path.GetFileName(path);
  var delete=Icons.Apply(new Button(),"Remove from queue","Remove "+name+" from queue");
  delete.Width=26;delete.Height=26;delete.FontSize=13;delete.Margin=new Thickness(2,0,0,0);
  delete.SetBinding(ForegroundProperty,new System.Windows.Data.Binding("Foreground"){Source=item});
  delete.Click+=(s,e)=>{e.Handled=true;RemoveAt(queue.Items.IndexOf(item));};
  DockPanel.SetDock(delete,Dock.Right);row.Children.Add(delete);
  var text=new TextBlock{Text=name,ToolTip=path,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  text.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2){e.Handled=true;Start(queue.Items.IndexOf(item));}};
  row.Children.Add(text);queue.Items.Add(item);
 }
 void Choose(){
  var dialog=new OpenFileDialog{Filter="Media|"+Extensions,Multiselect=true};
  if(dialog.ShowDialog(owner)!=true)return;
  foreach(var file in dialog.FileNames)Enqueue(file);
  if(index<0)Start(0);
 }
 void RemoveSelected(){RemoveAt(queue.SelectedIndex);}
 void RemoveAt(int removed){
  if(removed<0||removed>=queue.Items.Count)return;
  queue.Items.RemoveAt(removed);
  if(queue.Items.Count==0){
   libvlc_media_player_stop(player);libvlc_media_player_set_media(player,IntPtr.Zero);
   index=-1;Started=false;play.IsEnabled=false;clock.Text="Queue empty";
   updating=true;seek.Value=0;seek.IsEnabled=false;updating=false;
   if(TrackChanged!=null)TrackChanged(null);
   return;
  }
  if(removed==index)Start(Math.Min(removed,queue.Items.Count-1));
  else{if(removed<index)index--;queue.SelectedIndex=index;}
 }
 internal void CheckQueue(string file){
  speaker.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if((string)speaker.Content!="\uE74F")throw new Exception("Muted icon");
  ToggleMute();
  if((string)speaker.Content!="\uE767")throw new Exception("Sound icon");
  Enqueue(file);
  var row=(DockPanel)((ListBoxItem)queue.Items[1]).Content;
  ((Button)row.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(queue.Items.Count!=1||index!=0)throw new Exception("Remove waiting item");
  Enqueue(file);queue.SelectedIndex=0;RemoveSelected();
  if(queue.Items.Count!=1||index!=0)throw new Exception("Replace playing item");
  RemoveSelected();
  if(index!=-1||play.IsEnabled)throw new Exception("Empty queue");
  Enqueue(file);Start(0);
 }
 void Start(int i){
  if(i<0||i>=queue.Items.Count)return;
  string path=(string)((ListBoxItem)queue.Items[i]).Tag;
  var media=libvlc_media_new_path(lib,PathBytes(path));
  if(media==IntPtr.Zero){Title="Cannot read media";return;}
  libvlc_media_player_stop(player);
  libvlc_media_player_set_media(player,media);libvlc_media_release(media);
  index=i;play.IsEnabled=true;queue.SelectedIndex=i;
  queue.ScrollIntoView(queue.Items[i]);if(TrackChanged!=null)TrackChanged(path);
  Title=Path.GetFileName(path)+"  ·  Diskbound";
  libvlc_media_player_play(player);
  libvlc_media_player_set_rate(player,rate);libvlc_audio_set_volume(player,(int)volume.Value);libvlc_audio_set_mute(player,muted?1:0);
 }
 void Toggle(){
  int state=libvlc_media_player_get_state(player);
  if(state==3||state==4)libvlc_media_player_pause(player);else Start(index);
 }
 static string Time(long ms){return TimeSpan.FromMilliseconds(Math.Max(0,ms)).ToString(@"hh\:mm\:ss");}
 void Update(){
  if(index<0)return;
  int actual=libvlc_audio_get_mute(player);
  if(actual>=0)muted=actual==1;
  PaintSpeaker(muted);
  int state=libvlc_media_player_get_state(player);
  if(state==3){Started=true;if(!IsVisible){Suspend();return;}}
  if(IsVisible && state==6 && (loop||index+1<queue.Items.Count)){Start(loop?index:index+1);return;}
  string action=state==3?"Pause":"Play";if((string)play.ToolTip!=action+" (Space)") {Icons.Apply(play,action,action+" (Space)");play.Width=38;play.Height=32;}
  long time=libvlc_media_player_get_time(player);
  clock.Text=state==7?"Playback failed":Time(time)+" / "+(Duration>0?Time(Duration):"--:--");
  if(seek.IsMouseCaptureWithin)return;
  seek.IsEnabled=Duration>0;updating=true;seek.Maximum=Math.Max(1,Duration);seek.Value=Math.Max(0,time);updating=false;
 }
 [DllImport(Lib)] static extern IntPtr libvlc_audio_get_track_description(IntPtr player);
 [DllImport(Lib)] static extern IntPtr libvlc_video_get_spu_description(IntPtr player);
 [DllImport(Lib)] static extern void libvlc_track_description_list_release(IntPtr list);
 [DllImport(Lib)] static extern int libvlc_audio_set_track(IntPtr player,int id);
 [DllImport(Lib)] static extern void libvlc_video_set_aspect_ratio(IntPtr player,string ratio);
 [StructLayout(LayoutKind.Sequential)] struct Track {public int id;public IntPtr label,next;}
 void Tracks(bool audio){
  var menu=new ContextMenu{Resources=owner.Resources};menu.Opened+=(s,e)=>{if(Motion())menu.BeginAnimation(OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.25,1,TimeSpan.FromMilliseconds(140)));};
  var list=audio?libvlc_audio_get_track_description(player):libvlc_video_get_spu_description(player);
  try{
   for(var cursor=list;cursor!=IntPtr.Zero;){
    var track=(Track)Marshal.PtrToStructure(cursor,typeof(Track));
    int id=track.id;
    var item=new MenuItem{Header=Marshal.PtrToStringAnsi(track.label)};
    item.Click+=(s,e)=>{if(audio)libvlc_audio_set_track(player,id);else libvlc_video_set_spu(player,id);};
    menu.Items.Add(item);cursor=track.next;
   }
  }finally{if(list!=IntPtr.Zero)libvlc_track_description_list_release(list);}
  if(!audio){
   var load=new MenuItem{Header="Load subtitle file…"};
   load.Click+=(s,e)=>Subtitle();menu.Items.Add(load);
  }
  if(menu.Items.Count==0)menu.Items.Add(new MenuItem{Header="No tracks available",IsEnabled=false});
  menu.IsOpen=true;
 }
 public void Jump(long time){seek.Value=time;}
 public long Elapsed {get{return libvlc_media_player_get_time(player);}}
 void Subtitle(){
  var dialog=new OpenFileDialog{Filter="Subtitles|*.srt;*.ass;*.vtt;*.sub"};
  if(dialog.ShowDialog(owner)==true && libvlc_video_set_subtitle_file(player,PathBytes(dialog.FileName))==0)MessageBox.Show(owner,"Could not load subtitles.");
 }
 void Snapshot(){
  var dialog=new SaveFileDialog{Filter="PNG|*.png",DefaultExt=".png"};
  if(dialog.ShowDialog(owner)==true && libvlc_video_take_snapshot(player,0,PathBytes(dialog.FileName),0,0)!=0)MessageBox.Show(owner,"No video frame available.");
 }
}














