using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

static class DocumentConvert {
 internal const string Extensions="*.pdf;*.docx;*.xlsx;*.pptx;*.doc;*.xls;*.ppt;*.pps;*.ppsx;*.odt;*.ods;*.odp;*.odg;*.rtf";
 public static bool Handles(string file){
  string ext=Conversion.Extension(file);
  return ext.Length>0 && Extensions.Split(';').Contains("*."+ext);
 }
 public static string[] TargetsFor(string file){
  switch(Conversion.Extension(file)){
   case "pdf": return new[]{"DOCX","DOCX (OCR)","ODT","TXT"};
   case "docx": return new[]{"ODT","PDF","RTF","TXT"};
   case "odt": return new[]{"DOCX","PDF","RTF","TXT"};
   case "doc": case "rtf": return new[]{"DOCX","ODT","PDF","RTF","TXT"};
   case "xlsx": return new[]{"ODS","PDF","CSV"};
   case "ods": return new[]{"XLSX","PDF","CSV"};
   case "xls": return new[]{"XLSX","ODS","PDF","CSV"};
   case "pptx": return new[]{"ODP","PDF"};
   case "odp": return new[]{"PPTX","PDF"};
   case "ppt": case "pps": case "ppsx": return new[]{"PPTX","ODP","PDF"};
   case "odg": return new[]{"PDF"};
   default: return new string[0];
  }
 }
 public static string OutputExtension(string target){
  return target=="DOCX (OCR)"?".docx":"."+target.ToLowerInvariant();
 }
 public static string Explain(string target){
  switch(target){
   case "DOCX": return "Editable Word document via local layout import. Complex PDF columns or tables may shift.";
   case "DOCX (OCR)": return "Runs local Windows OCR on each page to build an editable Word file. Review recognized text.";
   case "ODT": return "Editable OpenDocument text file converted locally with macros disabled.";
   case "ODS": return "Editable OpenDocument spreadsheet converted locally. Check complex formulas.";
   case "ODP": return "Editable OpenDocument presentation converted locally. Check slide layouts.";
   case "XLSX": return "Editable Excel workbook converted locally. Review formulas and formatting.";
   case "PPTX": return "Editable PowerPoint deck converted locally. Review slide layouts and fonts.";
   case "CSV": return "Exports the active worksheet as comma-separated values. Formulas become values.";
   case "RTF": return "Rich Text copy converted locally. Complex styles may simplify.";
   case "TXT": return "Plain UTF-8 text extraction. Formatting, tables and images are omitted.";
   case "PDF": return "Layout-preserving PDF copy rendered locally with macros disabled.";
   default: return "Converted locally on this computer.";
  }
 }
 public static void Run(string source,string target,string temp,Action<int> report,CancellationToken token){
  token.ThrowIfCancellationRequested();
  string ext=Conversion.Extension(source);
  if(target=="DOCX (OCR)"){
   if(ext!="pdf")throw new IOException("OCR Word export requires a PDF file.");
   PdfToDocxOcr(source,temp,report,token);
   return;
  }
  if(target=="TXT" && ext=="pdf"){
   int total=Pdf.Count(source);
   var builder=new StringBuilder();
   for(int i=0;i<total;i++){
    token.ThrowIfCancellationRequested();
    builder.AppendLine(Pdf.Text(new Page{FileName=source,Index=i}));
    if(total>0)report((int)Math.Min(99,(i+1)*100.0/total));
   }
   File.WriteAllText(temp,builder.ToString(),new UTF8Encoding(false));
   return;
  }
  string loTarget=target=="TXT"?"txt:Text":target.ToLowerInvariant();
  string inFilter=ext=="pdf" && (target=="DOCX" || target=="ODT")?"writer_pdf_import":null;
  report(15);
  string outExt=OutputExtension(target);
  DocumentEngine.Convert(source,loTarget,outExt,inFilter,temp,token);
  report(99);
 }
 static void PdfToDocxOcr(string pdfPath,string docxPath,Action<int> report,CancellationToken token){
  int total=Pdf.Count(pdfPath);
  if(total<1)throw new IOException("PDF contains no readable pages.");
  var pages=new List<string>(total);
  for(int i=0;i<total;i++){
   token.ThrowIfCancellationRequested();
   var bmp=Pdf.Render(new Page{FileName=pdfPath,Index=i},1800);
   bmp.Freeze();
   string text=Recognition.Read(bmp).GetAwaiter().GetResult();
   pages.Add(text??"");
   report((int)Math.Min(95,(i+1)*95.0/total));
  }
  token.ThrowIfCancellationRequested();
  WriteSimpleDocx(docxPath,pages);
  report(99);
 }
 static void WriteSimpleDocx(string path,List<string> pageTexts){
  XNamespace w="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
  var body=new XElement(w+"body");
  for(int p=0;p<pageTexts.Count;p++){
   if(p>0)body.Add(new XElement(w+"p",new XElement(w+"r",new XElement(w+"br",new XAttribute(w+"type","page")))));
   string[] lines=pageTexts[p].Replace("\r\n","\n").Replace('\r','\n').Split('\n');
   foreach(string raw in lines){
    string clean=StripInvalidXml(raw);
    var t=new XElement(w+"t",clean);
    if(clean.StartsWith(" ")||clean.EndsWith(" "))
     t.SetAttributeValue(XNamespace.Xml+"space","preserve");
    body.Add(new XElement(w+"p",new XElement(w+"r",t)));
   }
  }
  body.Add(new XElement(w+"sectPr"));
  var documentXml=new XDocument(
   new XDeclaration("1.0","UTF-8","yes"),
   new XElement(w+"document",new XAttribute(XNamespace.Xmlns+"w",w),body));
  XNamespace ct="http://schemas.openxmlformats.org/package/2006/content-types";
  var typesXml=new XDocument(
   new XDeclaration("1.0","UTF-8","yes"),
   new XElement(ct+"Types",
    new XElement(ct+"Default",new XAttribute("Extension","rels"),new XAttribute("ContentType","application/vnd.openxmlformats-package.relationships+xml")),
    new XElement(ct+"Default",new XAttribute("Extension","xml"),new XAttribute("ContentType","application/xml")),
    new XElement(ct+"Override",new XAttribute("PartName","/word/document.xml"),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"))));
  XNamespace rel="http://schemas.openxmlformats.org/package/2006/relationships";
  var relsXml=new XDocument(
   new XDeclaration("1.0","UTF-8","yes"),
   new XElement(rel+"Relationships",
    new XElement(rel+"Relationship",
     new XAttribute("Id","rId1"),
     new XAttribute("Type","http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
     new XAttribute("Target","word/document.xml"))));
  using(var stream=File.Create(path))
  using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)){
   WriteXml(zip,"[Content_Types].xml",typesXml);
   WriteXml(zip,"_rels/.rels",relsXml);
   WriteXml(zip,"word/document.xml",documentXml);
  }
 }
 static void WriteXml(ZipArchive zip,string name,XDocument doc){
  var entry=zip.CreateEntry(name,CompressionLevel.Optimal);
  using(var s=entry.Open())doc.Save(s);
 }
 static string StripInvalidXml(string s){
  if(string.IsNullOrEmpty(s))return "";
  var sb=new StringBuilder(s.Length);
  foreach(char c in s){
   if(c=='\t'||c=='\n'||c=='\r'||(c>=0x20&&c<=0xD7FF)||(c>=0xE000&&c<=0xFFFD))sb.Append(c);
  }
  return sb.ToString();
 }
}
