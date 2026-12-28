using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;

// Local offline EPUB reader (pure .NET ZIP + XXE-safe XML, zero extra licenses).
sealed class BookDesk : UserControl {
 public const string Extensions="*.epub";
 public static bool Supports(string path){
  return string.Equals(Path.GetExtension(path??""),".epub",StringComparison.OrdinalIgnoreCase);
 }
 public sealed class Chapter {
  public string Title {get;set;}
  public string Body {get;set;}
  public override string ToString(){return Title;}
 }
 public List<Chapter> Chapters {get;private set;}
 public string BookTitle {get;private set;}
 readonly ListBox list=new ListBox{Width=230,BorderThickness=new Thickness(0)};
 readonly FlowDocumentScrollViewer reader=new FlowDocumentScrollViewer{Padding=new Thickness(24,18,24,18)};
 readonly TextBox search=new TextBox{Width=160,Height=26,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0)};
 readonly TextBlock status=new TextBlock{Margin=new Thickness(12,6,12,6),FontSize=12};
 double fontSize=16;
 int current=-1;

 internal static Tuple<string,List<Chapter>> Prepare(string file){
  string title;
  var chapters=ReadBook(file,out title);
  return Tuple.Create(title,chapters);
 }
 public BookDesk(string file):this(Prepare(file)){}
 internal BookDesk(Tuple<string,List<Chapter>> book){
  Chapters=book.Item2;
  BookTitle=book.Item1;
  if(Chapters.Count==0)throw new IOException("This EPUB contains no readable chapters.");

  SetResourceReference(BackgroundProperty,"Surface");
  SetResourceReference(ForegroundProperty,"Ink");
  var root=new DockPanel{Margin=new Thickness(8,3,8,6)};
  Content=root;

  var toolbar=new Border{CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,0,6),Padding=new Thickness(6,3,6,3)};
  toolbar.SetResourceReference(BackgroundProperty,"Bar");
  var bar=new WrapPanel();toolbar.Child=bar;
  DockPanel.SetDock(toolbar,Dock.Top);root.Children.Add(toolbar);

  MakeBtn(bar,"← Prev",()=>OpenChapter(Math.Max(0,current-1)),"Previous chapter");
  MakeBtn(bar,"Next →",()=>OpenChapter(Math.Min(Chapters.Count-1,current+1)),"Next chapter");
  MakeBtn(bar,"A−",()=>{fontSize=Math.Max(11,fontSize-2);OpenChapter(current);},"Smaller text");
  MakeBtn(bar,"A+",()=>{fontSize=Math.Min(30,fontSize+2);OpenChapter(current);},"Larger text");
  MakeBtn(bar,"Chapters",()=>{list.Visibility=list.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;},"Show or hide chapter list");
  bar.Children.Add(new TextBlock{Text="Find",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)});
  search.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter)FindInBook();};
  bar.Children.Add(search);
  MakeBtn(bar,"Go",FindInBook,"Find next chapter containing this phrase");

  DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);

  list.SetResourceReference(BackgroundProperty,"Bar");
  list.SetResourceReference(ForegroundProperty,"Ink");
  list.ItemsSource=Chapters;
  list.SelectionChanged+=(s,e)=>{if(list.SelectedIndex>=0&&list.SelectedIndex!=current)OpenChapter(list.SelectedIndex);};
  DockPanel.SetDock(list,Dock.Left);
  root.Children.Add(list);

  reader.SetResourceReference(BackgroundProperty,"Bar");
  reader.SetResourceReference(ForegroundProperty,"Ink");
  var frame=new Border{CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),Margin=new Thickness(6,0,0,0),Child=reader};
  frame.SetResourceReference(BorderBrushProperty,"Hover");
  root.Children.Add(frame);
  OpenChapter(0);
 }
 Button MakeBtn(Panel parent,string text,Action action,string tip){
  var b=new Button{Content=text,ToolTip=tip,MinHeight=28,Padding=new Thickness(10,3,10,3),Margin=new Thickness(2)};
  b.Click+=(s,e)=>action();
  parent.Children.Add(b);return b;
 }
 void OpenChapter(int index){
  if(index<0||index>=Chapters.Count)return;
  current=index;
  if(list.SelectedIndex!=index)list.SelectedIndex=index;
  var ch=Chapters[index];
  var doc=new FlowDocument{FontFamily=new FontFamily("Georgia"),FontSize=fontSize,PagePadding=new Thickness(32,20,32,24),ColumnWidth=760};
  doc.Blocks.Add(new Paragraph(new Run(ch.Title)){FontFamily=new FontFamily("Segoe UI"),FontSize=fontSize+6,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,14)});
  foreach(string para in ch.Body.Split(new[]{"\n\n"},StringSplitOptions.RemoveEmptyEntries)){
   string clean=para.Trim();
   if(clean.Length>0)doc.Blocks.Add(new Paragraph(new Run(clean)){Margin=new Thickness(0,0,0,10),LineHeight=fontSize*1.55});
  }
  reader.Document=doc;
  if(IsLoaded)SurfaceFade.Show(reader,Equals(TryFindResource("Motion"),true),.78,155);
  status.Text=BookTitle+"  •  Chapter "+(index+1)+" of "+Chapters.Count+"  •  "+ch.Title+"  •  "+Math.Round(fontSize)+" pt";
 }
 void FindInBook(){
  string q=search.Text.Trim();if(q.Length==0)return;
  for(int step=1;step<=Chapters.Count;step++){
   int idx=(current+step)%Chapters.Count;
   if(Chapters[idx].Body.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||Chapters[idx].Title.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0){
    OpenChapter(idx);
    status.Text="Found \""+q+"\" in chapter "+(idx+1)+": "+Chapters[idx].Title;
    return;
   }
  }
  status.Text="\""+q+"\" not found in this book.";
 }
 static XDocument LoadXml(ZipArchiveEntry entry){
  using(var s=entry.Open())
  using(var xr=XmlReader.Create(s,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16000000}))
   return XDocument.Load(xr);
 }
 public static List<Chapter> ReadBook(string path,out string bookTitle){
  var result=new List<Chapter>();
  bookTitle=Path.GetFileNameWithoutExtension(path);
  using(var z=ZipFile.OpenRead(path)){
   FileSafety.Package(z);
   int remainingText=16000000;
   var container=z.GetEntry("META-INF/container.xml");
   if(container==null)throw new IOException("Invalid EPUB: missing container.xml.");
   var cdoc=LoadXml(container);
   var rootFile=cdoc.Descendants().FirstOrDefault(e=>e.Name.LocalName=="rootfile");
   string opfPath=rootFile==null?null:(string)rootFile.Attribute("full-path");
   if(string.IsNullOrEmpty(opfPath))throw new IOException("Invalid EPUB: missing OPF path.");
   var opfEntry=z.GetEntry(opfPath);
   if(opfEntry==null)throw new IOException("Invalid EPUB: missing OPF package.");
   var opf=LoadXml(opfEntry);
   var titleEl=opf.Descendants().FirstOrDefault(e=>e.Name.LocalName=="title");
   if(titleEl!=null&&!string.IsNullOrWhiteSpace(titleEl.Value))bookTitle=titleEl.Value.Trim();
   string opfDir=opfPath.Contains("/")?opfPath.Substring(0,opfPath.LastIndexOf('/')+1):"";
   var manifest=new Dictionary<string,string>(StringComparer.Ordinal);
   foreach(var item in opf.Descendants().Where(e=>e.Name.LocalName=="item")){
    string id=(string)item.Attribute("id"),href=(string)item.Attribute("href"),media=(string)item.Attribute("media-type")??"";
    if(!string.IsNullOrEmpty(id)&&!string.IsNullOrEmpty(href)&&(media.Contains("html")||href.EndsWith(".xhtml",StringComparison.OrdinalIgnoreCase)||href.EndsWith(".html",StringComparison.OrdinalIgnoreCase)||href.EndsWith(".htm",StringComparison.OrdinalIgnoreCase))){
     manifest[id]=Uri.UnescapeDataString(href.Split('#')[0]);
    }
   }
   int n=1;
   foreach(var iref in opf.Descendants().Where(e=>e.Name.LocalName=="itemref")){
    string idref=(string)iref.Attribute("idref"),href;
    if(string.IsNullOrEmpty(idref)||!manifest.TryGetValue(idref,out href))continue;
    string full=ResolveZipPath(opfDir,href);
    var entry=z.GetEntry(full);
    if(entry==null)continue;
    if(n>2000)throw new IOException("Too many book chapters.");
    using(var stream=entry.Open()){
     string html=FileSafety.ReadChapter(stream,ref remainingText);
     string chTitle=ExtractTitle(html,"Chapter "+n);
     string body=HtmlToText(html);
     result.Add(new Chapter{Title=chTitle,Body=body});
     n++;
    }
   }
  }
  return result;
 }
 static string ResolveZipPath(string baseDir,string relative){
  string combined=(baseDir+relative).Replace('\\','/');
  var parts=new List<string>();
  foreach(string seg in combined.Split('/')){
   if(seg==""||seg==".")continue;
   if(seg==".."){if(parts.Count>0)parts.RemoveAt(parts.Count-1);}
   else parts.Add(seg);
  }
  return string.Join("/",parts);
 }
 static string ExtractTitle(string html,string fallback){
  var m=Regex.Match(html,@"<(h1|h2|title)\b[^>]*>(.*?)</\1>",RegexOptions.IgnoreCase|RegexOptions.Singleline);
  if(m.Success){
   string t=WebUtility.HtmlDecode(Regex.Replace(m.Groups[2].Value,@"<[^>]+>","")).Trim();
   if(t.Length>0&&t.Length<=120)return t;
  }
  return fallback;
 }
 static string HtmlToText(string html){
  html=Regex.Replace(html,@"<(script|style|head)\b[^>]*>.*?</\1>","",RegexOptions.IgnoreCase|RegexOptions.Singleline);
  html=Regex.Replace(html,@"<br\s*/?>","\n",RegexOptions.IgnoreCase);
  html=Regex.Replace(html,@"</(p|div|h[1-6]|li|tr|blockquote)>","\n\n",RegexOptions.IgnoreCase);
  html=Regex.Replace(html,@"<[^>]+>","");
  html=WebUtility.HtmlDecode(html).Replace("\r\n","\n").Replace('\r','\n');
  html=Regex.Replace(html,@"[ \t]+"," ");
  html=Regex.Replace(html,@"\n{3,}","\n\n");
  return html.Trim();
 }
}
