using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

// Local FFmpeg clip trimming dialog (creates a new copy; original untouched).
static class TrimDialog {
 public static void Show(Window owner,string sourcePath){
  if(string.IsNullOrEmpty(sourcePath)||!File.Exists(sourcePath))return;
  var panel=new StackPanel{Margin=new Thickness(18)};
  var dlg=new Window{
   Owner=owner,Title="Trim clip  ·  "+Path.GetFileName(sourcePath),
   Width=430,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Resources=owner.Resources,Background=owner.Background,Foreground=owner.Foreground,
   Content=panel,ShowInTaskbar=false
  };
  panel.Children.Add(new TextBlock{Text="Saves a new trimmed copy beside the original file using local FFmpeg.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)});
  var grid=new Grid{Margin=new Thickness(0,0,0,10)};
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(95)});
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(34)});
  grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(34)});
  var startBox=new TextBox{Text="00:00:00",Height=26,VerticalContentAlignment=VerticalAlignment.Center};
  var endBox=new TextBox{Text="00:00:10",Height=26,VerticalContentAlignment=VerticalAlignment.Center};
  var l1=new TextBlock{Text="Start time",VerticalAlignment=VerticalAlignment.Center};
  var l2=new TextBlock{Text="End time",VerticalAlignment=VerticalAlignment.Center};
  Grid.SetRow(l1,0);Grid.SetColumn(l1,0);Grid.SetRow(startBox,0);Grid.SetColumn(startBox,1);
  Grid.SetRow(l2,1);Grid.SetColumn(l2,0);Grid.SetRow(endBox,1);Grid.SetColumn(endBox,1);
  grid.Children.Add(l1);grid.Children.Add(startBox);grid.Children.Add(l2);grid.Children.Add(endBox);
  panel.Children.Add(grid);
  var copyBox=new CheckBox{Content="Fast stream copy (lossless, keyframe-aligned)",IsChecked=true,Margin=new Thickness(0,2,0,12)};
  panel.Children.Add(copyBox);
  var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10),FontSize=12};
  panel.Children.Add(status);
  var go=new Button{Content="Save trimmed copy",IsDefault=true,Padding=new Thickness(14,6,14,6)};
  go.SetResourceReference(Control.BackgroundProperty,"Accent");
  go.SetResourceReference(Control.ForegroundProperty,"AccentInk");
  panel.Children.Add(go);
  CancellationTokenSource cts=null;
  dlg.Closing+=(s,e)=>{if(cts!=null)cts.Cancel();};
  go.Click+=async(s,e)=>{
   if(cts!=null){cts.Cancel();return;}
   TimeSpan ts,te;
   if(!TimeSpan.TryParse(startBox.Text.Trim(),out ts)||!TimeSpan.TryParse(endBox.Text.Trim(),out te)||te<=ts){
    status.Text="Enter valid HH:MM:SS times where End is after Start.";return;
   }
   cts=new CancellationTokenSource();go.Content="Cancel";status.Text="Trimming locally…";
   string startStr=ts.ToString(@"hh\:mm\:ss"),endStr=te.ToString(@"hh\:mm\:ss");
   bool fast=copyBox.IsChecked==true;
   try{
    string saved=await Task.Run(()=>RunTrim(sourcePath,startStr,endStr,fast,cts.Token));
    status.Text="Saved: "+Path.GetFileName(saved);
   }catch(Exception ex){status.Text=ex.Message;}
   finally{cts.Dispose();cts=null;go.Content="Save trimmed copy";}
  };
  dlg.ShowDialog();
 }
 public static string RunTrim(string source,string start,string end,bool streamCopy,CancellationToken token){
  string ffmpeg=Conversion.ToolPath;
  if(!File.Exists(ffmpeg))throw new IOException("FFmpeg missing.");
  string dir=Path.GetDirectoryName(source),stem=Path.GetFileNameWithoutExtension(source),ext=Path.GetExtension(source);
  string tmp=Path.Combine(dir,".diskbound-trim-"+Guid.NewGuid().ToString("N")+ext);
  string codec=streamCopy?"-c copy":"-c:v libx264 -preset veryfast -crf 22 -c:a aac -ac 2";
  string args="-hide_banner -nostdin -n -protocol_whitelist file,pipe -ss "+start+" -to "+end+" -i \""+source+"\" "+codec+" \""+tmp+"\"";
  var info=new ProcessStartInfo(ffmpeg,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
  info.EnvironmentVariables.Remove("FFREPORT");
  try{
   using(var p=Process.Start(info))
  using(var limits=new WorkerLimits(p,3600)){
    var reg=token.Register(()=>{try{if(!p.HasExited)p.Kill();}catch{}});
    var errTask=p.StandardError.BaseStream.CopyToAsync(Stream.Null);
    var outTask=p.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
    try{
     p.WaitForExit();errTask.Wait(2000);outTask.Wait(2000);
     token.ThrowIfCancellationRequested();
     if(p.ExitCode!=0||!File.Exists(tmp)||new FileInfo(tmp).Length==0)
      throw new IOException("Trim failed. Uncheck fast stream copy to re-encode cleanly.");
    }finally{reg.Dispose();}
   }
   for(int i=0;i<1000;i++){
    string candidate=Path.Combine(dir,stem+" - clip"+(i==0?"":" ("+i+")")+ext);
    if(!File.Exists(candidate)){File.Move(tmp,candidate);return candidate;}
   }
   throw new IOException("Too many clip copies in this folder.");
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
}
