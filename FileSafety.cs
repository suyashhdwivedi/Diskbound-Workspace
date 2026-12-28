using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

internal static class FileSafety {
 internal static void CheckName(string name){
  if(string.IsNullOrEmpty(name)||name.Length>255||name.Any(c=>char.IsControl(c)||(c>=0x202a&&c<=0x202e)||(c>=0x2066&&c<=0x2069)||c==0x200e||c==0x200f))
   throw new IOException("Use a shorter filename without control or text direction characters.");
 }
 internal static void Local(string path){
  var full=Path.GetFullPath(path);
  if(full.StartsWith(@"\\")||full.IndexOf(':',2)>=0)
   throw new IOException("Copy this file to a local folder before opening it.");
  CheckName(Path.GetFileName(full));
 }
 internal static void Limit(string file,long max){
  Local(file);
  if(new FileInfo(file).Length>max)throw new IOException("File exceeds the "+(max/1048576)+" MiB processing limit.");
 }
 internal static void ArchivePart(string part){
  CheckName(part);
  if(part=="."||part==".."||part.EndsWith(".")||part.EndsWith(" ")||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
     Regex.IsMatch(part.Split('.')[0].TrimEnd(),@"^(?:CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[1-9¹²³]|LPT[1-9¹²³])$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
   throw new IOException("Invalid archive entry name.");
 }
 internal static void Package(ZipArchive archive){
  if(archive.Entries.Count>12000)throw new InvalidDataException("Too many document parts.");
  long remaining=256000000;
  var names=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var part in archive.Entries){
   if(part.FullName.Length>1024||!names.Add(part.FullName)||part.Length>remaining||part.Length>96000000)
    throw new InvalidDataException("Ambiguous or oversized document package.");
   var name=part.FullName;
   if(name.EndsWith("/",StringComparison.Ordinal))name=name.Substring(0,name.Length-1);
   foreach(var segment in name.Split('/'))ArchivePart(segment);
   remaining-=part.Length;
  }
 }
 internal static void CopyOfficeInput(string file,string target,System.Threading.CancellationToken token){
  Local(file);
  token.ThrowIfCancellationRequested();
  using(var input=File.OpenRead(file)){
   if(input.Length>256L*1048576)throw new IOException("Document exceeds the 256 MiB processing limit.");
   using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    byte[] buf=new byte[131072];
    int n;
    while((n=input.Read(buf,0,buf.Length))>0){
     token.ThrowIfCancellationRequested();
     output.Write(buf,0,n);
    }
   }
  }
  token.ThrowIfCancellationRequested();
  OfficeInput(target);
 }
 internal static void OfficeInput(string file){
  Limit(file,256L*1048576);
  string ext=Path.GetExtension(file).ToLowerInvariant();
  byte[] signature=null;
  switch(ext){
   case ".xls":case ".doc":case ".ppt":case ".pps":
    signature=new byte[]{208,207,17,224,161,177,26,225};break;
   case ".rtf":signature=System.Text.Encoding.ASCII.GetBytes(@"{\rtf");break;
   case ".pdf":signature=System.Text.Encoding.ASCII.GetBytes("%PDF-");break;
   case ".docx":case ".xlsx":case ".pptx":case ".ppsx":
   case ".odt":case ".ods":case ".odp":case ".odg":break;
   default:throw new IOException("Unsupported document format.");
  }
  if(signature!=null){
   using(var stream=File.OpenRead(file))
    foreach(byte b in signature)if(stream.ReadByte()!=b)throw new IOException("Document header does not match the file type.");
   return;
  }
  using(var zip=ZipFile.OpenRead(file))OfficePackage(zip,ext);
 }
 internal static void OfficePackage(ZipArchive zip,string ext){
   Package(zip);
   string main=ext==".docx"?"word/document.xml":ext==".xlsx"?"xl/workbook.xml":
               (ext==".pptx"||ext==".ppsx")?"ppt/presentation.xml":"content.xml";
   if(zip.GetEntry(main)==null)throw new IOException("Missing main document part. Check the file format.");
   foreach(var e in zip.Entries){
    if(e.Name.Equals("vbaProject.bin",StringComparison.OrdinalIgnoreCase)||e.FullName.StartsWith("Basic/",StringComparison.OrdinalIgnoreCase)||
       e.FullName.StartsWith("Scripts/",StringComparison.OrdinalIgnoreCase)||e.FullName.IndexOf("/activeX/",StringComparison.OrdinalIgnoreCase)>=0||
       e.FullName.IndexOf("/macrosheets/",StringComparison.OrdinalIgnoreCase)>=0)
     throw new IOException("Export a macro-free copy before rendering.");
    if(!e.Name.EndsWith(".rels",StringComparison.OrdinalIgnoreCase)&&!e.Name.EndsWith(".xml",StringComparison.OrdinalIgnoreCase))continue;
    using(var input=e.Open())
    using(var r=XmlReader.Create(input,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16000000})){
     while(r.Read()){
      if(r.Depth>192)throw new InvalidDataException("Document structure is too deep.");
      if(r.NodeType!=XmlNodeType.Element)continue;
      if(r.LocalName=="ddeLink"||r.LocalName=="dde-source"||r.LocalName=="externalData"&&r.GetAttribute("autoUpdate")=="1")
       throw new IOException("Remove automatic document links before opening.");
      if(r.LocalName=="Relationship"&&string.Equals((r.GetAttribute("TargetMode")??"").Trim(),"External",StringComparison.OrdinalIgnoreCase)&&
         !(r.GetAttribute("Type")??"").EndsWith("/hyperlink",StringComparison.OrdinalIgnoreCase))
       throw new IOException("Embed linked resources before rendering this document.");
      if(r.LocalName=="image"||r.LocalName=="object"||r.LocalName=="section-source"){
       string href=r.GetAttribute("href","http://www.w3.org/1999/xlink");
       if(href!=null&&(href.Contains(":")||href.StartsWith("/")||href.Contains("..")||href.Contains("\\")))
        throw new IOException("Use an embedded document resource.");
      }
     }
    }
   }
 }
 internal static string ReadChapter(Stream stream,ref int remaining){
  var text=new System.Text.StringBuilder();
  var buffer=new char[8192];
  using(var reader=new StreamReader(stream,System.Text.Encoding.UTF8)){
   int read;
   while((read=reader.Read(buffer,0,buffer.Length))>0){
    if((remaining-=read)<0||text.Length+read>4000000)throw new IOException("Book text exceeds the preview limit.");
    text.Append(buffer,0,read);
   }
  }
  return text.ToString();
 }
 internal static void Pixels(long w,long h){
  if(w<=0||h<=0||w>32768||h>32768||w*h>64000000)throw new IOException("Image exceeds 64 megapixels or the 32,768 pixel side limit.");
 }
 internal static void Raster(Stream stream){
  long position=stream.Position;
  var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
  if(decoder.Frames.Count>1000)throw new IOException("Too many image frames.");
  long remaining=128000000;
  foreach(var frame in decoder.Frames){
   Pixels(frame.PixelWidth,frame.PixelHeight);
   remaining-=(long)frame.PixelWidth*frame.PixelHeight;
   if(remaining<0)throw new IOException("Image sequence exceeds the preview limit.");
  }
  stream.Position=position;
 }
 internal static byte[] PdfBytes(string file){
  Limit(file,256L*1048576);
  using(var stream=File.OpenRead(file)){
   if(stream.Length>256L*1048576)throw new IOException("PDF exceeds 256 MiB.");
   var bytes=new byte[(int)stream.Length];
   int count=0,n;
   while(count<bytes.Length&&(n=stream.Read(bytes,count,bytes.Length-count))>0)count+=n;
   if(count!=bytes.Length||System.Text.Encoding.ASCII.GetString(bytes,0,Math.Min(bytes.Length,1024)).IndexOf("%PDF-",StringComparison.Ordinal)<0)
    throw new IOException("Expected a PDF file.");
   return bytes;
  }
 }
}
