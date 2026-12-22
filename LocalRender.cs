using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

interface IDocumentRenderer {
 string RenderPdf(string file);
 void Convert(string file,string format,string outputExt,string inFilter,string destination,CancellationToken token);
}
static class DocumentEngine {
 static readonly IDocumentRenderer renderer=new LocalRender.OfficeRenderer();
 public static string Layout(string file){
  if(!Office.Supports(file) && !Supports(Path.GetExtension(file).ToLowerInvariant()))
   throw new IOException("Unsupported document format.");
  return renderer.RenderPdf(file);
 }
 public static void Convert(string file,string format,string outputExt,string inFilter,string destination,CancellationToken token){
  if(!DocumentConvert.Handles(file))throw new IOException("Unsupported document format.");
  renderer.Convert(file,format,outputExt,inFilter,destination,token);
 }
 public const string Formats="*.doc;*.xls;*.ppt;*.odt;*.ods;*.odp;*.rtf;*.ppsx;*.pps;*.odg";
 public static bool Supports(string ext){return Array.IndexOf(Formats.Split(';'),"*"+ext)>=0;}
}
static class LocalRender {
 static readonly string root=Path.Combine(Short(Path.GetTempPath()),"db-"+Guid.NewGuid().ToString("N").Substring(0,14));
 [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern uint GetShortPathName(string path,System.Text.StringBuilder buffer,uint length);
 static string Short(string path){
  var buffer=new System.Text.StringBuilder(512);
  uint n=GetShortPathName(path,buffer,512);
  return n>0&&n<512?buffer.ToString():path;
 }
 static string Folder(){return Directory.CreateDirectory(Path.Combine(root,Guid.NewGuid().ToString("N").Substring(0,10))).FullName;}
 static void Clean(string path){
  if(path!=root&&!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return;
  try{Directory.Delete(path,true);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 public static void Close(){Clean(root);}
 static void Run(string exe,string args,string dir,string result,CancellationToken token=default(CancellationToken)){
  var start=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,exe),args){WorkingDirectory=exe=="resvg.exe"?dir:Path.GetDirectoryName(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,exe)),UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
  using(var p=Process.Start(start)){
   var reg=token.Register(()=>{try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
   var drainOut=p.StandardOutput.ReadToEndAsync();
   var drainErr=p.StandardError.ReadToEndAsync();
   try{
    if(!p.WaitForExit(120000)){try{p.Kill();}catch{}throw new IOException("Local rendering timed out.");}
    drainOut.Wait(2000);drainErr.Wait(2000);
    token.ThrowIfCancellationRequested();
    if(p.ExitCode!=0||!File.Exists(result))throw new IOException("Could not render locally. Check the file format and password protection.");
   }finally{reg.Dispose();}
  }
 }
 public static BitmapSource Svg(byte[] data){
  var dir=Folder();
  try{
   File.WriteAllBytes(Path.Combine(dir,"image.svg"),data);
   string png=Path.Combine(dir,"image.png");
   Run("resvg.exe","image.svg image.png",dir,png);
   using(var s=File.OpenRead(png)){var b=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);b.Freeze();return b;}
  }finally{Clean(dir);}
 }
 internal sealed class OfficeRenderer : IDocumentRenderer {
 static string CreateProfile(){
  string profile=Path.Combine(Path.GetTempPath(),"db"+Guid.NewGuid().ToString("N").Substring(0,14));
  string user=Directory.CreateDirectory(Path.Combine(profile,"user")).FullName;
  File.WriteAllText(Path.Combine(user,"registrymodifications.xcu"),@"<?xml version=""1.0"" encoding=""UTF-8""?>
<oor:items xmlns:oor=""http://openoffice.org/2001/registry"">
<item oor:path=""/org.openoffice.Office.Common/Security/Scripting""><prop oor:name=""MacroSecurityLevel"" oor:op=""fuse""><value>3</value></prop><prop oor:name=""DisableMacrosExecution"" oor:op=""fuse""><value>true</value></prop></item>
<item oor:path=""/org.openoffice.Office.Calc/Content/Update""><prop oor:name=""Link"" oor:op=""fuse""><value>2</value></prop></item>
</oor:items>");
  return profile;
 }
 public string RenderPdf(string file){
  var dir=Folder();
  string profile=CreateProfile();
  try{
   string input="input"+Path.GetExtension(file).ToLowerInvariant();
   File.Copy(file,Path.Combine(dir,input));
   string result=Path.Combine(dir,"input.pdf");
   Run(@"office\program\soffice.com","\"-env:UserInstallation="+new Uri(profile).AbsoluteUri.Replace("{","%7B").Replace("}","%7D")+"\" --headless --norestore --nodefault --nofirststartwizard --convert-to pdf --outdir \""+dir+"\" \""+Path.Combine(dir,input)+"\"",dir,result);
   var pdf=Path.Combine(root,Path.GetFileName(dir)+".pdf");
   File.Move(result,pdf);return pdf;
  }finally{
   Clean(dir);
   try{Directory.Delete(profile,true);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 public void Convert(string file,string format,string outputExt,string inFilter,string destination,CancellationToken token){
  var dir=Folder();
  string profile=CreateProfile();
  try{
   token.ThrowIfCancellationRequested();
   string input="input"+Path.GetExtension(file).ToLowerInvariant();
   File.Copy(file,Path.Combine(dir,input));
   string result=Path.Combine(dir,"input"+outputExt);
   string filterArg=string.IsNullOrEmpty(inFilter)?"":"\"--infilter="+inFilter+"\" ";
   Run(@"office\program\soffice.com","\"-env:UserInstallation="+new Uri(profile).AbsoluteUri.Replace("{","%7B").Replace("}","%7D")+"\" --headless --norestore --nodefault --nofirststartwizard "+filterArg+"--convert-to \""+format+"\" --outdir \""+dir+"\" \""+Path.Combine(dir,input)+"\"",dir,result,token);
   token.ThrowIfCancellationRequested();
   if(File.Exists(destination))File.Delete(destination);
   File.Move(result,destination);
  }finally{
   Clean(dir);
   try{Directory.Delete(profile,true);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
}
}
partial class Studio {
 async void PreviewLayout(){
  var doc=active;
  if(loading||doc==null||doc.Desk==null)return;
  loading=true;
  try{
   doc.Desk.FlushVisual();
   if(doc.Desk.Dirty)throw new IOException("Save your edits before opening the print layout.");
   Button("OfficePdf").IsEnabled=false;Button("OfficePdf").Content="Rendering…";
   var file=doc.SourcePath;
   string pdf=await Task.Run(()=>DocumentEngine.Layout(file));
   var view=new Document{Name=Path.GetFileNameWithoutExtension(file)+" – print layout.pdf",SourcePath=pdf};
   int count=Pdf.Count(pdf);
   if(count<1)throw new IOException("No printable pages.");
   for(int i=0;i<count;i++)view.Items.Add(new Page{FileName=pdf,Index=i});
   if(!tabs.Items.Contains(doc))return;
   tabs.Items.Add(view);
   if(active==doc){tabs.SelectedItem=view;tabs.ScrollIntoView(view);}
  }catch(Exception e){if(!argsTesting)System.Windows.MessageBox.Show(window,e.Message,"Print layout");else Status(e.Message);}
  finally{loading=false;Button("OfficePdf").IsEnabled=true;Button("OfficePdf").Content="Print layout";}
 }
}







