using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Office {
 public static bool ExternalEnabled=true;
 public const string Extensions="*.docx;*.xlsx;*.pptx";
 public static bool Supports(string path){return Extensions.Split(';').Contains("*"+Path.GetExtension(path).ToLowerInvariant());}
 internal static XDocument Read(ZipArchiveEntry entry){
  if(entry==null)throw new InvalidDataException("Missing Office document content.");
  using(var stream=entry.Open())
  using(var reader=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16000000}))
   return XDocument.Load(reader,LoadOptions.PreserveWhitespace);
 }
 static string Text(XElement item){
  return string.Concat(item.Descendants().Where(e=>e.Name.LocalName=="t").Select(e=>e.Value));
 }
 public static List<Page> Open(string file){
  var result=new List<Page>();
  using(var zip=ZipFile.OpenRead(file)){
   if(zip.Entries.Sum(e=>e.Length)>256000000)throw new InvalidDataException("Office preview limit exceeded.");
   string ext=Path.GetExtension(file).ToLowerInvariant();
   if(ext==".docx"){
    var doc=Read(zip.GetEntry("word/document.xml"));
    Add(result,file,"Document",doc.Descendants().Where(e=>e.Name.LocalName=="p").Select(Text));
   }else if(ext==".pptx"){
    foreach(var slide in zip.Entries.Where(e=>Regex.IsMatch(e.FullName,@"^ppt/slides/slide\d+\.xml$")).OrderBy(e=>int.Parse(Regex.Match(e.Name,@"\d+").Value))){
     Add(result,file,"Slide "+Regex.Match(slide.Name,@"\d+").Value,Read(slide).Descendants().Where(e=>e.Name.LocalName=="p").Select(Text));
    }
   }else{
    var shared=zip.GetEntry("xl/sharedStrings.xml");
    var strings=shared==null?new string[0]:Read(shared).Descendants().Where(e=>e.Name.LocalName=="si").Select(Text).ToArray();
    foreach(var sheet in zip.Entries.Where(e=>Regex.IsMatch(e.FullName,@"^xl/worksheets/sheet\d+\.xml$")).OrderBy(e=>int.Parse(Regex.Match(e.Name,@"\d+").Value))){
     var rows=new List<string>();
     foreach(var row in Read(sheet).Descendants().Where(e=>e.Name.LocalName=="row")){
      var cells=new List<string>();
      foreach(var cell in row.Elements().Where(e=>e.Name.LocalName=="c")){
       var value=cell.Elements().FirstOrDefault(e=>e.Name.LocalName=="v");
       string content=value==null?Text(cell):value.Value;
       int index;
       if((string)cell.Attribute("t")=="s" && int.TryParse(content,out index) && index>=0 && index<strings.Length)content=strings[index];
       cells.Add((string)cell.Attribute("r")+"  "+content);
      }
      rows.Add(string.Join("     |     ",cells));
     }
     Add(result,file,"Sheet "+Regex.Match(sheet.Name,@"\d+").Value,rows);
    }
   }
  }
  if(result.Count==0)throw new InvalidDataException("No supported content found.");
  return result;
 }
 static void Add(List<Page> pages,string file,string label,IEnumerable<string> paragraphs){
  var lines=new List<string>();
  foreach(string paragraph in paragraphs){
   foreach(string line in paragraph.Replace("\r","").Split('\n')){
    for(int start=0;start<Math.Max(1,line.Length);start+=72){
     if(lines.Count==36){Finish(pages,file,label,lines);lines.Clear();}
     lines.Add(line.Substring(start,Math.Min(72,line.Length-start)));
    }
   }
  }
  Finish(pages,file,label,lines);
 }
 static void Finish(List<Page> pages,string file,string label,List<string> lines){
  if(pages.Count>=1000)throw new InvalidDataException("Preview exceeds 1,000 pages.");
  pages.Add(new Page{FileName=file,Index=-1,OfficeText=string.Join("\n",lines),Section=label+"   ·   "+(pages.Count+1)});
 }
 public static BitmapSource Render(Page item){
  var visual=new DrawingVisual();
  using(var dc=visual.RenderOpen()){
   dc.DrawRectangle(Brushes.White,null,new Rect(0,0,1240,1754));
   Draw(dc,item.Section,40,80,"Segoe UI Semibold");
   Draw(dc,item.OfficeText,23,185,"Consolas");
  }
  var image=new RenderTargetBitmap(1240,1754,96,96,PixelFormats.Pbgra32);
  image.Render(visual);image.Freeze();return image;
 }
 static void Draw(DrawingContext dc,string text,int size,int y,string font){
  var formatted=new FormattedText(text,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(font),size,Brushes.Black,1);
  formatted.LineHeight=40;
  dc.DrawText(formatted,new Point(85,y));
 }
}


