using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Controls;

sealed partial class OfficeDesk {
 void AggregateTools(){
  var functions=new ComboBox{ItemsSource=new[]{"SUM","AVERAGE","COUNT","COUNTA","MIN","MAX","MEDIAN","PRODUCT","SUMSQ"},SelectedIndex=0,Width=96,VerticalAlignment=System.Windows.VerticalAlignment.Center};
  ribbon.Children.Add(functions);
  Cmd("Insert below",()=>{
   FlushVisual();
   var selection=grid.SelectedCells;
   if(selection.Count<1||selection.Count>10000){hint.Text="Select up to 10,000 cells in one rectangle.";return;}
   int top=selection.Min(c=>((GridLine)c.Item).Index),bottom=selection.Max(c=>((GridLine)c.Item).Index);
   int left=selection.Min(c=>c.Column.DisplayIndex),right=selection.Max(c=>c.Column.DisplayIndex);
   if((bottom-top+1)*(right-left+1)!=selection.Count||bottom>=grid.Items.Count){hint.Text="Select a rectangle with space below.";return;}
   string key=Col(left)+(bottom+1);
   if(cells.ContainsKey(key)&&cells[key].Value!=""){hint.Text=key+" is occupied. No changes made.";return;}
   string expr="="+functions.SelectedItem+"("+Col(left)+top+":"+Col(right)+bottom+")";
   InsertAggregate(key,expr);
   grid.ScrollIntoView(grid.Items[bottom],grid.Columns[left]);
  }).ToolTip="Calculate a selected rectangle in the first blank cell immediately below it.";
  Cmd("Recalculate",()=>{FlushVisual();RecalculateRanges();hint.Text="Formulas recalculated locally.";}).ToolTip="Re-evaluate all formulas on this sheet, including IF, VLOOKUP, XLOOKUP and cross-sheet references.";
 }
 string ActiveSheetName(){
  var wb=Part("xl/workbook.xml");var rel=Part("xl/_rels/workbook.xml.rels");
  if(wb!=null&&rel!=null){
   foreach(var sh in wb.Descendants().Where(x=>Name(x)=="sheet")){
    var link=rel.Root.Elements().FirstOrDefault(x=>Attr(x,"Id")==Attr(sh,"id"));
    if(link!=null&&"xl/worksheets/"+Path.GetFileName(Attr(link,"Target"))==sheetFile)return Attr(sh,"name");
   }
  }
  return Path.GetFileNameWithoutExtension(sheetFile??"Sheet1");
 }
 string SheetFileByName(string name){
  if(string.IsNullOrEmpty(name))return sheetFile;
  var wb=Part("xl/workbook.xml");var rel=Part("xl/_rels/workbook.xml.rels");
  if(wb!=null&&rel!=null){
   foreach(var sh in wb.Descendants().Where(x=>Name(x)=="sheet")){
    if(string.Equals(Attr(sh,"name"),name,StringComparison.OrdinalIgnoreCase)){
     var link=rel.Root.Elements().FirstOrDefault(x=>Attr(x,"Id")==Attr(sh,"id"));
     if(link!=null)return "xl/worksheets/"+Path.GetFileName(Attr(link,"Target"));
    }
   }
  }
  return null;
 }
 Dictionary<string,Item> SheetMap(string file){
  if(file==sheetFile&&cells!=null)return cells;
  var map=new Dictionary<string,Item>(StringComparer.OrdinalIgnoreCase);
  foreach(var item in entries.Where(x=>x.File==file)){
   string key=Attr(item.Node,"r");
   if(Regex.IsMatch(key,@"^[A-Z]{1,3}\d{1,7}$"))map[key]=item;
  }
  return map;
 }
 internal void InsertAggregate(string key,string expr){
  string result;bool isNum;
  if(!Calculate(expr,out result,out isNum)){hint.Text="Invalid formula expression.";return;}
  var original=current;
  WriteCell(key,isNum?result:"");
  var item=cells[key];var node=item.Node;var ns=node.Name.Namespace;
  node.Elements().Where(x=>Name(x)=="v"||Name(x)=="is"||Name(x)=="f").Remove();
  node.SetAttributeValue("t",result.StartsWith("#")?"e":isNum?"n":"str");
  node.AddFirst(new XElement(ns+"f",expr.Substring(1)),new XElement(ns+"v",result));
  item.Locked=true;item.LocalResult=result;item.Value=expr;
  MarkEdited(sheetFile);
  RecalculateRanges();
  current=original;
  int r=int.Parse(Regex.Match(key,@"\d+").Value);
  if(r>0&&r<=grid.Items.Count)((GridLine)grid.Items[r-1]).Refresh();
  hint.Text=key+"    "+expr+"    →    "+result;
 }
 bool Calculate(string expr,out string result){
  bool isNum;return Calculate(expr,out result,out isNum);
 }
 bool Calculate(string expr,out string result,out bool isNum){
  var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var cache=new Dictionary<string,Tuple<string,bool>>(StringComparer.OrdinalIgnoreCase);
  string activeName=ActiveSheetName();
  Func<string,string,object> read=null;
  read=(sh,key)=>{
   string targetFile=string.Equals(sh,activeName,StringComparison.OrdinalIgnoreCase)?sheetFile:SheetFileByName(sh);
   if(targetFile==null)return "#REF!";
   var map=SheetMap(targetFile);
   Item cell;
   if(!map.TryGetValue(key,out cell))return null;
   if(cell.Locked){
    var f=Child(cell.Node,"f");
    if(f!=null&&!f.HasAttributes&&cell.Value.StartsWith("=")){
     string id=targetFile+"!"+key;
     Tuple<string,bool> cached;
     if(cache.TryGetValue(id,out cached))return cached.Item1;
     if(!visited.Add(id))return "#CYCLE!";
     try{
      string val;bool num;
      FormulaEngine.TryEvaluate(cell.Value,sh,read,out val,out num);
      cache[id]=Tuple.Create(val,num);
      return val;
     }finally{visited.Remove(id);}
    }
    return cell.LocalResult??cell.Value;
   }
   string kind=Attr(cell.Node,"t","n");
   if(kind=="e")return cell.Value.StartsWith("#")?cell.Value:"#VALUE!";
   if(kind=="n"){double d;if(double.TryParse(cell.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out d))return d;}
   return cell.Value;
  };
  return FormulaEngine.TryEvaluate(expr,activeName,read,out result,out isNum);
 }
 void RecalculateRanges(){
  if(cells==null)return;
  string activeName=ActiveSheetName();
  var cache=new Dictionary<string,Tuple<string,bool>>(StringComparer.OrdinalIgnoreCase);
  foreach(var pair in cells.ToList()){
   var cell=pair.Value;
   var f=Child(cell.Node,"f");
   if(!cell.Locked||f==null||f.HasAttributes||!cell.Value.StartsWith("="))continue;
   string id=sheetFile+"!"+pair.Key;
   Tuple<string,bool> computed;
   if(!cache.TryGetValue(id,out computed)){
    var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase){id};
    Func<string,string,object> read=null;
    read=(sh,key)=>{
     string targetFile=string.Equals(sh,activeName,StringComparison.OrdinalIgnoreCase)?sheetFile:SheetFileByName(sh);
     if(targetFile==null)return "#REF!";
     var map=SheetMap(targetFile);
     Item target;if(!map.TryGetValue(key,out target))return null;
     if(target.Locked){
      var tf=Child(target.Node,"f");
      if(tf!=null&&!tf.HasAttributes&&target.Value.StartsWith("=")){
       string tid=targetFile+"!"+key;
       Tuple<string,bool> hit;
       if(cache.TryGetValue(tid,out hit))return hit.Item1;
       if(!visited.Add(tid))return "#CYCLE!";
       try{
        string v;bool n;
        FormulaEngine.TryEvaluate(target.Value,sh,read,out v,out n);
        cache[tid]=Tuple.Create(v,n);
        return v;
       }finally{visited.Remove(tid);}
      }
      return target.LocalResult??target.Value;
     }
     string kind=Attr(target.Node,"t","n");
     if(kind=="e")return target.Value.StartsWith("#")?target.Value:"#VALUE!";
     if(kind=="n"){double d;if(double.TryParse(target.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out d))return d;}
     return target.Value;
    };
    string result;bool isNum;
    if(!FormulaEngine.TryEvaluate(cell.Value,activeName,read,out result,out isNum))continue;
    computed=Tuple.Create(result,isNum);
    cache[id]=computed;
   }
   var previous=cell.LocalResult;
   cell.LocalResult=computed.Item1;
   var value=Child(cell.Node,"v");
   if(value==null){value=new XElement(cell.Node.Name.Namespace+"v");f.AddAfterSelf(value);}
   string tAttr=computed.Item1.StartsWith("#")?"e":computed.Item2?"n":"str";
   if(value.Value!=computed.Item1||Attr(cell.Node,"t")!=tAttr){
    value.Value=computed.Item1;
    cell.Node.SetAttributeValue("t",tAttr);
   }
   if(previous!=computed.Item1){
    int row=int.Parse(Regex.Match(pair.Key,@"\d+").Value);
    if(row>0&&row<=grid.Items.Count)((GridLine)grid.Items[row-1]).Refresh();
   }
  }
 }
 bool HasFormulasOnSheet(){return cells!=null&&cells.Values.Any(x=>x.Locked);}
 internal void ShiftRows(int atRow,int delta){
  FlushVisual();
  if(atRow<1){hint.Text="Select a cell first.";return;}
  if(HasFormulasOnSheet()){hint.Text="Row insert/delete paused: this sheet has formulas whose references would shift.";return;}
  var root=parts[sheetFile].Root;var data=Child(root,"sheetData")??root;
  var rows=data.Elements().Where(x=>Name(x)=="row").OrderBy(x=>Num(x,"r")).ToList();
  foreach(var rowEl in rows){
   int r=Num(rowEl,"r");
   if(delta<0&&r==atRow){rowEl.Remove();continue;}
   if(r>=atRow){
    int next=r+delta;
    rowEl.SetAttributeValue("r",next);
    foreach(var c in rowEl.Elements().Where(x=>Name(x)=="c")){
     string refKey=Attr(c,"r");
     if(Regex.IsMatch(refKey,@"^[A-Z]{1,3}\d+$")){
      c.SetAttributeValue("r",Regex.Match(refKey,@"^[A-Z]+").Value+next);
     }
    }
   }
  }
  RebuildSheetEntries();MarkEdited(sheetFile);SelectSheet(sheetFile);
  hint.Text=(delta>0?"Inserted":"Deleted")+" row "+atRow+".";
 }
 internal void ShiftCols(int atCol,int delta){
  FlushVisual();
  if(atCol<0){hint.Text="Select a cell first.";return;}
  if(HasFormulasOnSheet()){hint.Text="Column insert/delete paused: this sheet has formulas whose references would shift.";return;}
  var root=parts[sheetFile].Root;var data=Child(root,"sheetData")??root;
  foreach(var rowEl in data.Elements().Where(x=>Name(x)=="row")){
   foreach(var c in rowEl.Elements().Where(x=>Name(x)=="c").ToList()){
    string refKey=Attr(c,"r");
    if(!Regex.IsMatch(refKey,@"^[A-Z]{1,3}\d+$"))continue;
    int col=Column(refKey);
    int r=int.Parse(Regex.Match(refKey,@"\d+").Value);
    if(delta<0&&col==atCol){c.Remove();continue;}
    if(col>=atCol)c.SetAttributeValue("r",Col(col+delta)+r);
   }
  }
  RebuildSheetEntries();MarkEdited(sheetFile);SelectSheet(sheetFile);
  hint.Text=(delta>0?"Inserted":"Deleted")+" column "+Col(atCol)+".";
 }
 void RebuildSheetEntries(){
  entries.RemoveAll(e=>e.File==sheetFile);
  var strings=parts.ContainsKey("xl/sharedStrings.xml")?parts["xl/sharedStrings.xml"]:null;
  var shared=strings==null?new string[0]:strings.Descendants().Where(x=>Name(x)=="si").Select(Text).ToArray();
  string label="Sheet "+Regex.Match(Path.GetFileName(sheetFile),@"\d+").Value+"   ·   ";
  foreach(var n in parts[sheetFile].Descendants().Where(x=>Name(x)=="c")){
   var item=new Item{Node=n,File=sheetFile,Label=label+Attr(n,"r")};
   var f=Child(n,"f");var val=Child(n,"v");int id;
   item.Value=val==null?Text(n):val.Value;
   if(Attr(n,"t")=="s"&&int.TryParse(item.Value,out id)&&id>=0&&id<shared.Length)item.Value=shared[id];
   if(f!=null){item.Value="="+f.Value;item.Locked=true;}
   entries.Add(item);
  }
 }
 internal void SortRecords(bool descending,int sortCol=-1){
  FlushVisual();
  if(sortCol<0)sortCol=grid.CurrentColumn!=null?grid.CurrentColumn.DisplayIndex:0;
  if(HasFormulasOnSheet()){hint.Text="Record sort paused: this sheet has formulas whose references would move.";return;}
  string colName=Col(sortCol);
  var root=parts[sheetFile].Root;var data=Child(root,"sheetData")??root;
  var rowEls=data.Elements().Where(x=>Name(x)=="row").OrderBy(x=>Num(x,"r")).ToList();
  if(rowEls.Count<2){hint.Text="Need at least two rows to sort.";return;}
  bool keepHeader=false;
  Item first;
  if(cells.TryGetValue(colName+"1",out first)&&Attr(first.Node,"t")!="n"&&rowEls.Count>2)keepHeader=true;
  var bodyRows=keepHeader?rowEls.Skip(1).ToList():rowEls;
  var slots=bodyRows.Select(r=>Num(r,"r")).ToList();
  var keyed=bodyRows.Select(r=>{
   string key=colName+Num(r,"r");Item it;
   string v=cells.TryGetValue(key,out it)?it.Value:"";
   double d;bool isNum=double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out d);
   return new{Row=r,Raw=v,Num=d,IsNum=isNum};
  }).ToList();
  keyed.Sort((a,b)=>{
   if(a.IsNum&&b.IsNum)return a.Num.CompareTo(b.Num);
   if(a.Raw.Length==0&&b.Raw.Length>0)return 1;
   if(b.Raw.Length==0&&a.Raw.Length>0)return -1;
   return string.Compare(a.Raw,b.Raw,StringComparison.CurrentCultureIgnoreCase);
  });
  if(descending)keyed.Reverse();
  foreach(var r in bodyRows)r.Remove();
  for(int i=0;i<keyed.Count;i++){
   var rEl=keyed[i].Row;int newR=slots[i];
   rEl.SetAttributeValue("r",newR);
   foreach(var c in rEl.Elements().Where(x=>Name(x)=="c")){
    string refKey=Attr(c,"r");
    if(Regex.IsMatch(refKey,@"^[A-Z]{1,3}\d+$"))c.SetAttributeValue("r",Regex.Match(refKey,@"^[A-Z]+").Value+newR);
   }
   data.Add(rEl);
  }
  RebuildSheetEntries();MarkEdited(sheetFile);SelectSheet(sheetFile);
  hint.Text="Sorted rows by column "+colName+(keepHeader?" (kept row 1 header).":".");
 }
}
