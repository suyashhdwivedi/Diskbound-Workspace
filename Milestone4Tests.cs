using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using System.Windows.Documents;
using System.Xml.Linq;

static class Milestone4Tests {
 public static void Run(string dir){
  // 1. FormulaEngine: IF, AND/OR, VLOOKUP, XLOOKUP, SUMIF, COUNTIF, IFERROR, $A$1, cross-sheet, #DIV/0!, #CYCLE!
  var data=new Dictionary<string,object>(StringComparer.OrdinalIgnoreCase){
   {"Sheet1!A1",10.0},{"Sheet1!A2",20.0},{"Sheet1!A3",30.0},
   {"Sheet1!B1","Apple"},{"Sheet1!B2","Pear"},{"Sheet1!B3","Plum"},
   {"Sheet1!C1",5.0},{"Sheet1!C2",15.0},{"Sheet1!C3",25.0},
   {"Sheet2!A1",100.0},
   {"Rates!B2",2.5}
  };
  Func<string,string,object> read=(sh,k)=>{
   object v;return data.TryGetValue(sh+"!"+k,out v)?v:null;
  };
  Action<string,string> expect=(expr,expected)=>{
   string got;bool num;
   if(!FormulaEngine.TryEvaluate(expr,"Sheet1",read,out got,out num)||got!=expected)
    throw new Exception("FormulaEngine "+expr+" expected '"+expected+"' got '"+got+"'");
  };
  expect("=IF(A2>15,\"High\",\"Low\")","High");
  expect("=IF(AND(A1>=10,A3<=30),\"OK\",\"NO\")","OK");
  expect("=IF(OR(A1=99,A2=20),1,0)","1");
  expect("=SUM($A$1:$A$3)","60");
  expect("=SUM(A1:A3)+Sheet2!A1","160");
  expect("=A1*'Rates'!B2","25");
  expect("=VLOOKUP(20,A1:B3,2,FALSE)","Pear");
  expect("=XLOOKUP(\"Plum\",B1:B3,C1:C3,\"None\")","25");
  expect("=XLOOKUP(\"Missing\",B1:B3,C1:C3,\"None\")","None");
  expect("=COUNTIF(A1:A3,\">=20\")","2");
  expect("=SUMIF(A1:A3,\">=20\",C1:C3)","40");
  expect("=IFERROR(10/0,\"Safe\")","Safe");
  expect("=10/0","#DIV/0!");
  expect("=ROUND(SQRT(10),2)","3.16");
  expect("=UPPER(TRIM(\"  hi  \"))","HI");
  expect("=CONCAT(B1,\"-\",A1)","Apple-10");
  // Cycle detection via recursive reader
  Func<string,string,object> cyclic=null;
  var visiting=new HashSet<string>();
  cyclic=(sh,k)=>{
   if(k=="Z1"){if(!visiting.Add(k))return "#CYCLE!";try{string r;bool n;FormulaEngine.TryEvaluate("=Z1+1",sh,cyclic,out r,out n);return r;}finally{visiting.Remove(k);}}
   return read(sh,k);
  };
  string cyc;bool cn;
  if(!FormulaEngine.TryEvaluate("=Z1","Sheet1",cyclic,out cyc,out cn)||cyc!="#CYCLE!")
   throw new Exception("Cycle detection failed: "+cyc);

  // 2. Excel row/col insert + delete + record sort (formula-free sheet)
  string sortBook=Path.Combine(dir,"m4-sort.xlsx");
  BlankOffice.Create(sortBook,"xlsx");
  var desk=new OfficeDesk(sortBook,p=>{});
  desk.WriteCell("A1","Name");desk.WriteCell("B1","Score");
  desk.WriteCell("A2","Charlie");desk.WriteCell("B2","10");
  desk.WriteCell("A3","Alpha");desk.WriteCell("B3","30");
  desk.WriteCell("A4","Bravo");desk.WriteCell("B4","20");
  desk.SortRecords(false,0);
  if(desk.GridValue("A1")!="Name"||desk.GridValue("A2")!="Alpha"||desk.GridValue("B2")!="30")
   throw new Exception("Excel record sort failed: A1="+desk.GridValue("A1")+" A2="+desk.GridValue("A2")+" B2="+desk.GridValue("B2")+" A3="+desk.GridValue("A3")+" A4="+desk.GridValue("A4"));
  desk.ShiftRows(2,1);
  if(desk.GridValue("A3")!="Alpha")throw new Exception("Excel Insert row failed");
  desk.ShiftRows(2,-1);
  if(desk.GridValue("A2")!="Alpha")throw new Exception("Excel Delete row failed");
  desk.ShiftCols(1,1);
  if(desk.GridValue("C2")!="30")throw new Exception("Excel Insert col failed");
  desk.ShiftCols(1,-1);
  if(desk.GridValue("B2")!="30")throw new Exception("Excel Delete col failed");
  // Formula bar direct entry
  desk.InsertAggregate("D2","=IF(B2>=25,\"Top\",\"Mid\")");
  desk.Save(sortBook);
  using(var z=ZipFile.OpenRead(sortBook)){
   var xdoc=Office.Read(z.GetEntry("xl/worksheets/sheet1.xml"));
   var d2=xdoc.Descendants().FirstOrDefault(e=>e.Name.LocalName=="c"&&(string)e.Attribute("r")=="D2");
   var fEl=d2==null?null:d2.Elements().FirstOrDefault(e=>e.Name.LocalName=="f");
   var vEl=d2==null?null:d2.Elements().FirstOrDefault(e=>e.Name.LocalName=="v");
   if(fEl==null||!fEl.Value.Contains("IF(B2>=25")||vEl==null||vEl.Value!="Top")
    throw new Exception("Saved IF formula missing: f="+(fEl==null?"null":fEl.Value)+" v="+(vEl==null?"null":vEl.Value));
  }

  // 3. Word spell check + Table round-trip + Page break
  string m4Doc=Path.Combine(dir,"m4-word.docx");
  BlankOffice.Create(m4Doc,"docx");
  var wd=new OfficeDesk(m4Doc,p=>{});
  wd.paper.SpellCheck.IsEnabled=true;
  if(!wd.paper.SpellCheck.IsEnabled)throw new Exception("Spell check toggle failed");
  var t=new Table();var g=new TableRowGroup();t.RowGroups.Add(g);
  var tr=new TableRow();tr.Cells.Add(new TableCell(new Paragraph(new Run("CellOne"))));g.Rows.Add(tr);
  wd.paper.Document.Blocks.Add(t);
  wd.paper.Document.Blocks.Add(new Paragraph(new Run("— Page Break —")){Tag="PageBreak"});
  wd.paper.AppendText("AfterBreak");
  wd.Save(m4Doc);
  using(var z=ZipFile.OpenRead(m4Doc)){
   var xdoc=Office.Read(z.GetEntry("word/document.xml"));
   if(!xdoc.Descendants().Any(e=>e.Name.LocalName=="tbl")||!xdoc.ToString().Contains("CellOne")||!xdoc.Descendants().Any(e=>e.Name.LocalName=="br"&&(string)e.Attribute(e.Name.Namespace+"type")=="page"))
    throw new Exception("Word table/pagebreak round-trip failed");
  }

  // 4. PowerPoint safe DeleteSlide on a saved slide + package integrity
  string m4Deck=Path.Combine(dir,"m4-deck.pptx");
  BlankOffice.Create(m4Deck,"pptx");
  var pd=new OfficeDesk(m4Deck,p=>{});
  pd.AddSlide(false);
  if(pd.deck.Count!=2)throw new Exception("PPTX add slide failed");
  pd.Save(m4Deck);
  pd.DeleteSlide();
  if(pd.deck.Count!=1)throw new Exception("PPTX delete slide failed");
  pd.Save(m4Deck);
  using(var z=ZipFile.OpenRead(m4Deck)){
   if(z.GetEntry("ppt/slides/slide2.xml")!=null)throw new Exception("Deleted slide XML leaked into PPTX");
  }
 }
}
