using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

sealed partial class OfficeDesk {
 internal RichTextBox paper;
 bool paperChanged;
 readonly Dictionary<Paragraph,XElement> originals=new Dictionary<Paragraph,XElement>();
 static string ParagraphState(Paragraph p){
  var data=new System.Text.StringBuilder();
  data.Append(p.Margin).Append('|').Append(p.TextAlignment).Append('|').Append(p.Tag);
  foreach(var line in p.Inlines){
   var run=line as Run;
   if(run==null){data.Append('|').Append(line.GetType().Name);continue;}
   data.Append('|').Append(run.FontFamily.Source).Append('|').Append(run.FontSize).Append('|').Append(run.FontStyle).Append('|').Append(run.FontWeight).Append("|").Append(run.BaselineAlignment);
   if(run.TextDecorations!=null)foreach(var d in run.TextDecorations)data.Append('|').Append(d.Location);
   data.Append('|').Append(run.Text.Length).Append('|').Append(run.Text);
  }
  return data.ToString();
 }
 void Paper(){
  string file="word/document.xml";var doc=parts[file];var body=Desc(doc.Root,"body")??doc.Root;
  var ns=body.Name.Namespace;
  var flow=new FlowDocument{PagePadding=new Thickness(0),FontFamily=new FontFamily("Calibri"),FontSize=15};
  var page=new Border{BorderBrush=Brushes.Gray,BorderThickness=new Thickness(1),Padding=new Thickness(80,86,80,86),Width=794,MinHeight=1123,Margin=new Thickness(14),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center};
  paper=new RichTextBox(flow){BorderThickness=new Thickness(0),IsDocumentEnabled=false,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  paper.SetResourceReference(BackgroundProperty,"Bar");paper.SetResourceReference(ForegroundProperty,"Ink");paper.SetResourceReference(System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty,"Ink");
  page.SetResourceReference(BackgroundProperty,"Bar");page.Child=paper;
  var zoom=new ScaleTransform(1,1);page.LayoutTransform=zoom;
  var scroll=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
  bool complex=body.Descendants().Any(x=>new[]{"drawing","pict","hyperlink","fldChar","object","ins","del","sdt","commentReference","footnoteReference","bookmarkStart"}.Contains(Name(x))) || body.Elements().Any(x=>Name(x)!="p" && Name(x)!="tbl" && Name(x)!="sectPr");
    foreach(var x in body.Descendants().Where(t=>(Name(t)=="p"||Name(t)=="tbl")&&!t.Ancestors().Any(y=>Name(y)=="tbl"||Name(y)=="p"))){
   if(Name(x)=="tbl"){
    var table=new Table{CellSpacing=0,Margin=new Thickness(0,6,0,12)};
    var group=new TableRowGroup();table.RowGroups.Add(group);
    foreach(var line in x.Elements(ns+"tr")){
     var tr=new TableRow();group.Rows.Add(tr);
     foreach(var cell in line.Elements(ns+"tc")){
      var value=string.Join("\n",cell.Elements(ns+"p").Select(Text));
      var block=new TableCell(new Paragraph(new Run(value))){Padding=new Thickness(6),BorderBrush=Brushes.Gray,BorderThickness=new Thickness(.5),ColumnSpan=Math.Max(1,Math.Min(128,Num(Desc(cell,"gridSpan"),"val",1)))};
      tr.Cells.Add(block);
     }
    }
    flow.Blocks.Add(table);continue;
   }
   var para=new Paragraph{Margin=new Thickness(0,0,0,9)};
   var indent=Num(Desc(x,"ind"),"left");
   var spacing=Num(Desc(x,"spacing"),"after",135);
   para.Margin=new Thickness(Math.Max(0,Math.Min(420,indent/15d)),Math.Max(0,Math.Min(400,Num(Desc(x,"spacing"),"before")/15d)),0,Math.Max(0,Math.Min(400,spacing/15d)));
   var align=Attr(Desc(x,"jc"),"val");
   para.TextAlignment=align=="center"?TextAlignment.Center:align=="right"?TextAlignment.Right:align=="both"?TextAlignment.Justify:TextAlignment.Left;
   string style=Attr(Desc(x,"pStyle"),"val");
   if(style.StartsWith("Heading")||style=="Title"){para.FontSize=style=="Heading2"?22:30;para.FontWeight=FontWeights.Bold;}
   foreach(var t in x.Descendants().Where(n=>Name(n)=="t"||Name(n)=="tab"||Name(n)=="br"||Name(n)=="blip")){
    if(Name(t)=="blip"){ShowWordPicture(t,para);continue;}
    var r=new Run(Name(t)=="tab"?"\t":Name(t)=="br"?"\n":t.Value);
    var pr=Child(t.Parent,"rPr");
    if(pr!=null){
     if(Child(pr,"b")!=null && Attr(Child(pr,"b"),"val")!="0")r.FontWeight=FontWeights.Bold;
     if(Child(pr,"i")!=null && Attr(Child(pr,"i"),"val")!="0")r.FontStyle=FontStyles.Italic;
     if(Child(pr,"u")!=null && Attr(Child(pr,"u"),"val")!="none")r.TextDecorations=TextDecorations.Underline;
     if(Child(pr,"strike")!=null&&Attr(Child(pr,"strike"),"val")!="0"){
      var decorations=new TextDecorationCollection();if(r.TextDecorations!=null)foreach(var d in r.TextDecorations)decorations.Add(d);decorations.Add(TextDecorations.Strikethrough[0]);r.TextDecorations=decorations;
     }
     var level=Attr(Child(pr,"vertAlign"),"val");
     if(level=="superscript")r.BaselineAlignment=BaselineAlignment.Superscript;
     if(level=="subscript")r.BaselineAlignment=BaselineAlignment.Subscript;
     var font=Attr(Child(pr,"rFonts"),"ascii");if(font.Length>0)r.FontFamily=new FontFamily(font);
     int sz=Num(Child(pr,"sz"),"val");if(sz>0&&sz<1000)r.FontSize=sz*2.0/3;
    }
    if(pr!=null)r.Tag=new XElement(pr);
    para.Inlines.Add(r);
   }
   originals[para]=x;flow.Blocks.Add(para);
  }
  if(flow.Blocks.Count==0)flow.Blocks.Add(new Paragraph());
  var initial=originals.Keys.ToDictionary(p=>p,p=>ParagraphState(p));
  paper.IsReadOnly=complex;
  Action count=()=>{
   var text=new TextRange(flow.ContentStart,flow.ContentEnd).Text;
   int words=text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries).Length;
   int paras=flow.Blocks.Count;
   int chars=text.Replace("\r","").Replace("\n","").Length;
   string spellState=paper.SpellCheck.IsEnabled?"   •   Spelling on":"";
   hint.Text=(complex?"Complex layout • read-only preview":"Continuous page")+"   •   "+words+" words   •   "+paras+" blocks   •   "+chars+" chars   •   "+Math.Round(zoom.ScaleX*100)+"%"+spellState;
  };
  paper.TextChanged+=(s,e)=>{if(!complex){paperChanged=true;MarkEdited(file);}count();};
  DataObject.AddPastingHandler(paper,(s,e)=>{if(e.DataObject.GetDataPresent(DataFormats.UnicodeText))e.FormatToApply=DataFormats.UnicodeText;else e.CancelCommand();});
  foreach(var command in new[]{ApplicationCommands.Undo,ApplicationCommands.Redo,ApplicationCommands.Cut,ApplicationCommands.Copy,ApplicationCommands.Paste})Cmd(command.Name,()=>command.Execute(null,paper));
  foreach(var command in new[]{EditingCommands.ToggleBold,EditingCommands.ToggleItalic,EditingCommands.ToggleUnderline,EditingCommands.AlignLeft,EditingCommands.AlignCenter,EditingCommands.AlignRight,EditingCommands.AlignJustify})
   Cmd(command.Name.Replace("Toggle","").Replace("Align",""),()=>{paper.Focus();command.Execute(null,paper);});
  var fontBox=new ComboBox{Width=103,ItemsSource=new[]{"Calibri","Arial","Cambria","Georgia","Segoe UI","Times New Roman","Consolas"},SelectedIndex=0,VerticalAlignment=VerticalAlignment.Center};
  ribbon.Children.Add(fontBox);
  fontBox.SelectionChanged+=(s,e)=>{if(!complex)paper.Selection.ApplyPropertyValue(TextElement.FontFamilyProperty,new FontFamily((string)fontBox.SelectedItem));};
  var sizes=new ComboBox{Width=53,ItemsSource=new[]{9,10,11,12,14,16,18,20,24,28,32,36,44,48,60,72},SelectedIndex=2,VerticalAlignment=VerticalAlignment.Center};
  ribbon.Children.Add(sizes);sizes.SelectionChanged+=(s,e)=>{if(!complex)paper.Selection.ApplyPropertyValue(TextElement.FontSizeProperty,(int)sizes.SelectedItem*4.0/3);};
  foreach(var style in new[]{"Normal","Heading 1","Heading 2"})Cmd(style,()=>{
   var p=paper.CaretPosition.Paragraph;if(p==null||complex)return;
   var range=new TextRange(p.ContentStart,p.ContentEnd);
   range.ApplyPropertyValue(TextElement.FontSizeProperty,style=="Normal"?15d:style=="Heading 1"?30d:22d);
   range.ApplyPropertyValue(TextElement.FontWeightProperty,style=="Normal"?FontWeights.Normal:FontWeights.Bold);
   p.Tag=style.Replace(" ","");paper.Focus();
  });
  if(!complex)foreach(var level in new[]{BaselineAlignment.Superscript,BaselineAlignment.Subscript}){
   var button=Cmd(level==BaselineAlignment.Superscript?"x²":"x₂",()=>{
    var property=Inline.BaselineAlignmentProperty;
    paper.Selection.ApplyPropertyValue(property,Equals(paper.Selection.GetPropertyValue(property),level)?BaselineAlignment.Baseline:level);paper.Focus();
   });button.ToolTip=level.ToString();
  }
  Group("Layout");
  foreach(var option in new[]{"Indent","Outdent","Space before","Space after","Compact","Clear formatting","Strike"}){
   Cmd(option,()=>{
    if(complex)return;
    var p=paper.CaretPosition.Paragraph;if(p==null)return;
    var m=p.Margin;
    if(option=="Clear formatting")paper.Selection.ClearAllProperties();
    else if(option=="Strike"){
     var previous=paper.Selection.GetPropertyValue(Inline.TextDecorationsProperty) as TextDecorationCollection;
     var decorations=new TextDecorationCollection();
     bool active=previous!=null&&previous.Any(d=>d.Location==TextDecorationLocation.Strikethrough);
     if(previous!=null)foreach(var d in previous.Where(d=>d.Location!=TextDecorationLocation.Strikethrough))decorations.Add(d);
     if(!active)decorations.Add(TextDecorations.Strikethrough[0]);
     paper.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty,decorations);
    }else{
     if(option=="Indent")m.Left=Math.Min(420,m.Left+24);
     if(option=="Outdent")m.Left=Math.Max(0,m.Left-24);
     if(option=="Space before")m.Top=Math.Min(400,m.Top+6);
     if(option=="Space after")m.Bottom=Math.Min(400,m.Bottom+6);
     if(option=="Compact")m.Top=m.Bottom=0;
     p.Margin=m;
    }
    paperChanged=true;MarkEdited(file);paper.Focus();
   });
  }
  Group("Insert");
  if(!complex){
   Cmd("Table 3×3",()=>{
    var table=new Table{CellSpacing=0,Margin=new Thickness(0,6,0,12)};
    var group=new TableRowGroup();table.RowGroups.Add(group);
    for(int r=0;r<3;r++){
     var tr=new TableRow();group.Rows.Add(tr);
     for(int c=0;c<3;c++){
      tr.Cells.Add(new TableCell(new Paragraph(new Run(r==0?"Header "+(c+1):""))){Padding=new Thickness(6),BorderBrush=Brushes.Gray,BorderThickness=new Thickness(.5)});
     }
    }
    var anchor=paper.CaretPosition.Paragraph;
    if(anchor!=null&&flow.Blocks.Contains(anchor))flow.Blocks.InsertAfter(anchor,table);
    else flow.Blocks.Add(table);
    paperChanged=true;MarkEdited(file);count();paper.Focus();
   }).ToolTip="Insert an editable 3×3 table after the current paragraph.";
   Cmd("Page break",()=>{
    var br=new Paragraph(new Run("— Page Break —"){Foreground=Brushes.Gray,FontSize=11}){TextAlignment=TextAlignment.Center,Tag="PageBreak",Margin=new Thickness(0,10,0,10)};
    var anchor=paper.CaretPosition.Paragraph;
    if(anchor!=null&&flow.Blocks.Contains(anchor))flow.Blocks.InsertAfter(anchor,br);
    else flow.Blocks.Add(br);
    paperChanged=true;MarkEdited(file);count();paper.Focus();
   }).ToolTip="Insert a real Word page break marker.";
   Cmd("Date",()=>{
    paper.CaretPosition.InsertTextInRun(DateTime.Now.ToString("yyyy-MM-dd"));
    paperChanged=true;MarkEdited(file);count();paper.Focus();
   }).ToolTip="Insert today's date.";
  }
  Group("Review");
  var spellBtn=Cmd("Spelling",()=>{paper.SpellCheck.IsEnabled=!paper.SpellCheck.IsEnabled;count();paper.Focus();});
  spellBtn.ToolTip="Toggle offline Windows spell checking (right-click underlined words for suggestions).";
  Group("View");Cmd("−",()=>{zoom.ScaleX=zoom.ScaleY=Math.Max(.4,zoom.ScaleX-.1);count();});
  Cmd("+",()=>{zoom.ScaleX=zoom.ScaleY=Math.Min(3,zoom.ScaleX+.1);count();});
  Cmd("Fit",()=>{zoom.ScaleX=zoom.ScaleY=Math.Max(.3,(scroll.ViewportWidth-36)/794);count();});
  Cmd("Print",()=>{var dialog=new PrintDialog();if(dialog.ShowDialog()==true)dialog.PrintDocument(((IDocumentPaginatorSource)flow).DocumentPaginator,"Diskbound document");});
  Group("Find");AddSearch(paper);
  surface.Children.Add(scroll);count();
  commit=()=>{
   if(!paperChanged||complex)return;
   var result=new List<XElement>();
   foreach(var block in flow.Blocks){
    var tbl=block as Table;
    if(tbl!=null){
     var xTbl=new XElement(ns+"tbl",
      new XElement(ns+"tblPr",
       new XElement(ns+"tblBorders",
        new XElement(ns+"top",new XAttribute(ns+"val","single"),new XAttribute(ns+"sz",4),new XAttribute(ns+"color","808080")),
        new XElement(ns+"left",new XAttribute(ns+"val","single"),new XAttribute(ns+"sz",4),new XAttribute(ns+"color","808080")),
        new XElement(ns+"bottom",new XAttribute(ns+"val","single"),new XAttribute(ns+"sz",4),new XAttribute(ns+"color","808080")),
        new XElement(ns+"right",new XAttribute(ns+"val","single"),new XAttribute(ns+"sz",4),new XAttribute(ns+"color","808080")),
        new XElement(ns+"insideH",new XAttribute(ns+"val","single"),new XAttribute(ns+"sz",4),new XAttribute(ns+"color","808080")),
        new XElement(ns+"insideV",new XAttribute(ns+"val","single"),new XAttribute(ns+"sz",4),new XAttribute(ns+"color","808080")))));
     foreach(var grp in tbl.RowGroups)foreach(var row in grp.Rows){
      var xTr=new XElement(ns+"tr");
      foreach(var cell in row.Cells){
       var xTc=new XElement(ns+"tc");
       if(cell.ColumnSpan>1)xTc.Add(new XElement(ns+"tcPr",new XElement(ns+"gridSpan",new XAttribute(ns+"val",cell.ColumnSpan))));
       foreach(var cp in cell.Blocks.OfType<Paragraph>()){
        string cellText=new TextRange(cp.ContentStart,cp.ContentEnd).Text.TrimEnd('\r','\n');
        var tEl=new XElement(ns+"t",cellText);
        if(cellText.StartsWith(" ")||cellText.EndsWith(" "))tEl.SetAttributeValue(XNamespace.Xml+"space","preserve");
        xTc.Add(new XElement(ns+"p",new XElement(ns+"r",tEl)));
       }
       if(!xTc.Elements(ns+"p").Any())xTc.Add(new XElement(ns+"p"));
       xTr.Add(xTc);
      }
      xTbl.Add(xTr);
     }
     result.Add(xTbl);continue;
    }
    var p=block as Paragraph;
    if(p==null)throw new InvalidOperationException("This document has an unsupported block. Undo the last change before saving.");
    if(Equals(p.Tag,"PageBreak")){
     result.Add(new XElement(ns+"p",new XElement(ns+"r",new XElement(ns+"br",new XAttribute(ns+"type","page")))));
     continue;
    }
    XElement old;originals.TryGetValue(p,out old);
    if(old!=null&&initial[p]==ParagraphState(p)){result.Add(new XElement(old));continue;}
    var el=new XElement(ns+"p");if(old!=null)el.Add(old.Attributes().Select(attr=>new XAttribute(attr)));var pp=old==null?null:Child(old,"pPr");
    if(pp!=null)el.Add(new XElement(pp));
    var prop=Props(el,"pPr");
    var margin=Props(prop,"ind");margin.SetAttributeValue(ns+"left",(int)Math.Round(p.Margin.Left*15));
    var spacing=Props(prop,"spacing");spacing.SetAttributeValue(ns+"after",(int)Math.Round(p.Margin.Bottom*15));spacing.SetAttributeValue(ns+"before",(int)Math.Round(p.Margin.Top*15));
    if(p.Tag is string)Props(prop,"pStyle").SetAttributeValue(ns+"val",p.Tag);
    Props(prop,"jc").SetAttributeValue(ns+"val",p.TextAlignment==TextAlignment.Justify?"both":p.TextAlignment.ToString().ToLowerInvariant());
    foreach(var inline in p.Inlines){
     if(inline is LineBreak){el.Add(new XElement(ns+"r",new XElement(ns+"br")));continue;}
     var run=inline as Run;if(run==null)throw new InvalidOperationException("Unsupported inline element. Save cancelled.");
     var rp=new XElement(ns+"rPr",new XElement(ns+"rFonts",new XAttribute(ns+"ascii",run.FontFamily.Source),new XAttribute(ns+"hAnsi",run.FontFamily.Source)),
      new XElement(ns+"b",new XAttribute(ns+"val",run.FontWeight==FontWeights.Bold?1:0)),new XElement(ns+"i",new XAttribute(ns+"val",run.FontStyle==FontStyles.Italic?1:0)),
      new XElement(ns+"strike",new XAttribute(ns+"val",run.TextDecorations!=null&&run.TextDecorations.Any(d=>d.Location==TextDecorationLocation.Strikethrough)?1:0)),
      new XElement(ns+"sz",new XAttribute(ns+"val",(int)Math.Round(run.FontSize*1.5))),
      new XElement(ns+"u",new XAttribute(ns+"val",run.TextDecorations!=null&&run.TextDecorations.Any(d=>d.Location==TextDecorationLocation.Underline)?"single":"none")));
     var saved=run.Tag as XElement;
     if(run.BaselineAlignment==BaselineAlignment.Superscript||run.BaselineAlignment==BaselineAlignment.Subscript||(saved!=null&&Child(saved,"vertAlign")!=null))
      rp.Add(new XElement(ns+"vertAlign",new XAttribute(ns+"val",run.BaselineAlignment.ToString().ToLowerInvariant())));
     if(saved!=null)foreach(var extra in saved.Elements().Where(t=>!rp.Elements(t.Name).Any()).ToArray())rp.Add(new XElement(extra));
     var outRun=new XElement(ns+"r",rp);
     foreach(var segment in System.Text.RegularExpressions.Regex.Split(run.Text,"(\\r\\n|\\r|\\n|\\t)")){
      if(segment=="\t")outRun.Add(new XElement(ns+"tab"));
      else if(segment.StartsWith("\r")||segment.StartsWith("\n"))outRun.Add(new XElement(ns+"br"));
      else if(segment.Length>0)outRun.Add(new XElement(ns+"t",new XAttribute(XNamespace.Xml+"space","preserve"),segment));
     }
     el.Add(outRun);
    }
    result.Add(el);
   }
   body.Elements().Where(e=>Name(e)=="p"||Name(e)=="tbl").Remove();body.AddFirst(result);paperChanged=false;
  };
 }
 void ShowWordPicture(XElement blip,Paragraph paragraph){
  try{
   var relations=Part("word/_rels/document.xml.rels");
   if(relations==null)return;
   var link=relations.Root.Elements().FirstOrDefault(x=>Attr(x,"Id")==Attr(blip,"embed")&&Attr(x,"TargetMode")!="External");
   if(link==null)return;
   var file="word/media/"+Path.GetFileName(Attr(link,"Target"));
   if(!images.ContainsKey(file)){
    using(var zip=ZipFile.OpenRead(path))using(var stream=zip.GetEntry(file).Open()){
     var picture=new BitmapImage();picture.BeginInit();picture.CacheOption=BitmapCacheOption.OnLoad;picture.DecodePixelWidth=720;picture.StreamSource=stream;picture.EndInit();picture.Freeze();images[file]=picture;
    }
   }
   var drawing=blip.Ancestors().FirstOrDefault(x=>Name(x)=="drawing");
   var size=Desc(drawing,"extent");var width=Math.Min(590,Math.Max(12,Num(size,"cx",3800000)/9525d));
   paragraph.Inlines.Add(new InlineUIContainer(new Image{Source=images[file],Width=width,Stretch=Stretch.Uniform}));
  }catch{paragraph.Inlines.Add(new Run("[Picture unavailable]"));}
 }
 // Build one searchable string for adjacent formatted runs. Never bridge objects or paragraphs.
 IEnumerable<TextRange> WordMatches(string text,bool matchCase){
  if(string.IsNullOrEmpty(text))yield break;
  var comparison=matchCase?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase;
  var buffer=new System.Text.StringBuilder();
  var spans=new List<Tuple<int,TextPointer>>();
  var forward=LogicalDirection.Forward;
  for(var p=paper.Document.ContentStart;p!=null;p=p.GetNextContextPosition(forward)){
   var context=p.GetPointerContext(forward);
   if(context==TextPointerContext.Text){
    spans.Add(Tuple.Create(buffer.Length,p));buffer.Append(p.GetTextInRun(forward));continue;
   }
   if(p.GetAdjacentElement(forward) is Run || p.GetAdjacentElement(forward) is Span)continue;
   if(buffer.Length==0)continue;
   string block=buffer.ToString();
   int part=0;
   for(int pos=block.IndexOf(text,comparison);pos>=0;pos=block.IndexOf(text,pos+text.Length,comparison)){
    while(part+1<spans.Count&&spans[part+1].Item1<=pos)part++;
    var start=spans[part].Item2.GetPositionAtOffset(pos-spans[part].Item1,forward);
    int end=pos+text.Length;
    while(part+1<spans.Count&&spans[part+1].Item1<end)part++;
    var finish=spans[part].Item2.GetPositionAtOffset(end-spans[part].Item1,LogicalDirection.Backward);
    yield return new TextRange(start,finish);
   }
   spans.Clear();buffer.Clear();
  }
 }
 int ReplaceEvery(string text,string replacement,bool matchCase){
  if(paper.IsReadOnly||string.IsNullOrEmpty(text))return 0;
  var hits=WordMatches(text,matchCase).Take(10001).ToList();
  if(hits.Count>10000)throw new InvalidOperationException("More than 10,000 matches. Narrow your search.");
  paper.BeginChange();
  try{for(int i=hits.Count-1;i>=0;i--)hits[i].Text=replacement;}
  finally{paper.EndChange();}
  return hits.Count;
 }
 internal void CheckSearch(){
  var para=new Paragraph();
  para.Inlines.Add(new Run("North "));
  para.Inlines.Add(new Run("Star"){FontWeight=FontWeights.Bold});
  para.Inlines.Add(new Run(" and north star"));
  paper.Document.Blocks.Add(para);
  if(WordMatches("North Star",true).Count()!=1||ReplaceEvery("north star","Vega",false)!=2||
    !new TextRange(para.ContentStart,para.ContentEnd).Text.Contains("Vega and Vega"))throw new Exception("Mixed run search");
 }
 void AddSearch(RichTextBox area){
  Label("Find");var q=new TextBox{Width=130,Margin=new Thickness(3)};ribbon.Children.Add(q);
  var exact=new CheckBox{Content="Match case",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0)};
  ribbon.Children.Add(exact);
  Action<bool> locate=back=>{
   if(q.Text.Length==0)return;
   TextRange first=null,last=null,hit=null;
   foreach(var match in WordMatches(q.Text,exact.IsChecked==true)){
    if(first==null)first=match;
    last=match;
    if(back){
     if(match.End.CompareTo(area.Selection.Start)<=0)hit=match;
     else if(hit!=null)break;
    }else if(match.Start.CompareTo(area.Selection.End)>=0){hit=match;break;}
   }
   hit=hit??(back?last:first);
   if(hit==null){hint.Text="No matching text";return;}
   area.Selection.Select(hit.Start,hit.End);area.Focus();
   if(hit.Start.Paragraph!=null)hit.Start.Paragraph.BringIntoView();
   hint.Text="Enter in Find for next match • Shift+Enter for previous";
  };
  Cmd("Previous",()=>locate(true));Cmd("Next",()=>locate(false));
  q.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;locate(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));}};
  var sub=new TextBox{Width=118,Margin=new Thickness(3),ToolTip="Replace with"};
  if(!area.IsReadOnly){
   Label("With");ribbon.Children.Add(sub);
   Cmd("Replace",()=>{
    if(q.Text.Length>0&&string.Equals(area.Selection.Text,q.Text,exact.IsChecked==true?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase))area.Selection.Text=sub.Text;
    locate(false);
   });
   Cmd("Replace all",()=>{if(q.Text.Length==0)return;int count=ReplaceEvery(q.Text,sub.Text,exact.IsChecked==true);area.Focus();hint.Text="Replacements: "+count;});
  }
  PreviewKeyDown+=(s,e)=>{
   if(Keyboard.Modifiers==ModifierKeys.Control&&(e.Key==Key.F||e.Key==Key.H)){
    Activate("Find");q.Focus();q.SelectAll();e.Handled=true;
   }else if(e.Key==Key.F3&&q.Text.Length>0){locate(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));e.Handled=true;}
  };
 }
}
