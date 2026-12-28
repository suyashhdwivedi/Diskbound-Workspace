using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;

static class Milestone6Tests {
 public static void Run(string dir){
  // 1. ArchiveDesk: create + safe extract + Zip Slip block
  string sampleFile=Path.Combine(dir,"zip-src.txt");
  File.WriteAllText(sampleFile,"Archive payload");
  string zipPath=Path.Combine(dir,"m6-pack.zip");
  ArchiveDesk.CreateArchive(zipPath,new[]{sampleFile});
  string outDir=Path.Combine(dir,"m6-extracted");
  if(ArchiveDesk.ExtractSafe(zipPath,outDir,null)!=1||File.ReadAllText(Path.Combine(outDir,"zip-src.txt"))!="Archive payload")
   throw new Exception("ArchiveDesk round-trip failed");
  new ArchiveDesk(zipPath);
  string existing=Path.Combine(outDir,"zip-src.txt");
  File.WriteAllText(existing,"My original");
  if(ArchiveDesk.ExtractSafe(zipPath,outDir,null)!=0)throw new Exception("Expected skip");
  ArchiveDesk.ExtractSafe(zipPath,outDir,null,path=>ArchiveDesk.Conflict.KeepBoth);
  if(File.ReadAllText(Path.Combine(outDir,"zip-src (1).txt"))!="Archive payload")throw new Exception("Keep both");
  try{
   ArchiveDesk.ExtractSafe(zipPath,outDir,null,path=>ArchiveDesk.Conflict.Cancel);
   throw new Exception("Expected cancellation");
  }catch(OperationCanceledException){}
  if(File.ReadAllText(existing)!="My original")throw new Exception("Original changed");
  ArchiveDesk.ExtractSafe(zipPath,outDir,null,path=>ArchiveDesk.Conflict.Replace);
  if(File.ReadAllText(existing)!="Archive payload"||Directory.GetFiles(outDir,"*.tmp").Length!=0)throw new Exception("Replace");

  string second=Path.Combine(dir,"second.txt");
  File.WriteAllText(second,"Updated");
  File.WriteAllText(Path.Combine(outDir,"second.txt"),"Before");
  string batch=Path.Combine(dir,"batch.zip");
  ArchiveDesk.CreateArchive(batch,new[]{sampleFile,second});
  File.WriteAllText(existing,"Unchanged");
  int decisions=0;
  try{
   ArchiveDesk.ExtractSafe(batch,outDir,null,path=>++decisions==1?ArchiveDesk.Conflict.Replace:ArchiveDesk.Conflict.Cancel);
   throw new Exception("Batch cancel ignored");
  }catch(OperationCanceledException){}
  if(File.ReadAllText(existing)!="Unchanged"||File.ReadAllText(Path.Combine(outDir,"second.txt"))!="Before")
   throw new Exception("Cancelled extraction changed files");
  foreach(string invalid in new[]{"COM1.txt","NUL","hidden\u202efile","file."}){
   try{FileSafety.ArchivePart(invalid);throw new Exception("Unexpected archive name");}catch(IOException){}
  }
  foreach(string ext in new[]{"doc","xls","ppt","pps","rtf","pdf"}){
   string bad=Path.Combine(dir,"m6-wrong."+ext);
   File.WriteAllText(bad,"Wrong format");
   try{FileSafety.OfficeInput(bad);throw new Exception("Accepted wrong "+ext);}catch(IOException){}
  }
  string cancelled=Path.Combine(dir,"cancelled.doc");
  try{FileSafety.CopyOfficeInput(sampleFile,cancelled,new CancellationToken(true));throw new Exception("Copy ignored cancellation");}
  catch(OperationCanceledException){}
  if(File.Exists(cancelled))throw new Exception("Cancelled copy created a file");
  string drawing=Path.Combine(dir,"m6-depth.svg");
  File.WriteAllText(drawing,"<svg>"+String.Concat(System.Linq.Enumerable.Repeat("<g>",130))+
   String.Concat(System.Linq.Enumerable.Repeat("</g>",130))+"</svg>");
  try{Modern.Read(drawing,0);throw new Exception("Deep SVG accepted");}catch(IOException){}
  int test=0;
  foreach(string part in new[]{"word/vbaProject.bin","../extra.xml","word/activeX/control.xml","word/_rels/document.xml.rels"}){
   string doc=Path.Combine(dir,"m6-parts-"+(++test)+".docx");
   using(var z=ZipFile.Open(doc,ZipArchiveMode.Create)){
    using(var s=new StreamWriter(z.CreateEntry("word/document.xml").Open()))s.Write("<document/>");
    using(var s=new StreamWriter(z.CreateEntry(part).Open()))s.Write("<Relationship TargetMode='External' Type='image'/>");
   }
   try{Office.Open(doc);throw new Exception("Unexpected package part accepted");}catch(IOException){}
  }
  FileSafety.Pixels(300,200);
  try{FileSafety.Pixels(9000,9000);throw new Exception("Image limit ignored");}catch(IOException){}
  string evilZip=Path.Combine(dir,"m6-evil.zip");
  using(var z=ZipFile.Open(evilZip,ZipArchiveMode.Create)){
   var e=z.CreateEntry("../../escape.txt");
   using(var s=new StreamWriter(e.Open()))s.Write("blocked");
  }
  bool blocked=false;
  try{ArchiveDesk.ExtractSafe(evilZip,Path.Combine(dir,"m6-safe"),null);}catch(IOException){blocked=true;}
  if(!blocked)throw new Exception("Zip Slip traversal was NOT blocked!");

  // 2. BookDesk: EPUB reader test
  string epub=Path.Combine(dir,"m6-book.epub");
  using(var z=ZipFile.Open(epub,ZipArchiveMode.Create)){
   WriteEntry(z,"mimetype","application/epub+zip");
   WriteEntry(z,"META-INF/container.xml","<?xml version=\"1.0\"?><container version=\"1.0\" xmlns=\"urn:oasis:names:tc:opendocument:xmlns:container\"><rootfiles><rootfile full-path=\"OEBPS/content.opf\" media-type=\"application/oebps-package+xml\"/></rootfiles></container>");
   WriteEntry(z,"OEBPS/content.opf","<?xml version=\"1.0\"?><package xmlns=\"http://www.idpf.org/2007/opf\" version=\"2.0\"><metadata xmlns:dc=\"http://purl.org/dc/elements/1.1/\"><dc:title>Sample Book</dc:title></metadata><manifest><item id=\"c1\" href=\"ch1.xhtml\" media-type=\"application/xhtml+xml\"/></manifest><spine><itemref idref=\"c1\"/></spine></package>");
   WriteEntry(z,"OEBPS/ch1.xhtml","<html><head><title>First Chapter</title></head><body><h1>First Chapter</h1><p>Hello EPUB world &amp; Diskbound.</p></body></html>");
  }
  string title;
  var chapters=BookDesk.ReadBook(epub,out title);
  if(title!="Sample Book"||chapters.Count!=1||!chapters[0].Body.Contains("Hello EPUB world & Diskbound."))
   throw new Exception("EPUB read failed");
  new BookDesk(epub);

  // 3. Modern: bundled ICO decode via Magick.NET
  string ico=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Diskbound.ico");
  if(File.Exists(ico)&&Modern.Read(ico,0).PixelWidth<16)throw new Exception("ICO read failed");

  // 4. TextDesk: SRT subtitle open/edit
  string srt=Path.Combine(dir,"m6-sub.srt");
  File.WriteAllText(srt,"1\n00:00:00,000 --> 00:00:01,000\nHello\n");
  var td=new TextDesk(srt,p=>{});
  if(!td.GetText().Contains("Hello"))throw new Exception("SRT open failed");

  // 5. TrimDialog: live FFmpeg clip trim
  string video=Path.Combine(dir,"Sound & video.mp4");
  if(File.Exists(video)){
   string clip=TrimDialog.RunTrim(video,"00:00:00","00:00:01",false,CancellationToken.None);
   if(!File.Exists(clip)||new FileInfo(clip).Length<1000)throw new Exception("FFmpeg trim failed");
  }
 }
 static void WriteEntry(ZipArchive z,string name,string content){
  using(var w=new StreamWriter(z.CreateEntry(name).Open(),new UTF8Encoding(false)))w.Write(content);
 }
}
