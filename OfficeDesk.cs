using System;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using Microsoft.Win32;

sealed partial class OfficeDesk:UserControl {
 string path; readonly string ext;
 readonly bool sheet,word;
 DateTime stamp;
 readonly Dictionary<string,XDocument> parts;
 readonly HashSet<string> removedParts=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> changed=new HashSet<string>();
 readonly ListBox list=new ListBox{Width=265,BorderThickness=new Thickness(0)};
 readonly TextBlock status=new TextBlock{Margin=new Thickness(12,8,12,8),TextWrapping=TextWrapping.Wrap};
 internal readonly TextBox box=new TextBox{TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,FontSize=19,Padding=new Thickness(24),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 readonly TextBox find=new TextBox{Width=132},replace=new TextBox{Width=110};
 readonly WrapPanel row=new WrapPanel(),tools=new WrapPanel();
 readonly Action<string> open;
 internal class Item : System.ComponentModel.INotifyPropertyChanged {
  public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
  public string Summary {get{return ToString();}}
  public void Update(){if(PropertyChanged!=null)PropertyChanged(this,new System.ComponentModel.PropertyChangedEventArgs("Summary"));}
  public XElement Node;
  public string File,Label,Value,LocalResult;
  public bool Locked;
  public override string ToString(){return Label+"    "+Value.Replace("\n"," ").Substring(0,Math.Min(Value.Length,65));}
 }
 readonly List<Item> entries;
 Item current;
 bool loading;
 public bool Dirty{get{return changed.Count>0;}}
 new static string Name(XElement e){return e.Name.LocalName;}
 static XElement Child(XElement e,string key){return e.Elements().FirstOrDefault(x=>Name(x)==key);}
 static string Text(XElement e){return string.Concat(e.Descendants().Where(x=>Name(x)=="t").Select(x=>x.Value));}
 // Prepare plain XML data off the UI thread. Only WPF controls are created on the dispatcher.
 internal sealed class Prepared {
  internal readonly Dictionary<string,XDocument> Parts=new Dictionary<string,XDocument>();
  internal readonly List<Item> Entries=new List<Item>();
  internal List<Page> Pages;
  internal DateTime Stamp;
 }
 internal static Prepared Prepare(string path,bool withPages=true){
  string ext=Path.GetExtension(path).ToLowerInvariant();
  bool sheet=ext==".xlsx",word=ext==".docx";
  var result=new Prepared();
  var parts=result.Parts;
  var entries=result.Entries;
  FileSafety.Limit(path,256L*1048576);
  using(var z=ZipFile.OpenRead(path)){
   result.Stamp=File.GetLastWriteTimeUtc(path);
   FileSafety.OfficePackage(z,ext);
   Func<ZipArchiveEntry,XDocument> readPart=entry=>{
    if(entry==null)throw new InvalidDataException("Missing Office document content.");
    XDocument xml;
    if(!parts.TryGetValue(entry.FullName,out xml))parts.Add(entry.FullName,xml=Office.Read(entry));
    return xml;
   };
   if(withPages)result.Pages=Office.Pages(path,z,readPart);
   if(sheet)foreach(string key in new[]{"xl/styles.xml","xl/workbook.xml"})if(z.GetEntry(key)!=null)parts.Add(key,Office.Read(z.GetEntry(key)));
   var strings=z.GetEntry("xl/sharedStrings.xml");
   var shared=strings==null?new string[0]:readPart(strings).Descendants().Where(x=>Name(x)=="si").Select(Text).ToArray();
   string pattern=word?@"^word/document\.xml$":sheet?@"^xl/worksheets/sheet\d+\.xml$":@"^ppt/slides/slide\d+\.xml$";
   foreach(var entry in z.Entries.Where(x=>Regex.IsMatch(x.FullName,pattern)).OrderBy(x=>word?0:int.Parse(Regex.Match(x.Name,@"\d+").Value))){
    var doc=readPart(entry);
    string label=word?"Text ":(sheet?"Sheet ":"Slide ")+Regex.Match(entry.Name,@"\d+").Value+"   ·   ";
    int i=0;
    foreach(var n in doc.Descendants().Where(x=>Name(x)==(sheet?"c":"t") && (sheet || x.Ancestors().Any(a=>Name(a)=="p")))){
     var item=new Item{Node=n,File=entry.FullName,Label=label+(sheet?(string)n.Attribute("r"):(++i).ToString()),Value=n.Value};
     if(sheet){
      var f=Child(n,"f");
      var value=Child(n,"v");
      int id;
      item.Value=value==null?Text(n):value.Value;
      if((string)n.Attribute("t")=="s" && int.TryParse(item.Value,out id) && id>=0 && id<shared.Length)item.Value=shared[id];
      if(f!=null){item.Value="="+f.Value;item.Locked=true;}
     }
     entries.Add(item);
    }
   }
   // Shared strings are only an input to the editor, not an editable part.
   parts.Remove("xl/sharedStrings.xml");
  }
  return result;
 }
 Button Tool(Panel p,string name,Action action){
  var b=new Button{Content=name,MinHeight=32};
  b.Click+=(s,e)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};
  p.Children.Add(b);return b;
 }
 public OfficeDesk(string file,Action<string> add):this(file,add,Prepare(file,false)){}
 internal OfficeDesk(string file,Action<string> add,Prepared prepared){
  path=file;open=add;stamp=prepared.Stamp;ext=Path.GetExtension(path).ToLowerInvariant();
  sheet=ext==".xlsx";word=ext==".docx";
  parts=prepared.Parts;entries=prepared.Entries;
  Visibility=Visibility.Collapsed;
  SetResourceReference(BackgroundProperty,"Surface");SetResourceReference(ForegroundProperty,"Ink");
  var root=new DockPanel{Margin=new Thickness(10,3,10,8)};Content=root;
  var bar=new StackPanel{Margin=new Thickness(0,0,0,8)};
  bar.SetResourceReference(BackgroundProperty,"Bar");
  DockPanel.SetDock(bar,Dock.Top);root.Children.Add(bar);
  bar.Children.Add(row);bar.Children.Add(tools);
  SaveButtons(row);
  Tool(row,"Undo",()=>box.Undo());Tool(row,"Redo",()=>box.Redo());
  Tool(row,"Cut",box.Cut);Tool(row,"Copy",box.Copy);Tool(row,"Paste",box.Paste);Tool(row,"Select all",()=>{box.Focus();box.SelectAll();});
  string app=word?"Word":sheet?"Excel":"PowerPoint";
  string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Microsoft Office\root\Office16",word?"WINWORD.EXE":sheet?"EXCEL.EXE":"POWERPNT.EXE");
  if(Office.ExternalEnabled&&File.Exists(exe))Tool(row,"Open in "+app,()=>System.Diagnostics.Process.Start(exe,"\""+path+"\""));
  if(!sheet){
   Tool(tools,"Bold",()=>Format("b"));Tool(tools,"Italic",()=>Format("i"));Tool(tools,"Underline",()=>Format("u"));
   var size=new ComboBox{ItemsSource=new[]{9,10,11,12,14,16,18,20,24,28,32,36,44,48,60,72},SelectedIndex=3,Width=54,VerticalAlignment=VerticalAlignment.Center};
   tools.Children.Add(size);Tool(tools,"Set pt",()=>Format(size.SelectedItem.ToString()));
   foreach(string a in new[]{"Left","Center","Right"})Tool(tools,a,()=>Align(a));
   if(word){
    Tool(tools,"New paragraph",InsertParagraph);
    foreach(string style in new[]{"Normal","Heading1","Heading2"})Tool(tools,style,()=>StyleParagraph(style));
   }else{
    Tool(tools,"Fade slide",()=>Transition(true));Tool(tools,"No transition",()=>Transition(false));
   }
   var fonts=new ComboBox{ItemsSource=new[]{"Calibri","Arial","Cambria","Georgia","Segoe UI","Times New Roman","Consolas"},SelectedIndex=0,VerticalAlignment=VerticalAlignment.Center};
   tools.Children.Add(fonts);Tool(tools,"Set font",()=>Font((string)fonts.SelectedItem));
  }else{
   Tool(tools,"A → Z list",()=>Sort(false));Tool(tools,"Z → A list",()=>Sort(true));
   Tool(tools,"Column stats",Stats);
   if(parts.ContainsKey("xl/styles.xml")){
    Tool(tools,"General",()=>CellStyle(0,null));Tool(tools,"0.00",()=>CellStyle(2,null));Tool(tools,"Percent",()=>CellStyle(10,null));
    foreach(string a in new[]{"Left","Center","Right"})Tool(tools,a,()=>CellStyle(-1,a.ToLowerInvariant()));
   }
  }
  find.ToolTip="Search text or address";replace.ToolTip="Replacement";
  foreach(var t in new[]{find,replace}){tools.Children.Add(new TextBlock{Text=t==find?"Find":"Replace with",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,2,0)});t.Margin=new Thickness(4);t.VerticalContentAlignment=VerticalAlignment.Center;tools.Children.Add(t);}
  Tool(tools,"Find next",Next);Tool(tools,"Replace here",Replace);
  find.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)Next();};
  DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);
  list.SetResourceReference(BackgroundProperty,"Bar");list.SetResourceReference(ForegroundProperty,"Ink");
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  list.DisplayMemberPath="Summary";list.ItemsSource=entries;list.SelectionChanged+=(s,e)=>SelectItem();root.Children.Add(list);
  box.VerticalContentAlignment=VerticalAlignment.Top;box.Background=Brushes.White;box.Foreground=Brushes.Black;box.CaretBrush=Brushes.Black;
  box.Margin=new Thickness(10,0,0,0);box.TextChanged+=(s,e)=>Edit();
  root.Children.Add(box);
  list.SelectedIndex=entries.Count==0?-1:0;
  if(entries.Count==0){box.IsReadOnly=true;status.Text="No editable text. Use Original preview or open in "+app+".";}
  BuildVisual();
  PreviewKeyDown+=(s,e)=>{if(Keyboard.Modifiers!=ModifierKeys.Control)return;
   if(e.Key==Key.F && Content==root){find.Focus();find.SelectAll();e.Handled=true;}
   if(e.Key==Key.S){if(!e.IsRepeat)RequestSave(false);e.Handled=true;}
  };
 }
 void SelectItem(){
  if(loading)return;
  current=list.SelectedItem as Item;
  if(current==null)return;
  box.FontFamily=new FontFamily("Segoe UI");loading=true;box.Text=current.Value;box.IsReadOnly=current.Locked;loading=false;
  status.Text=current.Label+"    ·    "+(current.Locked?"Formula • read only":sheet?"Cell value • formulas recalculate in a spreadsheet app":"Editing one text run • alignment applies to the paragraph");
 }
 void Mark(){
  MarkEdited(current.File);status.Text=current.Label+"   ·   Unsaved changes    /    Ctrl+S to save";
 }
  internal void CellStyle(int number,string align){
  if(current==null)return;
  var root=parts["xl/styles.xml"].Root;var styles=Child(root,"cellXfs");
  int index=(int?)current.Node.Attribute("s")??0;
  var xf=new XElement(styles.Elements().ElementAt(index));
  if(number>=0){xf.SetAttributeValue("numFmtId",number);xf.SetAttributeValue("applyNumberFormat",1);}
  if(align!=null){Props(xf,"alignment").SetAttributeValue("horizontal",align);xf.SetAttributeValue("applyAlignment",1);}
  int next=styles.Elements().TakeWhile(x=>!XNode.DeepEquals(x,xf)).Count();
  if(next==styles.Elements().Count()){styles.Add(xf);styles.SetAttributeValue("count",next+1);}
  current.Node.SetAttributeValue("s",next);Mark();status.Text+="   ·   Cell style applied";
 }
 internal void Transition(bool fade){
  if(current==null)return;
  var slide=parts[current.File].Root;
  var previous=Child(slide,"transition");
  if(previous!=null)previous.Remove();
  if(fade){
   var ns=slide.Name.Namespace;
   var transition=new XElement(ns+"transition",new XElement(ns+"fade"));
   var after=Child(slide,"timing")??Child(slide,"extLst");
   if(after==null)slide.Add(transition);else after.AddBeforeSelf(transition);
  }
  Mark();status.Text+=fade?"   ·   Fade applied":"   ·   Transition removed";
 }
 void Font(string family){
  if(current==null)return;
  var p=Props(current.Node.Parent,"rPr");var ns=p.Name.Namespace;
  if(word){var f=Props(p,"rFonts");f.SetAttributeValue(ns+"ascii",family);f.SetAttributeValue(ns+"hAnsi",family);f.SetAttributeValue(ns+"asciiTheme",null);f.SetAttributeValue(ns+"hAnsiTheme",null);}
  else{
   var latin=Child(p,"latin");
   if(latin==null){
    latin=new XElement(ns+"latin");var after=p.Elements().FirstOrDefault(x=>new[]{"ea","cs","sym","hlinkClick","hlinkMouseOver","extLst"}.Contains(Name(x)));
    if(after!=null)after.AddBeforeSelf(latin);else p.Add(latin);
   }
   latin.SetAttributeValue("typeface",family);
  }
  Mark();box.FontFamily=new FontFamily(family);
 }
 void StyleParagraph(string style){
  if(current==null)return;
  var p=Props(current.Node.Ancestors().First(x=>Name(x)=="p"),"pPr");
  Props(p,"pStyle").SetAttributeValue(p.Name.Namespace+"val",style);Mark();
 }
 void Edit(){
  if(loading || current==null || current.Locked)return;
  var n=current.Node;
  current.Value=box.Text;
  if(sheet){
   XDocument workbook;
   if(parts.TryGetValue("xl/workbook.xml",out workbook)){
    var root=workbook.Root;var calc=Child(root,"calcPr");
    if(calc==null){
     calc=new XElement(root.Name.Namespace+"calcPr");var after=root.Elements().FirstOrDefault(x=>new[]{"oleSize","customWorkbookViews","pivotCaches","smartTagPr","smartTagTypes","webPublishing","fileRecoveryPr","webPublishObjects","extLst"}.Contains(Name(x)));
     if(after==null)root.Add(calc);else after.AddBeforeSelf(calc);
    }
    calc.SetAttributeValue("fullCalcOnLoad",1);
   }
   var ns=n.Name.Namespace;
   n.Elements().Where(x=>Name(x)=="v" || Name(x)=="is").Remove();
   decimal number;
   bool numeric=Regex.IsMatch(box.Text,@"^-?(0|[1-9]\d*)(\.\d+)?$") && box.Text.Length<=15 && decimal.TryParse(box.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out number);
   n.SetAttributeValue("t",numeric?"n":"inlineStr");
   n.AddFirst(numeric?new XElement(ns+"v",box.Text):new XElement(ns+"is",new XElement(ns+"t",new XAttribute(XNamespace.Xml+"space","preserve"),box.Text)));
  }else{
   n.Value=box.Text;if(word)n.SetAttributeValue(XNamespace.Xml+"space","preserve");
  }
  current.Update();Mark();
 }
 static XElement Props(XElement n,string key){
  var p=Child(n,key);if(p==null){p=new XElement(n.Name.Namespace+key);n.AddFirst(p);}return p;
 }
 internal void Format(string key){
  if(current==null)return;
  var r=current.Node.Parent;if(Name(r)!="r")return;
  var p=Props(r,"rPr");int size;
  bool scale=int.TryParse(key,out size);
  if(word){
   var existing=Child(p,scale?"sz":key)!=null;var prop=Props(p,scale?"sz":key);var val=p.Name.Namespace+"val";
   string old=(string)prop.Attribute(val);
   prop.SetAttributeValue(val,scale?(size*2).ToString():key=="u"?(old=="single"?"none":"single"):(existing && old!="0" && old!="false" && old!="off"?"0":"1"));
  }else{
   var attr=scale?"sz":key;string old=(string)p.Attribute(attr);
   p.SetAttributeValue(attr,scale?(size*100).ToString():key=="u"?(old=="sng"?"none":"sng"):(old=="1"||old=="true"?"0":"1"));
  }
  Mark();status.Text+="   ·   Formatting applied to this run";
 }
 void Align(string a){
  if(current==null)return;
  var p=Props(current.Node.Ancestors().First(x=>Name(x)=="p"),"pPr");
  if(word)Props(p,"jc").SetAttributeValue(p.Name.Namespace+"val",a.ToLowerInvariant());
  else p.SetAttributeValue("algn",a=="Center"?"ctr":a=="Left"?"l":"r");
  Mark();
 }
 void InsertParagraph(){
  if(current==null)return;
  var p=current.Node.Ancestors().First(x=>Name(x)=="p");var ns=p.Name.Namespace;
  var text=new XElement(ns+"t","New paragraph");p.AddAfterSelf(new XElement(ns+"p",new XElement(ns+"r",text)));
  var item=new Item{File=current.File,Label="New",Node=text,Value=text.Value};
  entries.Insert(entries.FindLastIndex(x=>x.Node.Ancestors().Contains(p))+1,item);
  list.Items.Refresh();list.SelectedItem=item;list.ScrollIntoView(item);box.Focus();box.SelectAll();Mark();
 }
 void Sort(bool descending){
  var selected=current;
  entries.Sort((a,b)=>string.Compare(a.Value,b.Value,StringComparison.CurrentCultureIgnoreCase));
  if(descending)entries.Reverse();list.Items.Refresh();list.SelectedItem=selected;status.Text="Sorted editor list only. Worksheet order stays unchanged.";
 }
 void Stats(){
  if(current==null)return;
  string col=Regex.Match((string)current.Node.Attribute("r")??"","^[A-Z]+").Value;
  var nums=new List<double>();
  foreach(var x in entries.Where(x=>x.File==current.File && Regex.IsMatch((string)x.Node.Attribute("r")??"","^"+col+@"\d+$") && !x.Locked && ((string)x.Node.Attribute("t")??"n")=="n")){
   double d;if(double.TryParse(x.Value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out d))nums.Add(d);
  }
  status.Text=nums.Count==0?"No numeric constants":string.Format("Column {0}   ·   Numeric constants {1}   ·   Sum {2}   ·   Average {3}   ·   Min {4}   ·   Max {5}",col,nums.Count,nums.Sum(),nums.Average(),nums.Min(),nums.Max());
 }
 void Next(){
  if(find.Text.Length==0)return;
  for(int i=1;i<=entries.Count;i++){
   var x=entries[(list.SelectedIndex+i)%entries.Count];
   if((x.Label+" "+x.Value).IndexOf(find.Text,StringComparison.OrdinalIgnoreCase)<0)continue;
   list.SelectedItem=x;list.ScrollIntoView(x);return;
  }
  status.Text="No match";
 }
 void Replace(){
  if(current==null || current.Locked || find.Text.Length==0)return;
  int i=box.Text.IndexOf(find.Text,StringComparison.OrdinalIgnoreCase);
  if(i<0){status.Text="No match in this entry";return;}
  box.Select(i,find.Text.Length);box.SelectedText=replace.Text;
 }
 internal Button saveIcon;
 internal Func<string,bool> InUse;
 internal string CurrentPath{get{return path;}}
 void SaveButtons(Panel panel){
  saveIcon=Tool(panel,"\uE74E",()=>RequestSave(false));
  var arrow=Tool(panel,"\uE70D",()=>RequestSave(true));
  saveIcon.ToolTip="Save current file (Ctrl+S)";arrow.ToolTip="Save As (Ctrl+Shift+S)";
  foreach(var b in new[]{saveIcon,arrow}){
   b.FontFamily=new FontFamily("Segoe MDL2 Assets");
   b.FontSize=b==saveIcon?16:10;b.Width=b==saveIcon?36:23;
   b.Padding=new Thickness(0);b.Margin=new Thickness(0,1,b==saveIcon?1:7,1);
   b.SetResourceReference(BackgroundProperty,"Hover");
   System.Windows.Automation.AutomationProperties.SetName(b,b==saveIcon?"Save":"Save As");
  }
 }
 internal void RequestSave(bool asNew){
  try{
   FlushVisual();
   if (Dirty && Office.ExternalEnabled) {
    var risks=CompatibilityRisks();
    if (risks.Length>0) {
     var answer=MessageBox.Show(Window.GetWindow(this),
      "This file contains "+risks+". Some formatting, links or calculated values may change when saved.\n\nYes opens Save As. No continues with your original save command. Cancel returns to editing.",
      "Check compatibility",MessageBoxButton.YesNoCancel,MessageBoxImage.Warning,MessageBoxResult.Yes);
     if (answer==MessageBoxResult.Cancel) return;
     if (answer==MessageBoxResult.Yes) asNew=true;
    }
   }
   string dest=path;
   if(asNew){
    var d=new SaveFileDialog{Title="Save As",InitialDirectory=Path.GetDirectoryName(path),FileName=Path.GetFileName(path),Filter=ext+"|*"+ext,DefaultExt=ext,OverwritePrompt=true};
    if(d.ShowDialog(Window.GetWindow(this))!=true)return;
    dest=d.FileName;
   }
   Save(dest);
   string message="Saved   ·   "+Path.GetFileName(path);
   status.Text=message;if(hint!=null)hint.Text=message;
  }catch(Exception err){
   status.Text=err.Message;if(hint!=null)hint.Text=err.Message;
   MessageBox.Show(Window.GetWindow(this),err.Message,"Could not save",MessageBoxButton.OK,MessageBoxImage.Warning);
  }
 }
 internal void Save(string dest){
  dest=Path.GetFullPath(dest);
  bool same=string.Equals(path,dest,StringComparison.OrdinalIgnoreCase);
  if(!same&&InUse!=null&&InUse(dest))throw new IOException("That file is already open in another tab.");
  bool exists=File.Exists(dest);
  DateTime before=File.GetLastWriteTimeUtc(dest);
  FlushVisual();
  if(!string.Equals(Path.GetExtension(dest),ext,StringComparison.OrdinalIgnoreCase))throw new IOException("Keep the original format.");
  if(same&&!Dirty)return;
  string tmp=Path.Combine(Path.GetDirectoryName(dest),"."+Guid.NewGuid().ToString("N")+ext);
  try{
   WritePackage(path,stamp,tmp,parts,mediaBytes,removedParts);
   if(exists){
    if(!File.Exists(dest)||File.GetLastWriteTimeUtc(dest)!=before)throw new IOException("The target changed while saving. Your edits are still open.");
    File.Replace(tmp,dest,null);
   }else File.Move(tmp,dest);
   path=dest;stamp=File.GetLastWriteTimeUtc(path);changed.Clear();mediaBytes.Clear();removedParts.Clear();ClearDraft();open(dest);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
}
