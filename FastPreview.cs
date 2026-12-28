using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Studio {
 // Every worker handles at most one request. Never send a second file to a used decoder.
 sealed class PreviewWorker : IDisposable {
  readonly Process process;
  readonly WorkerLimits limits;
  readonly Stopwatch age=Stopwatch.StartNew();
  public PreviewWorker(){
   var info=new ProcessStartInfo(typeof(Studio).Assembly.Location,"--preview"){
    UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,CreateNoWindow=true};
   process=Process.Start(info);
   try{limits=new WorkerLimits(process,120);}
   catch{process.Dispose();throw;}
  }
  public bool Ready {get{return age.Elapsed.TotalSeconds<90&&!process.HasExited;}}
  public void Dispose(){limits.Dispose();process.Dispose();}
  public BitmapSource ReadImage(string json,CancellationToken cancel){
   limits.Restart(120);
   using(cancel.Register(limits.Dispose)){
    cancel.ThrowIfCancellationRequested();
    process.StandardInput.WriteLine(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json)));
    process.StandardInput.Close();
    using(var reader=new BinaryReader(process.StandardOutput.BaseStream)){
     int width=reader.ReadInt32(),height=reader.ReadInt32();
     FileSafety.Pixels(width,height);
     int stride=checked(width*4);
     // Validate before allocating. Copy rows in bounded blocks instead of buffering a PNG.
     var frame=new WriteableBitmap(width,height,96,96,PixelFormats.Bgra32,null);
     int rows=Math.Max(1,262144/stride);
     byte[] block=new byte[stride*Math.Min(rows,height)];
     for(int y=0;y<height;y+=rows){
      int n=Math.Min(rows,height-y);
      for(int offset=0;offset<n*stride;){
       int read=reader.Read(block,offset,n*stride-offset);
       if(read==0)throw new EndOfStreamException();
       offset+=read;
      }
      frame.WritePixels(new Int32Rect(0,y,width,n),block,stride,0);
     }
     process.WaitForExit();
     if(process.ExitCode!=0)throw new IOException("Preview could not finish.");
     frame.Freeze();
     return frame;
    }
   }
  }
  public static int Serve(){
   try{
    var serializer=new JavaScriptSerializer();
    // Initialize WPF imaging and serializer metadata while waiting for the first file.
    var pixel=BitmapSource.Create(1,1,96,96,PixelFormats.Bgra32,null,new byte[4],4);
    pixel.Freeze();
    serializer.Deserialize<Page>("{}");
    var request=serializer.Deserialize<Page>(Read());
    BitmapSource frame=request.Render(1600).GetAwaiter().GetResult();
    int w=frame.PixelWidth,h=frame.PixelHeight;
    FileSafety.Pixels(w,h);
    if(frame.Format!=PixelFormats.Bgra32)frame=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
    int stride=checked(w*4),rows=Math.Max(1,262144/stride);
    var block=new byte[stride*Math.Min(rows,h)];
    using(var writer=new BinaryWriter(Console.OpenStandardOutput())){
     writer.Write(w);writer.Write(h);
     for(int y=0;y<h;y+=rows){
      int n=Math.Min(rows,h-y);
      frame.CopyPixels(new Int32Rect(0,y,w,n),block,stride,0);
      writer.Write(block,0,stride*n);
     }
    }
    return 0;
   }catch{return 1;}
  }
 }
 Task<PreviewWorker> standby;
 bool previewsClosed;
 CancellationTokenSource pendingPreview;
 void WarmPreview(){
  if(previewsClosed||standby!=null)return;
  standby=Task.Run<PreviewWorker>(()=>{try{return new PreviewWorker();}catch{return null;}});
 }
 void EndPreviews(){
  previewsClosed=true;
  if(pendingPreview!=null)pendingPreview.Cancel();
  if(standby!=null)standby.ContinueWith(t=>{if(t.Result!=null)t.Result.Dispose();},TaskScheduler.Default);
  standby=null;cached.Clear();cacheSize=0;
 }
 sealed class SavedView{
  public Page Page;
  public string Json;
  public DateTime Modified;
  public long Length,Bytes;
  public BitmapSource Frame;
 }
 const long CacheBudget=80L*1024*1024;
 readonly List<SavedView> cached=new List<SavedView>();
 long cacheSize;
 void Forget(Page page){
  for(int i=cached.Count-1;i>=0;i--)if(cached[i].Page==page){
   cacheSize-=cached[i].Bytes;cached.RemoveAt(i);
  }
 }
 async Task<BitmapSource> PreviewPage(Page page,CancellationToken cancel=default(CancellationToken)){
  if(page.OfficeText!=null)return await Task.Run(()=>page.Render(1600),cancel);
  var file=new FileInfo(page.FileName);
  var modified=file.LastWriteTimeUtc;
  long length=file.Length;
  var json=new JavaScriptSerializer().Serialize(page);
  var hit=cached.Find(x=>x.Page==page);
  if(hit!=null&&hit.Modified==modified&&hit.Length==length&&hit.Json==json){
   cached.Remove(hit);cached.Add(hit);return hit.Frame;
  }
  Forget(page);
  var available=standby;standby=null;
  BitmapSource result;
  try{
   result=await Task.Run(async ()=>{
    PreviewWorker client=available==null?null:await available.ConfigureAwait(false);
    try{
     cancel.ThrowIfCancellationRequested();
     if(client!=null&&!client.Ready){client.Dispose();client=null;}
     if(client==null)client=new PreviewWorker();
     return client.ReadImage(json,cancel);
    }finally{if(client!=null)client.Dispose();}
   });
  }catch(EndOfStreamException){throw new IOException("Preview unavailable. Check the file format and size.");}
  finally{if(!cancel.IsCancellationRequested)WarmPreview();}
  cancel.ThrowIfCancellationRequested();
  long bytes=4L*result.PixelWidth*result.PixelHeight;
  file.Refresh();
  if(file.Length!=length||file.LastWriteTimeUtc!=modified)throw new IOException("File changed. Open it again.");
  if(!previewsClosed&&bytes<=CacheBudget&&json.Length<=65536){
   while(cached.Count>=12||cacheSize+bytes>CacheBudget)Forget(cached[0].Page);
   cached.Add(new SavedView{Page=page,Json=json,Modified=modified,Length=length,Bytes=bytes,Frame=result});
   cacheSize+=bytes;
  }
  return result;
 }
}
