using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Studio {
 async Task TestConversion(string directory){
  string folder=Path.Combine(directory,"Batch outputs");
  Directory.CreateDirectory(folder);
  string video=Path.Combine(directory,"Sound & video.mp4"),silent=Path.Combine(directory,"motion.mp4"),photo=Path.Combine(directory,"test.png");
  if(!File.Exists(video))throw new Exception("Missing conversion fixture");
  string heic=Path.Combine(directory,"still.heic");
  if(File.Exists(heic)&&Modern.Read(heic,0).PixelWidth<1)throw new Exception("HEIC");
  string multi=Path.Combine(directory,"multi.tiff");
  var tiff=new TiffBitmapEncoder();
  tiff.Frames.Add(BitmapFrame.Create(Modern.Read(Path.Combine(directory,"mark.svg"),0)));
  tiff.Frames.Add(BitmapFrame.Create(Modern.Apply(tiff.Frames[0],"Half")));
  using(var output=File.Create(multi))tiff.Save(output);
  if(Modern.TiffCount(multi)!=2||Modern.Read(multi,1).PixelWidth!=512)throw new Exception("Multi-page TIFF");
  var illustration=Modern.Read(Path.Combine(directory,"mark.svg"),0);
  if(Modern.Apply(illustration,"Half").PixelWidth!=512)throw new Exception("SVG resize");
  if(Modern.Animation(Path.Combine(directory,"anim.gif")).Count<2)throw new Exception("GIF frames");
  foreach(var fmt in new[]{"avif","webp"}){
   string pic=Path.Combine(directory,"verify."+fmt);
   using(var stream=File.Create(pic))Modern.Encode(illustration,stream,fmt,96);
   if(Modern.Read(pic,0).PixelWidth!=1024)throw new Exception(fmt);
  }
  var dialog=new ConverterWindow(window,new[]{silent,video});
  dialog.Window.ShowInTaskbar=false;dialog.Window.Opacity=0;
  dialog.Add(new[]{silent,video,video});
  dialog.Window.Show();
  try{
   var target=(ComboBox)dialog.Window.FindName("Target");target.SelectedItem="MP3";
   await dialog.RunBatch();
   string sound=Path.ChangeExtension(video,".mp3");
   if(!File.Exists(sound)||File.Exists(Path.ChangeExtension(silent,".mp3")))throw new Exception("Batch failure handling: "+((TextBlock)dialog.Window.FindName("Message")).Text);
   var root=(FrameworkElement)dialog.Window.Content;root.UpdateLayout();
   var capture=new RenderTargetBitmap((int)dialog.Window.ActualWidth,(int)dialog.Window.ActualHeight,96,96,PixelFormats.Pbgra32);
   capture.Render(root);using(var output=File.Create(Path.Combine(directory,"converter.png")))Export.Encode(capture,output,new PngBitmapEncoder());
  }finally{dialog.Window.Close();}
  await Task.Run(()=>{
   Func<string,string,string> convert=(file,fmt)=>{
    try{return Conversion.Run(file,folder,fmt,1,p=>{},CancellationToken.None);}
    catch(Exception ex){throw new IOException("Converter "+Path.GetExtension(file)+" to "+fmt,ex);}
   };
   string copy=Conversion.Run(video,folder,"MOV",3,p=>{},CancellationToken.None);
   if(!File.Exists(copy))throw new Exception("Copy streams");
   string mov=convert(video,"MOV");
   string mp4=convert(mov,"MP4");
   string mkv=convert(mp4,"MKV");convert(mkv,"WEBM");
   string mp3=convert(mov,"MP3");var wave=convert(mp3,"WAV");
   foreach(string fmt in new[]{"FLAC","AAC","OPUS","OGG","M4A"})convert(wave,fmt);
   var before=File.ReadAllBytes(mp3);
   string duplicate=convert(wave,"MP3");
   if(duplicate==mp3||!before.SequenceEqual(File.ReadAllBytes(mp3)))throw new Exception("Overwrite");
   foreach(string fmt in new[]{"PDF","JPG","BMP","TIF","AVIF"})convert(photo,fmt);
   string webp=convert(photo,"WEBP");string png=convert(webp,"PNG");
   if(new FileInfo(png).Length<100)throw new Exception("WebP to PNG");
   var malformed=Path.Combine(directory,"bad.mov");File.WriteAllText(malformed,"invalid");
   try{convert(malformed,"MP4");throw new Exception("Bad input published");}catch(IOException){}
   using(var stop=new CancellationTokenSource()){
    bool cancelled=false;
    try{Conversion.Run(silent,folder,"WEBM",2,p=>stop.Cancel(),stop.Token);}
    catch(OperationCanceledException){cancelled=true;}
    if(!cancelled||File.Exists(Path.Combine(folder,"motion.webm")))throw new Exception("Cancel did not interrupt");
   }
   if(Directory.EnumerateFiles(folder,".diskbound-*").Any())throw new Exception("Leaked partial file");
  });
  if(Pdf.Count(Path.Combine(folder,"test.pdf"))!=1)throw new Exception("Batch PDF");
 }
 async Task TestDocumentConversions(string directory){
  string folder=Path.Combine(directory,"Doc outputs");
  Directory.CreateDirectory(folder);
  string docx=Path.Combine(directory,"Blank.docx");
  string xlsx=Path.Combine(directory,"Blank.xlsx");
  string pptx=Path.Combine(directory,"Blank.pptx");
  string pdf=Path.Combine(directory,"sample.pdf");
  string rtf=Path.Combine(directory,"example.rtf");
  string scanPdf=Path.Combine(directory,"scan-for-ocr.pdf");
  // Build a raster-only PDF (no embedded text layer) so DOCX (OCR) is always exercised.
  string scanPng=Path.Combine(directory,"scan-for-ocr.png");
  var rendered=Pdf.Render(new Page{FileName=pdf,Index=0},1200);
  rendered.Freeze();
  using(var s=File.Create(scanPng))Export.Encode(rendered,s,new PngBitmapEncoder());
  await Run(new List<Page>{new Page{FileName=scanPng,Index=-1}},scanPdf,"pdf");
  await Task.Run(()=>{
   Func<string,string,string> go=(file,fmt)=>Conversion.Run(file,folder,fmt,1,p=>{},CancellationToken.None);
   Action<string,string> checkZip=(file,part)=>{
    using(var z=System.IO.Compression.ZipFile.OpenRead(file)){
     if(z.GetEntry(part)==null)throw new Exception("Missing "+part+" in "+Path.GetFileName(file));
    }
   };
   // DOCX <-> ODT + PDF
   string odt=go(docx,"ODT");checkZip(odt,"content.xml");
   string docxBack=go(odt,"DOCX");checkZip(docxBack,"word/document.xml");
   string docxPdf=go(docx,"PDF");if(Pdf.Count(docxPdf)<1)throw new Exception("DOCX to PDF");
   // XLSX <-> ODS + CSV
   string ods=go(xlsx,"ODS");checkZip(ods,"content.xml");
   string xlsxBack=go(ods,"XLSX");checkZip(xlsxBack,"xl/workbook.xml");
   string csv=go(xlsx,"CSV");if(new FileInfo(csv).Length==0)throw new Exception("XLSX to CSV");
   // PPTX <-> ODP
   string odp=go(pptx,"ODP");checkZip(odp,"content.xml");
   string pptxBack=go(odp,"PPTX");checkZip(pptxBack,"ppt/presentation.xml");
   // RTF -> DOCX
   if(File.Exists(rtf)){
    string rtfDocx=go(rtf,"DOCX");checkZip(rtfDocx,"word/document.xml");
   }
   // Digital PDF -> DOCX, ODT, TXT
   string pdfDocx=go(pdf,"DOCX");checkZip(pdfDocx,"word/document.xml");
   string pdfOdt=go(pdf,"ODT");checkZip(pdfOdt,"content.xml");
   string pdfTxt=go(pdf,"TXT");if(!File.ReadAllText(pdfTxt).Contains("Diskbound"))throw new Exception("PDF to TXT");
   // Scanned PDF -> DOCX (OCR)
   string ocrDocx=go(scanPdf,"DOCX (OCR)");
   checkZip(ocrDocx,"word/document.xml");
   using(var z=System.IO.Compression.ZipFile.OpenRead(ocrDocx)){
    using(var r=new StreamReader(z.GetEntry("word/document.xml").Open())){
     string xml=r.ReadToEnd();
     if(!xml.Contains("Diskbound"))throw new Exception("OCR DOCX missed expected text");
    }
   }
   if(Directory.EnumerateFiles(folder,".diskbound-*").Any())throw new Exception("Leaked temp doc conversion file");
  });
 }
}





