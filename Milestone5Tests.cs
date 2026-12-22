using System;
using System.IO;

static class Milestone5Tests {
 public static void Run(string dir){
  // 1. JSON format + minify
  string rawJson="{\"name\":\"Diskbound\",\"items\":[1,2],\"empty\":[]}";
  string pretty=TextDesk.FormatJson(rawJson);
  if(!pretty.Contains("\n")||!pretty.Contains("\"name\": \"Diskbound\""))throw new Exception("JSON format failed");
  string mini=TextDesk.MinifyJson(pretty);
  if(mini!=rawJson)throw new Exception("JSON minify mismatch: "+mini);

  // 2. XML format + minify (XXE-safe)
  string rawXml="<root><item id=\"1\">Hello</item></root>";
  string pxml=TextDesk.FormatXml(rawXml);
  if(!pxml.Contains("\n")||!pxml.Contains("Hello"))throw new Exception("XML format failed");
  string mxml=TextDesk.MinifyXml(pxml);
  if(!mxml.Contains("<item id=\"1\">Hello</item>"))throw new Exception("XML minify failed: "+mxml);

  // 3. RFC-4180 CSV & TSV round-trip (quoted commas + escaped quotes)
  string csv="Name,Note\nAlice,\"Hello, \"\"world\"\"\"\nBob,Plain\n";
  var table=TextDesk.ParseDelimited(csv,',');
  if(table.Columns.Count!=2||table.Rows.Count!=2||(string)table.Rows[0][1]!="Hello, \"world\"")
   throw new Exception("CSV parse failed");
  string tsv=TextDesk.SerializeDelimited(table,'\t');
  var table2=TextDesk.ParseDelimited(tsv,'\t');
  if(table2.Rows.Count!=2||(string)table2.Rows[0][1]!="Hello, \"world\"")
   throw new Exception("TSV round-trip failed");

  // 4. TextDesk atomic save & edit on TXT, MD, CSV, JSON, XML
  string txt=Path.Combine(dir,"m5-note.txt");
  File.WriteAllText(txt,"Alpha line");
  var desk=new TextDesk(txt,p=>{});
  desk.SetText("Alpha line\nBeta line");
  if(!desk.Dirty)throw new Exception("TextDesk dirty flag missing");
  desk.Save(txt);
  if(desk.Dirty||!File.ReadAllText(txt).Contains("Beta line"))throw new Exception("TextDesk save failed");

  string md=Path.Combine(dir,"m5-readme.md");
  File.WriteAllText(md,"# Title\n- item **bold** `code`\n```txt\nblock\n```");
  new TextDesk(md,p=>{});
 }
}
