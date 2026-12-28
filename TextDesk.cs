using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

// Local plain-text, Markdown, CSV/TSV, JSON and XML editor (theme-aware, atomic save).
sealed class TextDesk : UserControl {
 public const string Extensions="*.txt;*.md;*.markdown;*.csv;*.tsv;*.json;*.xml;*.log;*.srt;*.vtt;*.ass;*.sub";
 public static bool Supports(string path){
  string ext=Path.GetExtension(path??"").ToLowerInvariant();
  return ext.Length>1&&Extensions.Split(';').Contains("*"+ext);
 }
 public static bool IsTable(string path){
  string ext=Path.GetExtension(path??"").ToLowerInvariant();
  return ext==".csv"||ext==".tsv";
 }
 public bool Dirty {get{return dirty;}}
 public string CurrentPath {get{return path;}}
 public Func<string,bool> InUse;

 string path,ext;
 DateTime stamp;
 bool dirty,loading,inTable,inPreview,mono=true;
 readonly Action<string> onSaved;
 readonly TextBox editor=new TextBox{
  AcceptsReturn=true,AcceptsTab=true,BorderThickness=new Thickness(0),
  Padding=new Thickness(18,14,18,14),FontSize=14,
  VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
  HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
  FontFamily=new FontFamily("Consolas"),TextWrapping=TextWrapping.NoWrap
 };
 readonly FlowDocumentScrollViewer mdView=new FlowDocumentScrollViewer{Visibility=Visibility.Collapsed,Padding=new Thickness(14)};
 readonly DataGrid table=new DataGrid{
  AutoGenerateColumns=true,CanUserAddRows=true,CanUserDeleteRows=true,
  BorderThickness=new Thickness(0),Visibility=Visibility.Collapsed,RowHeight=26
 };
 readonly Grid body=new Grid();
 readonly TextBlock status=new TextBlock{Margin=new Thickness(12,6,12,6),TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12};
 readonly StackPanel findBar=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(8,4,8,4),Visibility=Visibility.Collapsed};
 readonly TextBox findBox=new TextBox{Width=150,Height=26,VerticalContentAlignment=VerticalAlignment.Center};
 readonly TextBox replaceBox=new TextBox{Width=130,Height=26,VerticalContentAlignment=VerticalAlignment.Center};
 readonly CheckBox matchCase=new CheckBox{Content="Match case",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0)};
 DataTable gridData;
 char delimiter;
 int lastFind;

 internal static Tuple<DateTime,string> Prepare(string file){
  using(var input=File.OpenRead(file)){
   if(input.Length>25*1024*1024)throw new IOException("Text editor limit is 25 MB.");
   var stamp=File.GetLastWriteTimeUtc(file);
   using(var reader=new StreamReader(input,DetectEncoding(file)))return Tuple.Create(stamp,reader.ReadToEnd());
  }
 }
 public TextDesk(string file,Action<string> saved):this(file,saved,Prepare(file)){}
 internal TextDesk(string file,Action<string> saved,Tuple<DateTime,string> data){
  path=Path.GetFullPath(file);
  ext=Path.GetExtension(path).ToLowerInvariant();
  onSaved=saved;
  delimiter=ext==".tsv"?'\t':',';
  stamp=data.Item1;
  string initial=data.Item2;

  SetResourceReference(BackgroundProperty,"Surface");
  SetResourceReference(ForegroundProperty,"Ink");
  var root=new DockPanel{Margin=new Thickness(8,3,8,6)};
  Content=root;

  var toolbar=new Border{CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,0,6),Padding=new Thickness(6,3,6,3)};
  toolbar.SetResourceReference(BackgroundProperty,"Bar");
  var bar=new WrapPanel();
  toolbar.Child=bar;
  DockPanel.SetDock(toolbar,Dock.Top);
  root.Children.Add(toolbar);

  var saveBtn=MakeBtn(bar,"\uE74E",()=>RequestSave(false),"Save (Ctrl+S)",true);
  var saveAsBtn=MakeBtn(bar,"\uE70D",()=>RequestSave(true),"Save As (Ctrl+Shift+S)",true);
  saveBtn.Width=36;saveBtn.FontSize=15;saveAsBtn.Width=24;saveAsBtn.FontSize=10;saveAsBtn.Margin=new Thickness(1,2,8,2);
  MakeBtn(bar,"Undo",()=>editor.Undo(),"Undo (Ctrl+Z)");
  MakeBtn(bar,"Redo",()=>editor.Redo(),"Redo (Ctrl+Y)");
  MakeBtn(bar,"Wrap",ToggleWrap,"Toggle word wrap");
  MakeBtn(bar,"Font",()=>{mono=!mono;editor.FontFamily=new FontFamily(mono?"Consolas":"Segoe UI");UpdateStatus();},"Switch monospace / prose font");
  MakeBtn(bar,"Find",ToggleFind,"Find and replace (Ctrl+F / Ctrl+H)");

  if(ext==".txt"||ext==".md"||ext==".markdown"||ext==".log"){
   MakeBtn(bar,"Spelling",()=>{editor.SpellCheck.IsEnabled=!editor.SpellCheck.IsEnabled;UpdateStatus();},"Toggle offline Windows spell checking");
  }
  if(ext==".json"){
   MakeBtn(bar,"Format",()=>Transform(FormatJson,"JSON formatted."),"Pretty-print JSON");
   MakeBtn(bar,"Minify",()=>Transform(MinifyJson,"JSON minified."),"Minify JSON");
   MakeBtn(bar,"Validate",()=>ValidateJson(true),"Check JSON syntax");
  }else if(ext==".xml"){
   MakeBtn(bar,"Format",()=>Transform(FormatXml,"XML formatted."),"Pretty-print XML");
   MakeBtn(bar,"Minify",()=>Transform(MinifyXml,"XML minified."),"Minify XML");
   MakeBtn(bar,"Validate",()=>ValidateXml(true),"Check XML syntax");
  }else if(ext==".md"||ext==".markdown"){
   MakeBtn(bar,"Preview",ToggleMarkdown,"Toggle rendered Markdown preview");
  }else if(ext==".csv"||ext==".tsv"){
   MakeBtn(bar,"Table / Raw",ToggleTable,"Switch between table grid and raw text");
   MakeBtn(bar,"+ Row",()=>{if(gridData!=null){gridData.Rows.Add(gridData.NewRow());MarkDirty();UpdateStatus();}},"Append a blank row");
   MakeBtn(bar,"− Row",()=>{
    if(gridData!=null&&table.SelectedIndex>=0&&table.SelectedIndex<gridData.Rows.Count){
     gridData.Rows.RemoveAt(table.SelectedIndex);MarkDirty();UpdateStatus();
    }
   },"Delete selected row");
   string other=ext==".csv"?"TSV":"CSV";
   MakeBtn(bar,"Export "+other,()=>ExportDelimited(other=="TSV"?'\t':','),"Save copy as "+other);
  }

  // Find / Replace bar
  findBar.Children.Add(new TextBlock{Text="Find",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,5,0)});
  findBar.Children.Add(findBox);
  findBar.Children.Add(matchCase);
  MakeBtn(findBar,"Next",()=>FindNext(false),"Next match (Enter)");
  MakeBtn(findBar,"Prev",()=>FindNext(true),"Previous match (Shift+Enter)");
  findBar.Children.Add(new TextBlock{Text="With",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,5,0)});
  findBar.Children.Add(replaceBox);
  MakeBtn(findBar,"Replace",ReplaceOne,"Replace selected match");
  MakeBtn(findBar,"All",ReplaceAll,"Replace all matches");
  MakeBtn(findBar,"×",()=>{findBar.Visibility=Visibility.Collapsed;editor.Focus();},"Hide Find bar");
  findBox.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;FindNext(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));}};
  DockPanel.SetDock(findBar,Dock.Top);
  root.Children.Add(findBar);

  DockPanel.SetDock(status,Dock.Bottom);
  root.Children.Add(status);

  editor.SetResourceReference(BackgroundProperty,"Bar");
  editor.SetResourceReference(ForegroundProperty,"Ink");
  editor.SetResourceReference(System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty,"Ink");
  mdView.SetResourceReference(BackgroundProperty,"Bar");
  mdView.SetResourceReference(ForegroundProperty,"Ink");
  table.SetResourceReference(BackgroundProperty,"Bar");
  table.SetResourceReference(ForegroundProperty,"Ink");
  table.SetResourceReference(DataGrid.RowBackgroundProperty,"Bar");
  table.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty,"Hover");
  table.SetResourceReference(DataGrid.VerticalGridLinesBrushProperty,"Hover");

  var frame=new Border{CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),Child=body};
  frame.SetResourceReference(BorderBrushProperty,"Hover");
  body.Children.Add(editor);
  body.Children.Add(mdView);
  body.Children.Add(table);
  root.Children.Add(frame);

  loading=true;
  editor.Text=initial;
  loading=false;
  editor.TextChanged+=(s,e)=>{if(!loading){MarkDirty();UpdateStatus();}};
  editor.SelectionChanged+=(s,e)=>{if(!loading)UpdateStatus();};
  table.CellEditEnding+=(s,e)=>{if(!loading){MarkDirty();Dispatcher.BeginInvoke(new Action(UpdateStatus));}};

  PreviewKeyDown+=(s,e)=>{
   if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.S){e.Handled=true;RequestSave(false);}
   else if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.S){e.Handled=true;RequestSave(true);}
   else if(Keyboard.Modifiers==ModifierKeys.Control&&(e.Key==Key.F||e.Key==Key.H)){e.Handled=true;findBar.Visibility=Visibility.Visible;findBox.Focus();findBox.SelectAll();}
   else if(e.Key==Key.Escape&&findBar.Visibility==Visibility.Visible){e.Handled=true;findBar.Visibility=Visibility.Collapsed;editor.Focus();}
  };

  if(ext==".csv"||ext==".tsv")ShowTable(true);
  else if(ext==".json")ValidateJson(false);
  else if(ext==".xml")ValidateXml(false);
  else UpdateStatus();
 }

 Button MakeBtn(Panel parent,string text,Action action,string tip,bool glyph=false){
  var b=new Button{Content=text,ToolTip=tip,MinHeight=28,Padding=new Thickness(glyph?0:10,3,glyph?0:10,3),Margin=new Thickness(2)};
  if(glyph)b.FontFamily=new FontFamily("Segoe MDL2 Assets");
  b.Click+=(s,e)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};
  parent.Children.Add(b);
  return b;
 }
 void MarkDirty(){dirty=true;}
 void ToggleWrap(){editor.TextWrapping=editor.TextWrapping==TextWrapping.Wrap?TextWrapping.NoWrap:TextWrapping.Wrap;UpdateStatus();}
 void ToggleFind(){findBar.Visibility=findBar.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;if(findBar.Visibility==Visibility.Visible){SurfaceFade.Show(findBar,Equals(TryFindResource("Motion"),true),.72,145);findBox.Focus();findBox.SelectAll();}}
 void ToggleMarkdown(){
  inPreview=!inPreview;
  if(inPreview){mdView.Document=RenderMarkdown(editor.Text);mdView.Visibility=Visibility.Visible;editor.Visibility=Visibility.Collapsed;}
  else{mdView.Visibility=Visibility.Collapsed;editor.Visibility=Visibility.Visible;editor.Focus();}
  UpdateStatus();
 }
 void ToggleTable(){
  if(inTable){
   if(gridData!=null){loading=true;editor.Text=SerializeDelimited(gridData,delimiter);loading=false;}
   ShowTable(false);
  }else{
   ShowTable(true);
  }
 }
 void ShowTable(bool show){
  inTable=show;
  if(show){
   gridData=ParseDelimited(editor.Text,delimiter);
   table.ItemsSource=gridData.DefaultView;
   table.Visibility=Visibility.Visible;
   editor.Visibility=Visibility.Collapsed;
  }else{
   table.Visibility=Visibility.Collapsed;
   editor.Visibility=Visibility.Visible;
   editor.Focus();
  }
  UpdateStatus();
 }
 string CurrentContent(){
  if(inTable&&gridData!=null)return SerializeDelimited(gridData,delimiter);
  return editor.Text;
 }
 public void SetText(string value){editor.Text=value;}
 public string GetText(){return CurrentContent();}
 void Transform(Func<string,string> fn,string okMsg){
  if(inPreview)ToggleMarkdown();
  string updated=fn(editor.Text);
  editor.Text=updated;
  status.Text=okMsg;
 }
 void FindNext(bool back){
  string q=findBox.Text;if(string.IsNullOrEmpty(q))return;
  if(inTable||inPreview){if(inTable)ShowTable(false);else ToggleMarkdown();}
  var cmp=matchCase.IsChecked==true?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase;
  string t=editor.Text;
  int idx;
  if(back){
   int start=Math.Max(0,editor.SelectionStart-1);
   idx=start>0?t.LastIndexOf(q,start,cmp):-1;
   if(idx<0)idx=t.LastIndexOf(q,cmp);
  }else{
   int start=Math.Min(t.Length,editor.SelectionStart+Math.Max(1,editor.SelectionLength));
   if(start==lastFind)start=Math.Min(t.Length,start+1);
   idx=t.IndexOf(q,start,cmp);
   if(idx<0)idx=t.IndexOf(q,0,cmp);
  }
  if(idx<0){status.Text="No matching text.";return;}
  lastFind=idx;editor.Select(idx,q.Length);editor.Focus();
  editor.ScrollToLine(editor.GetLineIndexFromCharacterIndex(idx));
  status.Text="Match at position "+idx+".";
 }
 void ReplaceOne(){
  if(string.IsNullOrEmpty(findBox.Text))return;
  var cmp=matchCase.IsChecked==true?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase;
  if(string.Equals(editor.SelectedText,findBox.Text,cmp))editor.SelectedText=replaceBox.Text;
  FindNext(false);
 }
 void ReplaceAll(){
  string q=findBox.Text;if(string.IsNullOrEmpty(q))return;
  var opts=matchCase.IsChecked==true?RegexOptions.None:RegexOptions.IgnoreCase;
  int count=0;
  string replacement=replaceBox.Text,updated;
  int originalLength=editor.Text.Length;
  if(q.Length>4096||replacement.Length>65536){status.Text="Shorten the search or replacement text.";return;}
  try{
   updated=Regex.Replace(editor.Text,Regex.Escape(q),m=>{
    if(++count>1000000||(long)originalLength+(long)count*(replacement.Length-q.Length)>26000000)
     throw new InvalidOperationException("Result too large. Narrow the search.");
    return replacement;
   },opts,TimeSpan.FromSeconds(2));
  }catch(RegexMatchTimeoutException){status.Text="Search timed out. Narrow the search.";return;}
   catch(InvalidOperationException error){status.Text=error.Message;return;}
  if(count>0)editor.Text=updated;
  status.Text="Replacements: "+count+".";
 }
 void UpdateStatus(){
  string content=CurrentContent();
  if(inTable&&gridData!=null){
   status.Text=(dirty?"Unsaved  •  ":"")+gridData.Rows.Count+" rows  •  "+gridData.Columns.Count+" cols  •  "+(delimiter=='\t'?"TSV":"CSV")+" table view";
   return;
  }
  int lines=content.Length==0?1:content.Count(c=>c=='\n')+1;
  int words=content.Split((char[])null,StringSplitOptions.RemoveEmptyEntries).Length;
  string spell=editor.SpellCheck.IsEnabled?"  •  Spelling on":"";
  string mode=inPreview?"Markdown preview":(mono?"Mono":"Prose");
  status.Text=(dirty?"Unsaved  •  ":"")+lines+" lines  •  "+words+" words  •  "+content.Length+" chars  •  "+mode+spell+"  •  UTF-8";
 }
 void ExportDelimited(char targetDelimiter){
  string extOut=targetDelimiter=='\t'?".tsv":".csv";
  var dlg=new SaveFileDialog{
   Title="Export "+extOut.TrimStart('.').ToUpperInvariant(),
   InitialDirectory=Path.GetDirectoryName(path),
   FileName=Path.GetFileNameWithoutExtension(path)+extOut,
   Filter=extOut.TrimStart('.').ToUpperInvariant()+"|*"+extOut,
   DefaultExt=extOut
  };
  if(dlg.ShowDialog(Window.GetWindow(this))!=true)return;
  DataTable src=inTable&&gridData!=null?gridData:ParseDelimited(editor.Text,delimiter);
  File.WriteAllText(dlg.FileName,SerializeDelimited(src,targetDelimiter),new UTF8Encoding(false));
  status.Text="Exported "+Path.GetFileName(dlg.FileName)+".";
 }
 public void RequestSave(bool asNew){
  try{
   string dest=path;
   if(asNew){
    var dlg=new SaveFileDialog{Title="Save As",InitialDirectory=Path.GetDirectoryName(path),FileName=Path.GetFileName(path),Filter=ext.TrimStart('.').ToUpperInvariant()+"|*"+ext+"|All files|*.*",DefaultExt=ext};
    if(dlg.ShowDialog(Window.GetWindow(this))!=true)return;
    dest=dlg.FileName;
   }
   Save(dest);
   status.Text="Saved  •  "+Path.GetFileName(path);
  }catch(Exception ex){
   status.Text=ex.Message;
   MessageBox.Show(Window.GetWindow(this),ex.Message,"Could not save",MessageBoxButton.OK,MessageBoxImage.Warning);
  }
 }
 public void Save(string dest){
  dest=Path.GetFullPath(dest);
  bool same=string.Equals(path,dest,StringComparison.OrdinalIgnoreCase);
  if(!same&&InUse!=null&&InUse(dest))throw new IOException("That file is already open in another tab.");
  bool exists=File.Exists(dest);
  DateTime before=exists?File.GetLastWriteTimeUtc(dest):DateTime.MinValue;
  if(same&&exists&&before!=stamp)throw new IOException("The file changed outside Diskbound. Save As to keep both copies.");
  string tmp=Path.Combine(Path.GetDirectoryName(dest),".diskbound-"+Guid.NewGuid().ToString("N")+ext);
  try{
   File.WriteAllText(tmp,CurrentContent(),new UTF8Encoding(false));
   if(exists){
    if(File.GetLastWriteTimeUtc(dest)!=before)throw new IOException("The target changed while saving.");
    File.Replace(tmp,dest,null);
   }else File.Move(tmp,dest);
   path=dest;ext=Path.GetExtension(path).ToLowerInvariant();delimiter=ext==".tsv"?'\t':',';
   stamp=File.GetLastWriteTimeUtc(path);dirty=false;
   if(onSaved!=null)onSaved(path);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static Encoding DetectEncoding(string file){
  byte[] bom=new byte[3];
  using(var s=File.OpenRead(file))s.Read(bom,0,3);
  if(bom[0]==0xEF&&bom[1]==0xBB&&bom[2]==0xBF)return new UTF8Encoding(true);
  if(bom[0]==0xFF&&bom[1]==0xFE)return Encoding.Unicode;
  if(bom[0]==0xFE&&bom[1]==0xFF)return Encoding.BigEndianUnicode;
  return new UTF8Encoding(false);
 }

 // --- JSON helpers ---
 bool ValidateJson(bool showOk){
  try{new JavaScriptSerializer{MaxJsonLength=25000000}.DeserializeObject(editor.Text);if(showOk)status.Text="Valid JSON.";else UpdateStatus();return true;}
  catch(Exception ex){status.Text="Invalid JSON: "+ex.Message;return false;}
 }
 public static string FormatJson(string input){
  new JavaScriptSerializer{MaxJsonLength=25000000}.DeserializeObject(input);
  var sb=new StringBuilder();int indent=0;bool inStr=false,esc=false;
  foreach(char c in input){
   if(inStr){sb.Append(c);if(esc)esc=false;else if(c=='\\')esc=true;else if(c=='"')inStr=false;continue;}
   if(char.IsWhiteSpace(c))continue;
   if(c=='"'){inStr=true;sb.Append(c);}
   else if(c=='{'||c=='['){sb.Append(c);sb.Append('\n');indent++;sb.Append(' ',indent*2);}
   else if(c=='}'||c==']'){sb.Append('\n');indent=Math.Max(0,indent-1);sb.Append(' ',indent*2);sb.Append(c);}
   else if(c==','){sb.Append(",\n");sb.Append(' ',indent*2);}
   else if(c==':'){sb.Append(": ");}
   else sb.Append(c);
  }
  return Regex.Replace(sb.ToString(),@"\[\s+\]","[]");
 }
 public static string MinifyJson(string input){
  new JavaScriptSerializer{MaxJsonLength=25000000}.DeserializeObject(input);
  var sb=new StringBuilder();bool inStr=false,esc=false;
  foreach(char c in input){
   if(inStr){sb.Append(c);if(esc)esc=false;else if(c=='\\')esc=true;else if(c=='"')inStr=false;continue;}
   if(!char.IsWhiteSpace(c))sb.Append(c);
  }
  return sb.ToString();
 }

 // --- XML helpers (XXE-safe) ---
 static XDocument ParseSafeXml(string input){
  using(var sr=new StringReader(input))
  using(var xr=XmlReader.Create(sr,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16000000}))
   return XDocument.Load(xr,LoadOptions.PreserveWhitespace);
 }
 bool ValidateXml(bool showOk){
  try{ParseSafeXml(editor.Text);if(showOk)status.Text="Valid XML.";else UpdateStatus();return true;}
  catch(Exception ex){status.Text="Invalid XML: "+ex.Message;return false;}
 }
 public static string FormatXml(string input){
  var doc=ParseSafeXml(input);
  return (doc.Declaration!=null?doc.Declaration.ToString()+"\n":"")+doc.ToString(SaveOptions.None);
 }
 public static string MinifyXml(string input){
  var doc=ParseSafeXml(input);
  return (doc.Declaration!=null?doc.Declaration.ToString():"")+doc.ToString(SaveOptions.DisableFormatting);
 }

 // --- RFC-4180 CSV/TSV parser & serializer ---
 public static DataTable ParseDelimited(string text,char sep){
  var dt=new DataTable();
  var rows=new List<List<string>>();
  var row=new List<string>();
  var field=new StringBuilder();
  bool quoted=false;
  for(int i=0;i<text.Length;i++){
   char c=text[i];
   if(quoted){
    if(c=='"'){if(i+1<text.Length&&text[i+1]=='"'){field.Append('"');i++;}else quoted=false;}
    else field.Append(c);
   }else{
    if(c=='"')quoted=true;
    else if(c==sep){row.Add(field.ToString());field.Clear();}
    else if(c=='\r'){if(i+1<text.Length&&text[i+1]=='\n')i++;row.Add(field.ToString());field.Clear();rows.Add(row);row=new List<string>();}
    else if(c=='\n'){row.Add(field.ToString());field.Clear();rows.Add(row);row=new List<string>();}
    else field.Append(c);
   }
  }
  if(field.Length>0||row.Count>0){row.Add(field.ToString());rows.Add(row);}
  int cols=rows.Count==0?1:Math.Max(1,rows.Max(r=>r.Count));
  for(int c=0;c<cols;c++){
   string header=rows.Count>0&&c<rows[0].Count&&!string.IsNullOrWhiteSpace(rows[0][c])?rows[0][c].Trim():"Col "+(c+1);
   string unique=header;int n=1;while(dt.Columns.Contains(unique))unique=header+" ("+(++n)+")";
   dt.Columns.Add(unique);
  }
  for(int r=rows.Count>0?1:0;r<rows.Count;r++){
   var values=new object[cols];
   for(int c=0;c<cols;c++)values[c]=c<rows[r].Count?rows[r][c]:"";
   dt.Rows.Add(values);
  }
  return dt;
 }
 public static string SerializeDelimited(DataTable dt,char sep){
  Func<string,string> esc=s=>{
   s=s??"";
   if(s.IndexOfAny(new[]{sep,'"','\r','\n'})>=0)return "\""+s.Replace("\"","\"\"")+"\"";
   return s;
  };
  var sb=new StringBuilder();
  sb.AppendLine(string.Join(sep.ToString(),dt.Columns.Cast<DataColumn>().Select(c=>esc(c.ColumnName))));
  foreach(DataRow r in dt.Rows){
   if(r.RowState==DataRowState.Deleted)continue;
   sb.AppendLine(string.Join(sep.ToString(),r.ItemArray.Select(v=>esc(v==null||v==DBNull.Value?"":v.ToString()))));
  }
  return sb.ToString();
 }

 // --- Lightweight offline Markdown renderer ---
 FlowDocument RenderMarkdown(string text){
  var doc=new FlowDocument{FontFamily=new FontFamily("Segoe UI"),FontSize=14,PagePadding=new Thickness(16)};
  bool inCode=false;
  var code=new StringBuilder();
  List bullet=null;
  foreach(string raw in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n')){
   if(raw.TrimStart().StartsWith("```")){
    if(inCode){
     var cb=new Paragraph(new Run(code.ToString().TrimEnd('\n'))){FontFamily=new FontFamily("Consolas"),FontSize=13,Margin=new Thickness(0,6,0,8),Padding=new Thickness(10)};
     cb.SetResourceReference(Paragraph.BackgroundProperty,"Surface");
     doc.Blocks.Add(cb);code.Clear();inCode=false;
    }else{inCode=true;bullet=null;}
    continue;
   }
   if(inCode){code.AppendLine(raw);continue;}
   if(raw.Trim().Length==0){bullet=null;continue;}
   if(Regex.IsMatch(raw.Trim(),@"^-{3,}$")){bullet=null;doc.Blocks.Add(new BlockUIContainer(new Border{Height=1,Background=Brushes.Gray,Margin=new Thickness(0,10,0,10)}));continue;}
   var hm=Regex.Match(raw,@"^(#{1,4})\s+(.*)$");
   if(hm.Success){
    bullet=null;
    int lvl=hm.Groups[1].Value.Length;
    var p=MakeInlineParagraph(hm.Groups[2].Value);
    p.FontWeight=FontWeights.Bold;
    p.FontSize=lvl==1?24:lvl==2?20:lvl==3?17:15;
    p.Margin=new Thickness(0,lvl==1?8:10,0,4);
    doc.Blocks.Add(p);continue;
   }
   if(raw.StartsWith("> ")){
    bullet=null;
    var p=MakeInlineParagraph(raw.Substring(2));
    p.Margin=new Thickness(14,4,0,4);
    p.BorderBrush=Brushes.Gray;p.BorderThickness=new Thickness(3,0,0,0);p.Padding=new Thickness(10,2,0,2);
    doc.Blocks.Add(p);continue;
   }
   if(Regex.IsMatch(raw,@"^\s*[-*]\s+")){
    if(bullet==null){bullet=new List{Margin=new Thickness(18,2,0,6)};doc.Blocks.Add(bullet);}
    bullet.ListItems.Add(new ListItem(MakeInlineParagraph(Regex.Replace(raw,@"^\s*[-*]\s+",""))));
    continue;
   }
   bullet=null;
   doc.Blocks.Add(MakeInlineParagraph(raw));
  }
  return doc;
 }
 Paragraph MakeInlineParagraph(string line){
  var p=new Paragraph{Margin=new Thickness(0,2,0,6)};
  foreach(var part in Regex.Split(line,@"(\*\*[^*]+\*\*|`[^`]+`|\*[^*]+\*)")){
   if(part.Length==0)continue;
   if(part.StartsWith("**")&&part.EndsWith("**")&&part.Length>4)p.Inlines.Add(new Run(part.Substring(2,part.Length-4)){FontWeight=FontWeights.Bold});
   else if(part.StartsWith("`")&&part.EndsWith("`")&&part.Length>2){var r=new Run(part.Substring(1,part.Length-2)){FontFamily=new FontFamily("Consolas")};r.SetResourceReference(Run.BackgroundProperty,"Surface");p.Inlines.Add(r);}
   else if(part.StartsWith("*")&&part.EndsWith("*")&&part.Length>2)p.Inlines.Add(new Run(part.Substring(1,part.Length-2)){FontStyle=FontStyles.Italic});
   else p.Inlines.Add(new Run(part));
  }
  return p;
 }
}
