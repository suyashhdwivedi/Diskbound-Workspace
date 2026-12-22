using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using Microsoft.Win32;

partial class Player {
 internal string[] QueuePaths(){return queue.Items.Cast<ListBoxItem>().Select(item=>(string)item.Tag).ToArray();}
}
partial class Studio {
 void ShowConverter(){
  if(worker!=null||loading){Status("Finish opening or exporting before converting.");return;}
  string file=Current!=null&&Current.Index<0?Current.FileName:active==null?null:active.SourcePath;
  var video=active==null?null:active.Video;
  string[] queue=video==null?new string[0]:video.QueuePaths();
  var dialog=new ConverterWindow(window,queue);
  if(file!=null&&Conversion.Accepts(file))dialog.Add(new[]{file});
  dialog.Window.Loaded+=(s,e)=>Reveal((FrameworkElement)dialog.Window.Content);
  dialog.Window.ShowDialog();
 }
}
sealed class ConverterWindow {
 public readonly Window Window;
 sealed class Job{
  public string Path,Output;
  public Grid Row;
  public TextBlock Status;
  public Button Remove;
 }
 readonly List<Job> jobs=new List<Job>();
 readonly ComboBox target,preset;
 readonly StackPanel rows;
 readonly TextBlock message;
 CancellationTokenSource cancel;
 string folder,lastOutput;
 bool closeWhenStopped;
 T Get<T>(string key){return (T)Window.FindName(key);}
 Button Btn(string key){return Get<Button>(key);}
 void Bind(string name,Action action){Btn(name).Click+=(s,e)=>action();}
 public ConverterWindow(Window owner,string[] queue){
  using(var xml=typeof(Studio).Assembly.GetManifestResourceStream("Converter.xaml"))Window=(Window)XamlReader.Load(xml);
  Window.Resources=owner.Resources;Window.Owner=owner;
  Window.MaxHeight=SystemParameters.WorkArea.Height;Window.MaxWidth=SystemParameters.WorkArea.Width;
  message=Get<TextBlock>("Message");rows=Get<StackPanel>("Rows");
  target=Get<ComboBox>("Target");preset=Get<ComboBox>("Preset");
  preset.ItemsSource=new[]{"Compact","Balanced","High"};preset.SelectedIndex=1;
  preset.SelectionChanged+=(s,e)=>{if(cancel==null)ShowHint();};
  target.SelectionChanged+=(s,e)=>{if(cancel==null)Describe();};
  Get<Border>("CaptionBar").MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)Window.DragMove();};
  Bind("Choose",()=>{
   var pick=new OpenFileDialog{Filter=Conversion.Filter,Multiselect=true};
   if(pick.ShowDialog(Window)==true)Add(pick.FileNames);
  });
  if(queue.Length>1){
   Btn("AddQueue").Visibility=Visibility.Visible;
   Bind("AddQueue",()=>Add(queue));
  }
  Bind("Clear",()=>{jobs.Clear();rows.Children.Clear();Refresh();});
  Bind("Location",()=>{
   using(var pick=new System.Windows.Forms.FolderBrowserDialog{Description="Save converted files in",SelectedPath=folder??(jobs.Count==0?"":Path.GetDirectoryName(jobs[0].Path))}){
    if(pick.ShowDialog()==System.Windows.Forms.DialogResult.OK)SetFolder(pick.SelectedPath);
   }
  });
  Bind("ResetFolder",()=>SetFolder(null));
  Bind("ShowFolder",()=>RevealFile(lastOutput));
  Bind("Dismiss",()=>Window.Close());
  Window.Drop+=(s,e)=>{e.Handled=true;if(cancel==null&&e.Data.GetDataPresent(DataFormats.FileDrop))Add((string[])e.Data.GetData(DataFormats.FileDrop));};
  Window.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;if(cancel==null)Window.Close();else Stop();}};
  Window.Closing+=(s,e)=>{if(cancel!=null){e.Cancel=true;closeWhenStopped=true;Stop();}};
  Btn("Go").Click+=async(s,e)=>{if(cancel!=null){Stop();return;}await RunBatch();};
  Refresh();
 }
 void RevealFile(string path){
  if(path==null||!File.Exists(path)){message.Text="The output file was moved or removed.";return;}
  try{Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"/select,\""+path+"\""){UseShellExecute=false});}
  catch(Exception ex){message.Text=ex.Message;}
 }
 void SetFolder(string path){
  folder=path;var label=Get<TextBlock>("Folder");label.Text=folder??"Each source folder";label.ToolTip=folder;
  Btn("ResetFolder").Visibility=folder==null?Visibility.Collapsed:Visibility.Visible;
 }
 void ShowHint(){
  string format=target.SelectedItem as string;
  Get<TextBlock>("Hint").Text=format==null?(jobs.Count>1?"These files share no common output format. Remove mismatched files.":"Add documents, images or media in separate batches."):preset.SelectedIndex==3?"Copies the first video and audio streams if the target supports their codecs.":Conversion.Explain(format);
 }
 void Describe(){
  string format=target.SelectedItem as string;
  bool canCopy=Conversion.CanCopy(format);
  if(canCopy!=(preset.Items.Count==4)){
   int keep=preset.SelectedIndex;
   preset.ItemsSource=canCopy?new[]{"Compact","Balanced","High","Copy without re-encoding"}:new[]{"Compact","Balanced","High"};
   preset.SelectedIndex=keep<0||keep>2?1:keep;
  }
  ShowHint();
  preset.IsEnabled=format!=null&&Conversion.QualityApplies(format);
  if(format!=null&&Conversion.Document(jobs[0].Path)&&format=="PDF")preset.IsEnabled=false;
  Btn("Go").IsEnabled=format!=null;
  if(format!=null)message.Text=Conversion.Document(jobs[0].Path)?"Uses saved files on disk. Save unsaved edits before converting.":Conversion.Picture(jobs[0].Path)?"Uses original files, first frame only. Edits stay in the viewer.":"New copies only. First video and audio tracks, without subtitles.";
 }
 void Refresh(){
  string previous=target.SelectedItem as string;
  Get<TextBlock>("Count").Text=jobs.Count+" file"+(jobs.Count==1?"":"s");
  Get<StackPanel>("Empty").Visibility=jobs.Count==0?Visibility.Visible:Visibility.Collapsed;
  Btn("Clear").IsEnabled=jobs.Count!=0;
  Get<Border>("Fill").Width=0;Btn("ShowFolder").Visibility=Visibility.Collapsed;
  var formats=Conversion.Targets(jobs.Select(j=>j.Path));
  target.ItemsSource=formats;
  if(formats.Length>0){
   var first=Conversion.Extension(jobs[0].Path).ToUpperInvariant();
   target.SelectedItem=formats.Contains(previous)?previous:formats.First(t=>t!=first);
  }
  target.IsEnabled=jobs.Count!=0;message.Text="Files are processed on this computer.";
  Describe();
 }
 internal void Add(IEnumerable<string> files){
  if(cancel!=null)return;
  int skipped=0;
  foreach(var path in files){
   if(!Conversion.Accepts(path)||!File.Exists(path)||(jobs.Count>0&&Conversion.Category(jobs[0].Path)!=Conversion.Category(path))){skipped++;continue;}
   if(jobs.Any(j=>string.Equals(j.Path,path,StringComparison.OrdinalIgnoreCase)))continue;
   var item=new Job{Path=path};
   var row=item.Row=new Grid{Margin=new Thickness(6,3,3,3)};
   foreach(int n in new[]{52,-1,145,32})row.ColumnDefinitions.Add(new ColumnDefinition{Width=n<0?new GridLength(1,GridUnitType.Star):new GridLength(n)});
   var type=new TextBlock{Text=Conversion.Extension(path).ToUpperInvariant(),FontSize=11,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
   type.SetResourceReference(TextBlock.ForegroundProperty,"Accent");row.Children.Add(type);
   var name=new TextBlock{Text=Path.GetFileName(path),ToolTip=path,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
   Grid.SetColumn(name,1);row.Children.Add(name);
   var state=item.Status=new TextBlock{Text="Ready",TextAlignment=TextAlignment.Right,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(8,0,8,0),FontSize=12,VerticalAlignment=VerticalAlignment.Center};
   state.SetResourceReference(TextBlock.ForegroundProperty,"Muted");Grid.SetColumn(state,2);row.Children.Add(state);
   state.MouseLeftButtonUp+=(s,e)=>{if(item.Output!=null)RevealFile(item.Output);};
   var remove=item.Remove=Icons.Apply(new Button(),"Remove","Remove "+name.Text+" from this batch");
   remove.Width=28;remove.Height=26;remove.FontSize=13;
   remove.Click+=(s,e)=>{jobs.Remove(item);rows.Children.Remove(row);Refresh();};
   Grid.SetColumn(remove,3);row.Children.Add(remove);rows.Children.Add(row);jobs.Add(item);
  }
  Refresh();
  if(skipped>0)message.Text=skipped+" skipped. Use documents, images or media in separate batches.";
 }
 void Stop(){cancel.Cancel();Btn("Go").IsEnabled=false;message.Text="Stopping conversion…";}
 void Enabled(bool ready){
  foreach(string key in new[]{"Choose","Clear","AddQueue"})Btn(key).IsEnabled=ready;
  foreach(var j in jobs)j.Remove.IsEnabled=ready;
  Get<StackPanel>("Options").IsEnabled=ready;
  Btn("Go").Content=ready?"Convert":"Cancel";Btn("Go").IsEnabled=true;
 }
 internal async Task RunBatch(){
  if(cancel!=null||target.SelectedItem==null||jobs.Count==0)return;
  cancel=new CancellationTokenSource();var token=cancel.Token;
  var format=(string)target.SelectedItem;int quality=preset.SelectedIndex;
  int done=0,failed=0;lastOutput=null;
  Enabled(false);Btn("ShowFolder").Visibility=Visibility.Collapsed;
  var bar=Get<Border>("Fill");double step=Get<Grid>("Track").ActualWidth/jobs.Count;bar.Width=0;
  foreach(var j in jobs){j.Output=null;j.Status.Text="Waiting";j.Status.ToolTip=null;j.Status.Cursor=Cursors.Arrow;j.Status.SetResourceReference(TextBlock.ForegroundProperty,"Muted");}
  try{
   for(int i=0;i<jobs.Count;i++){
    if(token.IsCancellationRequested)break;
    int which=i;var job=jobs[i];job.Row.BringIntoView();
    message.Text="Converting "+(i+1)+" of "+jobs.Count+" to "+format;
    job.Status.Text="Converting…";
    bool finished=false;
    Action<int> progress=percent=>Window.Dispatcher.BeginInvoke(new Action(()=>{
     if(!finished){bar.Width=step*(which+percent/100d);job.Status.Text=percent+"%";}
    }));
    try{
     lastOutput=job.Output=await Task.Run(()=>Conversion.Run(job.Path,folder,format,quality,progress,token));
     done++;job.Status.Text="Saved  •  "+format;job.Status.ToolTip=job.Output;
     job.Status.SetResourceReference(TextBlock.ForegroundProperty,"Accent");job.Status.Cursor=Cursors.Hand;
    }catch(Exception ex){
     if(token.IsCancellationRequested){job.Status.Text="Cancelled";break;}
     failed++;job.Status.Text=ex.Message.StartsWith("No audio")?"No audio track":ex.Message.StartsWith("No video")?"No video track":"Failed";job.Status.ToolTip=ex.Message;
     job.Status.SetResourceReference(TextBlock.ForegroundProperty,"Ink");
     if(jobs.Count==1)message.Text=ex.Message;
    }finally{finished=true;}
    bar.Width=step*(i+1);
   }
   if(token.IsCancellationRequested){
    foreach(var j in jobs)if(j.Status.Text=="Waiting")j.Status.Text="Skipped";
    message.Text="Cancelled. "+done+" saved.";
   }else if(failed==0)message.Text=done+" saved. Click a result to locate it.";
   else if(jobs.Count>1)message.Text=done+" saved, "+failed+" failed. Hover over a result for details.";
   if(lastOutput!=null)Btn("ShowFolder").Visibility=Visibility.Visible;
  }finally{
   cancel.Dispose();cancel=null;Enabled(true);
   if(closeWhenStopped)Window.Close();
  }
 }
}

