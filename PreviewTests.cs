using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class Studio {
 async Task CheckPreviewSafety(string dir){
  var path=Path.Combine(dir,"preview-copy.png");
  File.Copy(Path.Combine(dir,"test.png"),path);
  var item=new Page{FileName=path,Index=-1};
  var initial=await PreviewPage(item);
  if(!initial.IsFrozen||initial.PixelWidth!=600||!ReferenceEquals(initial,await PreviewPage(item)))
   throw new Exception("Expected a frozen cached preview.");
  File.SetLastWriteTimeUtc(path,File.GetLastWriteTimeUtc(path).AddSeconds(4));
  if(ReferenceEquals(initial,await PreviewPage(item)))throw new Exception("Cache ignored updated file.");
  item.Turns=1;
  var rotated=await PreviewPage(item);
  if(rotated.PixelWidth!=300||rotated.PixelHeight!=600)throw new Exception("Cache ignored rotation.");
  item.Edits.Add(new Edit{Kind="Mirror"});
  if(ReferenceEquals(rotated,await PreviewPage(item)))throw new Exception("Cache ignored edit.");
  Forget(item);
  if(cacheSize!=0)throw new Exception("Preview not released.");
  var stop=new System.Threading.CancellationTokenSource();
  var job=PreviewPage(item,stop.Token);
  stop.Cancel();
  try{await job;throw new Exception("Cancelled preview completed.");}
  catch(Exception e){if(!(e is OperationCanceledException||e is IOException||e is ObjectDisposedException))throw;}
  finally{stop.Dispose();}
  if(cacheSize!=0)throw new Exception("Cancelled preview was cached.");
  var sample=new System.Windows.Controls.Border();
  var transform=sample.RenderTransform;
  SurfaceFade.Show(sample,true,.65,150);
  if(sample.RenderTransform!=transform)throw new Exception("Unexpected motion.");
  SurfaceFade.Show(sample,false,.65,150);
  if(sample.HasAnimatedProperties||sample.Opacity!=1)throw new Exception("Motion preference ignored.");
 }
 async Task MeasurePreviews(string dir){
  await Task.Delay(800);
  var report=Path.Combine(dir,"timings.txt");
  for(int round=0;round<3;round++){
   foreach(var file in new[]{"test.png","sample.pdf","large.jpg"}){
    var sw=Stopwatch.StartNew();
    Add(new[]{Path.Combine(dir,file)});
    await WaitPreview(file,sw);
    File.AppendAllText(report,file+" open "+sw.ElapsedMilliseconds+Environment.NewLine);
    await Task.Delay(350);
   }
   for(int i=0;i<3;i++){
    var sw=Stopwatch.StartNew();
    tabs.SelectedIndex=i;
    string file=active.Name;
    await WaitPreview(file,sw);
    File.AppendAllText(report,file+" switch "+sw.ElapsedMilliseconds+Environment.NewLine);
    await Task.Delay(180);
   }
   while(tabs.Items.Count>0)CloseDocument((Document)tabs.Items[tabs.Items.Count-1]);
  }
 }
 async Task WaitPreview(string name,Stopwatch clock){
  while(loading||Current==null||Path.GetFileName(Current.FileName)!=name||preview.Source==null){
   if(clock.ElapsedMilliseconds>15000)throw new Exception("Timed out opening "+name);
   await Task.Delay(5);
  }
  await Dispatcher.Yield(DispatcherPriority.Background);
  var frame=(BitmapSource)preview.Source;
  if((name=="large.jpg"&&frame.PixelWidth!=3200)||(name=="test.png"&&frame.PixelWidth!=600)||
     (name=="sample.pdf"&&frame.PixelWidth!=1600))throw new Exception("Incorrect preview dimensions for "+name);
 }
}
