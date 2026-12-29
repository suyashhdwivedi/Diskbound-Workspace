using System;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Windows;

partial class Studio {
 void NewMenu(){
  Menu("Add",new Dictionary<string,Action>{{"Document   .docx",()=>CreateFile("docx")},{"Workbook   .xlsx",()=>CreateFile("xlsx")},{"Presentation   .pptx",()=>CreateFile("pptx")}});
 }
 void CreateFile(string type){
  var dialog=new Microsoft.Win32.SaveFileDialog{Filter=type.ToUpperInvariant()+"|*."+type,FileName=type=="docx"?"Document":type=="xlsx"?"Workbook":"Presentation",DefaultExt="."+type,OverwritePrompt=false};
  if(dialog.ShowDialog(window)!=true)return;
  try{
   if(!dialog.FileName.EndsWith("."+type,StringComparison.OrdinalIgnoreCase))throw new IOException("Keep the selected file extension.");
   BlankOffice.Create(dialog.FileName,type);Add(new[]{dialog.FileName});
  }catch(Exception ex){MessageBox.Show(window,ex.Message,"New file");}
 }
 void TestNewFiles(string dir){
  foreach(string type in new[]{"docx","xlsx","pptx"}){
   string file=Path.Combine(dir,"Blank."+type);
   BlankOffice.Create(file,type);
   Office.Open(file);
   var desk=new OfficeDesk(file,p=>{});
   if(type=="docx"){
    desk.paper.AppendText("First paragraph");
    desk.paper.SelectAll();
    desk.paper.Selection.ApplyPropertyValue(System.Windows.Documents.Inline.BaselineAlignmentProperty,BaselineAlignment.Superscript);
    desk.CheckSearch();
   }
   else if(type=="xlsx"){desk.WriteCell("A1","3");desk.WriteCell("A2","7");desk.InsertAggregate("A3","=MEDIAN(A1:A2)");
    desk.InsertAggregate("A4","=PRODUCT(A1:A2)");desk.InsertAggregate("A5","=SUMSQ(A1:A2)");
    desk.TestDataTools();}
   else {desk.SetBackground("E1EFFF");desk.AddSlide(false);desk.Shape("rect",true);}
   desk.Save(file);
   Office.Open(file);
   var reopened=new OfficeDesk(file,p=>{});
   if(type=="docx"&&!new System.Windows.Documents.TextRange(reopened.paper.Document.ContentStart,reopened.paper.Document.ContentEnd).Text.Contains("Vega and Vega"))throw new Exception("Saved replacements");
   if(type=="pptx"&&reopened.deck.Count!=2)throw new Exception("New slide missing");
   using(var z=ZipFile.OpenRead(file)){
    string content="";
    foreach(var part in z.Entries)content+=Office.Read(part).ToString();
    if(type=="docx"&&!content.Contains("superscript")||type=="pptx"&&!content.Contains("E1EFFF"))throw new Exception("Style save failure "+type);
    if(!content.Contains(type=="docx"?"First paragraph":type=="xlsx"?"MEDIAN(A1:A2)":"slide2.xml"))throw new Exception("New file save failed "+type);
   }
  }
 }
}
static class BlankOffice {
 const string rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
 const string main="http://schemas.openxmlformats.org/";
 const string drawing="xmlns:a='http://schemas.openxmlformats.org/drawingml/2006/main'";
 const string ns="xmlns:p='http://schemas.openxmlformats.org/presentationml/2006/main' "+drawing+" xmlns:r='"+rel+"'";
 const string tree="<p:cSld><p:spTree><p:nvGrpSpPr><p:cNvPr id='1' name=''/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr/>";
 const string end="</p:spTree></p:cSld>";
 static string Links(params string[] pairs){
  string s="<Relationships xmlns='"+main+"package/2006/relationships'>";
  for(int i=0;i<pairs.Length;i+=2)s+="<Relationship Id='rId"+(1+i/2)+"' Type='"+rel+"/"+pairs[i]+"' Target='"+pairs[i+1]+"'/>";
  return s+"</Relationships>";
 }
 static string Theme(){
  string c="",fill="<a:solidFill><a:schemeClr val='phClr'/></a:solidFill>";
  string[] colors={"151719","FFFFFF","30363B","F6F4EF","C54416","3273BA","D17B34","168681","AB4476","65707E","2155AA","8C341E"};
  int i=0;foreach(string key in "dk1 lt1 dk2 lt2 accent1 accent2 accent3 accent4 accent5 accent6 hlink folHlink".Split(' '))c+="<a:"+key+"><a:srgbClr val='"+colors[i++]+"'/></a:"+key+">";
  string fonts="",line="<a:ln w='12700'>"+fill+"</a:ln>",effect="<a:effectStyle><a:effectLst/></a:effectStyle>";
  foreach(string f in new[]{"majorFont","minorFont"})fonts+="<a:"+f+"><a:latin typeface='Calibri'/><a:ea typeface=''/><a:cs typeface=''/></a:"+f+">";
  return "<a:theme "+drawing+" name='Diskbound'><a:themeElements><a:clrScheme name='Cinder'>"+c+"</a:clrScheme><a:fontScheme name='Office'>"+fonts+"</a:fontScheme><a:fmtScheme name='Simple'><a:fillStyleLst>"+fill+fill+fill+"</a:fillStyleLst><a:lnStyleLst>"+line+line+line+"</a:lnStyleLst><a:effectStyleLst>"+effect+effect+effect+"</a:effectStyleLst><a:bgFillStyleLst>"+fill+fill+fill+"</a:bgFillStyleLst></a:fmtScheme></a:themeElements></a:theme>";
 }
 public static void Create(string file,string type){
  if(File.Exists(file))throw new IOException("Choose an unused name for a new file. Use Save As to replace an existing file.");
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var zip=ZipFile.Open(tmp,ZipArchiveMode.Create)){
    Action<string,string> put=(name,xml)=>{using(var stream=zip.CreateEntry(name).Open())XDocument.Parse(xml).Save(stream);};
    string types="<Types xmlns='"+main+"package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='xml' ContentType='application/xml'/>";
    Action<string,string,string> part=(path,mime,xml)=>{put(path,xml);types+="<Override PartName='/"+path+"' ContentType='application/vnd.openxmlformats-officedocument."+mime+"+xml'/>";};
    put("_rels/.rels",Links("officeDocument",type=="docx"?"word/document.xml":type=="xlsx"?"xl/workbook.xml":"ppt/presentation.xml"));
    if(type=="docx"){
     string w="xmlns:w='"+main+"wordprocessingml/2006/main'";
     part("word/document.xml","wordprocessingml.document.main","<w:document "+w+"><w:body><w:p/><w:sectPr><w:pgSz w:w='11906' w:h='16838'/><w:pgMar w:top='1440' w:right='1440' w:bottom='1440' w:left='1440' w:header='720' w:footer='720' w:gutter='0'/></w:sectPr></w:body></w:document>");
     put("word/_rels/document.xml.rels",Links("styles","styles.xml"));
     part("word/styles.xml","wordprocessingml.styles","<w:styles "+w+"><w:style w:type='paragraph' w:default='1' w:styleId='Normal'><w:name w:val='Normal'/></w:style><w:style w:type='paragraph' w:styleId='Heading1'><w:name w:val='heading 1'/><w:pPr><w:outlineLvl w:val='0'/></w:pPr></w:style><w:style w:type='paragraph' w:styleId='Heading2'><w:name w:val='heading 2'/><w:pPr><w:outlineLvl w:val='1'/></w:pPr></w:style></w:styles>");
    }else if(type=="xlsx"){
     string x="xmlns='"+main+"spreadsheetml/2006/main'";
     part("xl/workbook.xml","spreadsheetml.sheet.main","<workbook "+x+" xmlns:r='"+rel+"'><sheets><sheet name='Sheet1' sheetId='1' r:id='rId1'/></sheets></workbook>");
     put("xl/_rels/workbook.xml.rels",Links("worksheet","worksheets/sheet1.xml","styles","styles.xml"));
     part("xl/worksheets/sheet1.xml","spreadsheetml.worksheet","<worksheet "+x+"><sheetData/></worksheet>");
     part("xl/styles.xml","spreadsheetml.styles","<styleSheet "+x+"><fonts count='1'><font><sz val='11'/><name val='Calibri'/></font></fonts><fills count='2'><fill><patternFill patternType='none'/></fill><fill><patternFill patternType='gray125'/></fill></fills><borders count='1'><border/></borders><cellStyleXfs count='1'><xf numFmtId='0' fontId='0' fillId='0' borderId='0'/></cellStyleXfs><cellXfs count='1'><xf numFmtId='0' fontId='0' fillId='0' borderId='0' xfId='0'/></cellXfs><cellStyles count='1'><cellStyle name='Normal' xfId='0' builtinId='0'/></cellStyles></styleSheet>");
    }else{
     part("ppt/presentation.xml","presentationml.presentation.main","<p:presentation "+ns+"><p:sldMasterIdLst><p:sldMasterId id='2147483648' r:id='rId1'/></p:sldMasterIdLst><p:sldIdLst><p:sldId id='256' r:id='rId2'/></p:sldIdLst><p:sldSz cx='12192000' cy='6858000'/><p:notesSz cx='6858000' cy='9144000'/></p:presentation>");
     put("ppt/_rels/presentation.xml.rels",Links("slideMaster","slideMasters/slideMaster1.xml","slide","slides/slide1.xml"));
     part("ppt/slides/slide1.xml","presentationml.slide","<p:sld "+ns+">"+tree+end+"</p:sld>");
     put("ppt/slides/_rels/slide1.xml.rels",Links("slideLayout","../slideLayouts/slideLayout1.xml"));
     part("ppt/slideLayouts/slideLayout1.xml","presentationml.slideLayout","<p:sldLayout "+ns+" type='blank' preserve='1'>"+tree+end+"</p:sldLayout>");
     put("ppt/slideLayouts/_rels/slideLayout1.xml.rels",Links("slideMaster","../slideMasters/slideMaster1.xml"));
     part("ppt/slideMasters/slideMaster1.xml","presentationml.slideMaster","<p:sldMaster "+ns+">"+tree+end+"<p:clrMap bg1='lt1' tx1='dk1' bg2='lt2' tx2='dk2' accent1='accent1' accent2='accent2' accent3='accent3' accent4='accent4' accent5='accent5' accent6='accent6' hlink='hlink' folHlink='folHlink'/><p:sldLayoutIdLst><p:sldLayoutId id='2147483649' r:id='rId1'/></p:sldLayoutIdLst></p:sldMaster>");
     put("ppt/slideMasters/_rels/slideMaster1.xml.rels",Links("slideLayout","../slideLayouts/slideLayout1.xml","theme","../theme/theme1.xml"));
     part("ppt/theme/theme1.xml","theme",Theme());
    }
    put("[Content_Types].xml",types+"</Types>");
   }
   File.Move(tmp,file);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
}




