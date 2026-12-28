using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using System.Text.RegularExpressions;

sealed partial class OfficeDesk {
 DockPanel surface;
 WrapPanel ribbon;
 WrapPanel headings;
 StackPanel groups;
 readonly Dictionary<string,WrapPanel> sections=new Dictionary<string,WrapPanel>();
 readonly Dictionary<string,Button> switches=new Dictionary<string,Button>();
 void Group(string key){
  if(sections.ContainsKey(key)){ribbon=sections[key];return;}
  ribbon=new WrapPanel{Margin=new Thickness(8,1,8,3)};
  groups.Children.Add(ribbon);sections[key]=ribbon;
  var tab=Tool(headings,key,()=>Activate(key));switches[key]=tab;
  tab.FontWeight=FontWeights.SemiBold;
 }
 internal Button ribbonToggle;
 internal bool RibbonVisible{get{return floating.Visibility==Visibility.Visible;}}
 Border floating;
 void SetCompact(bool compact){
  bool opening=!compact&&floating.Visibility==Visibility.Collapsed;
  floating.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
  if(opening&&IsLoaded)SurfaceFade.Show(floating,Equals(TryFindResource("Motion"),true),.70,160);
  ribbonToggle.Content=compact?"\uE70D":"\uE70E";
  ribbonToggle.ToolTip=(compact?"Show":"Hide")+" ribbon (Ctrl+F1)";
  System.Windows.Automation.AutomationProperties.SetName(ribbonToggle,(string)ribbonToggle.ToolTip);
 }
 void Activate(string key){
  if(floating!=null&&ribbonToggle!=null)SetCompact(false);
  if(IsLoaded)SurfaceFade.Show(sections[key],Equals(TryFindResource("Motion"),true),.72,155);
  foreach(var group in sections){
   bool chosen=key==group.Key;group.Value.Visibility=chosen?Visibility.Visible:Visibility.Collapsed;
   switches[group.Key].SetResourceReference(BackgroundProperty,chosen?"Selected":"Surface");
   if(chosen)switches[group.Key].Foreground=Brushes.White;else switches[group.Key].SetResourceReference(ForegroundProperty,"Ink");
  }
 }
 TextBlock hint;
 Action commit;
 internal void FlushVisual(){if(commit!=null)commit();}
 Button Cmd(string text,Action action){return Icons.Apply(Tool(ribbon,text,()=>{try{action();}catch(Exception e){hint.Text=e.Message;}}),text);}
 void Label(string s){ribbon.Children.Add(new TextBlock{Text=s,Margin=new Thickness(9,0,5,0),VerticalAlignment=VerticalAlignment.Center});}
 void Docked(UIElement child,Dock side){DockPanel.SetDock(child,side);surface.Children.Add(child);}
 XDocument Part(string key){
  if(parts.ContainsKey(key))return parts[key];
  using(var zip=ZipFile.OpenRead(path)){
   var entry=zip.GetEntry(key);if(entry==null)return null;
   return parts[key]=Office.Read(entry);
  }
 }
 static string Attr(XElement x,string key,string fallback=""){
  if(x==null)return fallback;var a=x.Attributes().FirstOrDefault(t=>t.Name.LocalName==key);return a==null?fallback:a.Value;
 }
 static int Num(XElement x,string key,int fallback=0){int n;return int.TryParse(Attr(x,key),out n)?n:fallback;}
 static XElement Desc(XElement x,string key){return x==null?null:x.Descendants().FirstOrDefault(y=>Name(y)==key);}
 void BuildVisual(){
  var original=Content;
  try{
   surface=new DockPanel();ribbon=new WrapPanel{Margin=new Thickness(6,1,6,3)};
   hint=new TextBlock{Margin=new Thickness(12,5,12,6),TextTrimming=TextTrimming.CharacterEllipsis};
   headings=new WrapPanel{Margin=new Thickness(6,0,6,0)};groups=new StackPanel();floating=new Border{Child=groups,CornerRadius=new CornerRadius(10),Margin=new Thickness(7,2,7,5),Padding=new Thickness(0,2,0,1)};floating.SetResourceReference(BackgroundProperty,"Bar");
   var titleRow=new DockPanel();
   ribbonToggle=new Button{FontFamily=new FontFamily("Segoe MDL2 Assets"),Width=32,Height=30,Padding=new Thickness(0)};
   ribbonToggle.Click+=(s,e)=>SetCompact(floating.Visibility==Visibility.Visible);
   DockPanel.SetDock(ribbonToggle,Dock.Right);titleRow.Children.Add(ribbonToggle);titleRow.Children.Add(headings);
   PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F1&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;if(!e.IsRepeat)SetCompact(floating.Visibility==Visibility.Visible);}};
   Docked(titleRow,Dock.Top);Docked(floating,Dock.Top);Docked(hint,Dock.Bottom);
   ribbon=headings;
   SaveButtons(headings);
   Group("Home");Group("File");
   string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Microsoft Office\root\Office16",word?"WINWORD.EXE":sheet?"EXCEL.EXE":"POWERPNT.EXE");
   Cmd("Save",()=>RequestSave(false));Cmd("Save As",()=>RequestSave(true));
   if(Office.ExternalEnabled&&File.Exists(exe))Cmd("Open in "+(word?"Word":sheet?"Excel":"PowerPoint"),()=>System.Diagnostics.Process.Start(exe,"\""+path+"\""));
   Group("Home");if(sheet)GridView();else if(word)Paper();else Slides();
   Activate("Home");Content=surface;
  }catch(Exception ex){Content=original;commit=null;status.Text="Basic editor • "+ex.Message;}
 }
 static string Col(int i){string s="";for(i++;i>0;i=(i-1)/26)s=(char)('A'+(i-1)%26)+s;return s;}
 static int Column(string a){int i=0;foreach(char ch in a){if(ch<'A'||ch>'Z')break;i=i*26+ch-'A'+1;}return i-1;}
 class GridLine:System.ComponentModel.INotifyPropertyChanged{
  public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
  public void Refresh(){if(PropertyChanged!=null)PropertyChanged(this,new System.ComponentModel.PropertyChangedEventArgs("Item[]"));}
  public int Index{get;set;}
  public Dictionary<string,Item> Cells;
  public string this[string key]{get{Item v;return Cells.TryGetValue(key+Index,out v)?(v.LocalResult??v.Value):"";}}
 }
 internal DataGrid grid;
 TextBox formula;
 Dictionary<string,Item> cells;
 string sheetFile,addr;
 bool updatingGrid,pending;
 static Button Corner(DependencyObject root){
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
   var child=VisualTreeHelper.GetChild(root,i);var button=child as Button;
   if(button!=null&&button.Command==DataGrid.SelectAllCommand)return button;
   var result=Corner(child);if(result!=null)return result;
  }
  return null;
 }
 void GridView(){
  var files=parts.Keys.Where(k=>k.StartsWith("xl/worksheets/")).ToList();
  if(files.Count==0)throw new Exception("No worksheets");
  var tabs=new WrapPanel{Margin=new Thickness(28,0,0,0)};Docked(tabs,Dock.Bottom);
  var bar=new DockPanel{Margin=new Thickness(8,0,8,5)};
  var address=new TextBox{Width=80,Margin=new Thickness(0,0,10,0),TextAlignment=TextAlignment.Center};
  formula=new TextBox{Height=29,Padding=new Thickness(6,0,6,0)};
  bar.Children.Add(address);bar.Children.Add(new TextBlock{Text="ƒx",FontStyle=FontStyles.Italic,Margin=new Thickness(0,4,12,0)});bar.Children.Add(formula);Docked(bar,Dock.Top);
  grid=new DataGrid{AutoGenerateColumns=false,CanUserAddRows=false,CanUserSortColumns=false,CanUserReorderColumns=false,IsReadOnly=true,EnableColumnVirtualization=true,EnableRowVirtualization=true,RowHeaderWidth=43,RowHeight=25,ColumnHeaderHeight=27,SelectionUnit=DataGridSelectionUnit.Cell,SelectionMode=DataGridSelectionMode.Extended,Background=Brushes.White,Foreground=Brushes.Black,HorizontalGridLinesBrush=Brushes.Gainsboro,VerticalGridLinesBrush=Brushes.Gainsboro,BorderThickness=new Thickness(0)};
  grid.SetResourceReference(BackgroundProperty,"Surface");grid.SetResourceReference(ForegroundProperty,"Ink");
  grid.SetResourceReference(DataGrid.RowBackgroundProperty,"Surface");grid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty,"Hover");grid.SetResourceReference(DataGrid.VerticalGridLinesBrushProperty,"Hover");
  var cellStyle=new Style(typeof(DataGridCell));
  cellStyle.Setters.Add(new Setter(ForegroundProperty,new DynamicResourceExtension("Ink")));
  var highlight=new Trigger{Property=DataGridCell.IsSelectedProperty,Value=true};
  highlight.Setters.Add(new Setter(BackgroundProperty,new DynamicResourceExtension("Selected")));highlight.Setters.Add(new Setter(ForegroundProperty,Brushes.White));cellStyle.Triggers.Add(highlight);
  grid.CellStyle=cellStyle;
  foreach(var type in new[]{typeof(System.Windows.Controls.Primitives.DataGridColumnHeader),typeof(System.Windows.Controls.Primitives.DataGridRowHeader)}){
   var style=new Style(type);style.Setters.Add(new Setter(BackgroundProperty,new DynamicResourceExtension("Bar")));style.Setters.Add(new Setter(ForegroundProperty,new DynamicResourceExtension("Ink")));style.Setters.Add(new Setter(HorizontalContentAlignmentProperty,HorizontalAlignment.Center));style.Setters.Add(new Setter(BorderThicknessProperty,new Thickness(0,0,1,1)));style.Setters.Add(new Setter(BorderBrushProperty,new DynamicResourceExtension("Hover")));grid.Resources[type]=style;
  }
  grid.Loaded+=(s,e)=>{var b=Corner(grid);if(b!=null){b.Style=(Style)FindResource(typeof(Button));b.Content="◢";b.Padding=new Thickness(0);b.Margin=new Thickness(0);b.ToolTip="Select all";b.SetResourceReference(BackgroundProperty,"Bar");}};
  grid.LoadingRow+=(s,e)=>e.Row.Header=e.Row.GetIndex()+1;
  grid.CurrentCellChanged+=(s,e)=>{
   if(updatingGrid)return;
   var line=grid.CurrentItem as GridLine;if(line==null||grid.CurrentColumn==null)return;
   FlushVisual();addr=address.Text=grid.CurrentColumn.Header.ToString()+line.Index;
   Item v;cells.TryGetValue(addr,out v);current=v;
   formula.IsReadOnly=v!=null&&v.Locked&&Child(v.Node,"f")!=null&&Child(v.Node,"f").HasAttributes;
   formula.Text=v==null?"":v.Value;pending=false;
   hint.Text=addr+(formula.IsReadOnly?"   •   Shared/array formula • read only":v!=null&&v.Locked?"   •   Formula ("+(v.LocalResult??"")+") • edit expression or press Enter":"   •   Type value or =formula, Enter to apply   •   Ctrl+C copies");
  };
  formula.TextChanged+=(s,e)=>{if(addr!=null&&!formula.IsReadOnly && formula.Text!=(current==null?"":current.Value)){pending=true;MarkEdited(sheetFile);}};
  commit=()=>{
   if(pending&&addr!=null&&!formula.IsReadOnly && formula.Text!=(current==null?"":current.Value)){
    if(formula.Text.StartsWith("="))InsertAggregate(addr,formula.Text);
    else if(current!=null&&current.Locked){current.Locked=false;current.LocalResult=null;var node=current.Node;node.Elements().Where(x=>Name(x)=="f").Remove();WriteCell(addr,formula.Text);}
    else WriteCell(addr,formula.Text);
   }
   pending=false;
  };
  formula.LostKeyboardFocus+=(s,e)=>FlushVisual();
  formula.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){FlushVisual();grid.Focus();e.Handled=true;}};
  grid.MouseDoubleClick+=(s,e)=>{formula.Focus();formula.SelectAll();};
  grid.PreviewTextInput+=(s,e)=>{if(addr==null||formula.IsReadOnly)return;formula.Focus();formula.Text=e.Text;formula.CaretIndex=formula.Text.Length;e.Handled=true;};
  grid.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.V&&Keyboard.Modifiers==ModifierKeys.Control){try{PasteCells(Clipboard.GetText());}catch(Exception err){hint.Text=err.Message;}e.Handled=true;return;}if(e.Key==Key.F2){formula.Focus();formula.SelectAll();e.Handled=true;}else if(e.Key==Key.Delete&&!formula.IsReadOnly){formula.Clear();FlushVisual();e.Handled=true;}};
  address.KeyDown+=(s,e)=>{if(e.Key!=Key.Enter)return;string a=address.Text.ToUpperInvariant();int c=Column(a),r;
   if(c>=0&&c<grid.Columns.Count && int.TryParse(a.Substring(Col(c).Length),out r)&&r>0&&r<=grid.Items.Count){grid.CurrentCell=new DataGridCellInfo(grid.Items[r-1],grid.Columns[c]);grid.ScrollIntoView(grid.Items[r-1],grid.Columns[c]);grid.Focus();}
   else hint.Text="Address outside the loaded grid";};
  SheetHistoryTools();
  Cmd("Copy",()=>ApplicationCommands.Copy.Execute(null,grid));
  Cmd("Paste cells",()=>PasteCells(Clipboard.GetText()));
  Cmd("Freeze columns",()=>{grid.FrozenColumnCount=grid.FrozenColumnCount>0?0:Math.Max(1,(grid.CurrentColumn==null?0:grid.CurrentColumn.DisplayIndex)+1);});
  Group("Formulas");AggregateTools();
  Group("Data");
  foreach(string mode in new[]{"Trim spaces","Uppercase","Lowercase","Clear contents"})Cmd(mode,()=>CleanCells(mode));
  Cmd("Sort A → Z",()=>SortRecords(false));
  Cmd("Sort Z → A",()=>SortRecords(true));
  Cmd("Insert row",()=>{var l=grid.CurrentItem as GridLine;if(l!=null)ShiftRows(l.Index,1);});
  Cmd("Delete row",()=>{var l=grid.CurrentItem as GridLine;if(l!=null)ShiftRows(l.Index,-1);});
  Cmd("Insert col",()=>{if(grid.CurrentColumn!=null)ShiftCols(grid.CurrentColumn.DisplayIndex,1);});
  Cmd("Delete col",()=>{if(grid.CurrentColumn!=null)ShiftCols(grid.CurrentColumn.DisplayIndex,-1);});
  Cmd("Column stats",()=>{FlushVisual();Stats();hint.Text=status.Text;});
  Group("Home");if(parts.ContainsKey("xl/styles.xml")){
   foreach(string style in new[]{"General","0.00","Percent","Left","Center","Right"})Cmd(style,()=>{FlushVisual();if(current==null)return;int n=style=="General"?0:style=="0.00"?2:style=="Percent"?10:-1;CellStyle(n,n<0?style.ToLowerInvariant():null);hint.Text=addr+"   •   "+style+" applied to saved cell";});
  }
  Group("Find");Label("Search this sheet");
  var search=new TextBox{Width=208,Height=28,Padding=new Thickness(6,2,6,2)};
  ribbon.Children.Add(search);
  Action<int> locate=step=>{
   FlushVisual();
   if(string.IsNullOrWhiteSpace(search.Text))return;
   var matches=cells.Where(pair=>pair.Value.Value.IndexOf(search.Text,StringComparison.CurrentCultureIgnoreCase)>=0 ||
     (pair.Value.LocalResult??"").IndexOf(search.Text,StringComparison.CurrentCultureIgnoreCase)>=0)
    .Select(pair=>new{Key=pair.Key,R=int.Parse(Regex.Match(pair.Key,@"\d+").Value)-1,C=Column(pair.Key)})
    .Where(t=>t.R>=0&&t.R<grid.Items.Count&&t.C>=0&&t.C<grid.Columns.Count).OrderBy(t=>t.R).ThenBy(t=>t.C).ToList();
   if(matches.Count==0){hint.Text="No matching cells in this sheet";return;}
   int index=matches.FindIndex(t=>t.Key==addr);
   index=index<0?(step>0?0:matches.Count-1):(index+step+matches.Count)%matches.Count;
   var hit=matches[index];var line=grid.Items[hit.R];var col=grid.Columns[hit.C];
   grid.SelectedCells.Clear();grid.CurrentCell=new DataGridCellInfo(line,col);if(!grid.SelectedCells.Contains(grid.CurrentCell))grid.SelectedCells.Add(grid.CurrentCell);grid.ScrollIntoView(line,col);
   hint.Text=hit.Key+"    •    Match "+(index+1)+" of "+matches.Count;
  };
  Cmd("Previous",()=>locate(-1));Cmd("Next",()=>locate(1));
  search.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){locate(Keyboard.Modifiers==ModifierKeys.Shift?-1:1);e.Handled=true;}};
  PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){Activate("Find");search.Focus();search.SelectAll();e.Handled=true;}};
  Group("Home");
  var wb=Part("xl/workbook.xml");var rel=Part("xl/_rels/workbook.xml.rels");
  var names=new Dictionary<string,string>();
  if(wb!=null&&rel!=null)foreach(var sh in wb.Descendants().Where(x=>Name(x)=="sheet")){
   var link=rel.Root.Elements().FirstOrDefault(x=>Attr(x,"Id")==Attr(sh,"id"));
   var file="xl/worksheets/"+Path.GetFileName(Attr(link,"Target"));if(files.Contains(file))names[file]=Attr(sh,"name");
  }
  foreach(var file in names.Keys.Concat(files).Distinct()){
   var b=Tool(tabs,names.ContainsKey(file)?names[file]:Path.GetFileNameWithoutExtension(file),()=>SelectSheet(file));
   b.Tag=file;
  }
  surface.Children.Add(grid);SelectSheet(names.Keys.Concat(files).First());
  sheetTabs=tabs;
  if(wb!=null&&rel!=null&&Child(wb.Root,"sheets")!=null&&Part("[Content_Types].xml")!=null)Cmd("+ Sheet",AddSheet);
  HighlightTab();
 }
 internal void AddSheet(){
  FlushVisual();
  var book=parts["xl/workbook.xml"].Root;var sheets=Child(book,"sheets");var ns=book.Name.Namespace;
  var relationships=parts["xl/_rels/workbook.xml.rels"].Root;
  int id=sheets.Elements().Select(x=>Num(x,"sheetId")).DefaultIfEmpty(0).Max()+1;
  while(parts.ContainsKey("xl/worksheets/sheet"+id+".xml")||sheets.Elements().Any(x=>string.Equals(Attr(x,"name"),"Sheet"+id,StringComparison.OrdinalIgnoreCase)))id++;
  string file="xl/worksheets/sheet"+id+".xml",rid="rId"+Guid.NewGuid().ToString("N");
  var types=parts["[Content_Types].xml"].Root;
  sheets.Add(new XElement(ns+"sheet",new XAttribute("name","Sheet"+id),new XAttribute("sheetId",id),new XAttribute(relns+"id",rid)));
  relationships.Add(new XElement(relationships.Name.Namespace+"Relationship",new XAttribute("Id",rid),new XAttribute("Type",relns.NamespaceName+"/worksheet"),new XAttribute("Target",file.Substring(3))));
  types.Add(new XElement(types.Name.Namespace+"Override",new XAttribute("PartName","/"+file),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")));
  parts[file]=new XDocument(new XElement(ns+"worksheet",new XElement(ns+"sheetData")));MarkEdited(file);
  var b=Tool(sheetTabs,"Sheet"+id,()=>SelectSheet(file));b.Tag=file;SelectSheet(file);
 }
 internal void TestDataTools(){
  grid.ColumnFromDisplayIndex(1);WriteCell("B1"," Sample ");grid.SelectedCells.Clear();
  grid.SelectedCells.Add(new DataGridCellInfo(grid.Items[0],grid.Columns[1]));
  CleanCells("Trim spaces");CleanCells("Uppercase");
  if(GridValue("B1")!="SAMPLE"||cells["A3"].LocalResult!="5"||cells["A4"].LocalResult!="21"||cells["A5"].LocalResult!="58")throw new Exception("Workbook data tools");
  HistoryStep(false);if(GridValue("B1")!="Sample")throw new Exception("Undo data cleanup");
 }
 void CleanCells(string mode){
  FlushVisual();
  if(grid.SelectedCells.Count<1||grid.SelectedCells.Count>10000){hint.Text="Select 1 to 10,000 cells.";return;}
  var patch=new Dictionary<string,string>();
  foreach(var cell in grid.SelectedCells){
   if(!cell.IsValid||cell.Column==null||!(cell.Item is GridLine)){hint.Text="Reselect the cells to edit.";return;}
   string key=cell.Column.Header.ToString()+((GridLine)cell.Item).Index;
   Item item;if(!cells.TryGetValue(key,out item)||item.Locked)continue;
   string kind=Attr(item.Node,"t");
   if(mode!="Clear contents"&&kind!="s"&&kind!="inlineStr"&&kind!="str")continue;
   string value=mode=="Clear contents"?"":mode=="Trim spaces"?item.Value.Trim():mode=="Uppercase"?item.Value.ToUpper():item.Value.ToLower();
   double numeric;
   if(value!=item.Value&&!double.TryParse(value,out numeric))patch[key]=value;
  }
  if(patch.Count>0){
   RecordCells(patch.Keys);
   foreach(var pair in patch)WriteCell(pair.Key,pair.Value,false);
   RecalculateRanges();cells.TryGetValue(addr,out current);formula.Text=current==null?"":current.Value;pending=false;
  }
  hint.Text=patch.Count+" changed • formulas preserved";
 }
 internal string GridValue(string key){return cells[key].Value;}
 internal void PasteCells(string text){
  if(addr==null||string.IsNullOrEmpty(text))return;
  FlushVisual();string start=addr;
  int r=int.Parse(Regex.Match(addr,@"\d+").Value),c=Column(addr);
  var lines=text.TrimEnd('\r','\n').Replace("\r","").Split('\n');
  var patch=new List<KeyValuePair<string,string>>();
  for(int i=0;i<lines.Length;i++){
   var values=lines[i].Split('\t');
   for(int j=0;j<values.Length;j++){
    string key=Col(c+j)+(r+i);
    if(patch.Count>=10000||r+i>grid.Items.Count||c+j>=grid.Columns.Count||values[j].Length>32767){hint.Text="Paste exceeds grid or 10,000-cell limit";return;}
    if(cells.ContainsKey(key)&&cells[key].Locked){hint.Text="Paste cancelled • includes formula "+key;return;}
    patch.Add(new KeyValuePair<string,string>(key,values[j]));
   }
  }
  RecordCells(patch.Select(pair=>pair.Key));
  foreach(var pair in patch)WriteCell(pair.Key,pair.Value,false);RecalculateRanges();
  current=cells[start];formula.Text=current.Value;pending=false;hint.Text=patch.Count+" cells pasted";
 }
 WrapPanel sheetTabs;
 void HighlightTab(){if(sheetTabs!=null)foreach(Button b in sheetTabs.Children)b.SetResourceReference(BackgroundProperty,(string)b.Tag==sheetFile?"Hover":"Surface");}
 void SelectSheet(string file){
  FlushVisual();undoCells.Clear();redoCells.Clear();updatingGrid=true;addr=null;current=null;sheetFile=file;HighlightTab();
  cells=new Dictionary<string,Item>();
  int end=1000,last=51;
  foreach(var item in entries.Where(x=>x.File==file)){
   string key=Attr(item.Node,"r");if(!Regex.IsMatch(key,@"^[A-Z]{1,3}\d{1,7}$"))continue;
   cells[key]=item;last=Math.Max(last,Column(key));end=Math.Max(end,int.Parse(Regex.Match(key,@"\d+").Value));
  }
  grid.ItemsSource=null;grid.Columns.Clear();
  for(int i=0;i<=Math.Min(511,last);i++)grid.Columns.Add(new DataGridTextColumn{Header=Col(i),Width=91,Binding=new Binding("["+Col(i)+"]"){Mode=BindingMode.OneWay}});
  grid.ItemsSource=Enumerable.Range(1,Math.Min(100000,end)).Select(i=>new GridLine{Index=i,Cells=cells}).ToArray();
  RecalculateRanges();updatingGrid=false;grid.CurrentCell=new DataGridCellInfo(grid.Items[0],grid.Columns[0]);
 }
 internal void WriteCell(string key,string text,bool refresh=true){
  Item item;
  if(refresh)RecordCells(new[]{key});
  if(!cells.TryGetValue(key,out item)){
   var root=parts[sheetFile].Root;var data=Child(root,"sheetData")??root;var ns=root.Name.Namespace;
   int r=int.Parse(Regex.Match(key,@"\d+").Value);
   var line=data.Elements().FirstOrDefault(x=>Name(x)=="row"&&Num(x,"r")>=r);
   if(line==null||Num(line,"r")!=r){
    var fresh=new XElement(ns+"row",new XAttribute("r",r));if(line!=null)line.AddBeforeSelf(fresh);else data.Add(fresh);line=fresh;
   }
   var node=new XElement(ns+"c",new XAttribute("r",key));
   var after=line.Elements().FirstOrDefault(x=>Name(x)!="c"||Column(Attr(x,"r"))>Column(key));
   if(after!=null)after.AddBeforeSelf(node);else line.Add(node);
   var dimension=Child(root,"dimension");if(dimension!=null)dimension.Remove();
   item=new Item{Node=node,File=sheetFile,Value="",Label=key};cells.Add(key,item);entries.Add(item);
  }
  if(item.Locked)return;
  current=item;loading=true;box.Text=text;loading=false;Edit();if(refresh){RecalculateRanges();cells.TryGetValue(addr,out current);if(current!=null){formula.Text=current.Value;pending=false;}}
  int changedRow=int.Parse(Regex.Match(key,@"\d+").Value);if(changedRow>0&&changedRow<=grid.Items.Count)((GridLine)grid.Items[changedRow-1]).Refresh();hint.Text=key+"   •   Unsaved changes";
 }
}
