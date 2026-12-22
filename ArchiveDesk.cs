using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

// Local ZIP and CBZ archive browser/extractor with Zip Slip path-traversal protection.
sealed class ArchiveDesk : UserControl {
 public const string Extensions="*.zip;*.cbz";
 public static bool Supports(string path){
  string ext=Path.GetExtension(path??"").ToLowerInvariant();
  return ext==".zip"||ext==".cbz";
 }
 public sealed class EntryRow {
  public string Name {get;set;}
  public string FullPath {get;set;}
  public string SizeText {get;set;}
  public string RatioText {get;set;}
  public long Size {get;set;}
  public bool IsFolder {get;set;}
 }
 readonly string archivePath;
 readonly List<EntryRow> allEntries=new List<EntryRow>();
 readonly ListView list=new ListView{BorderThickness=new Thickness(0)};
 readonly TextBox search=new TextBox{Width=200,Height=26,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,8,0)};
 readonly TextBlock status=new TextBlock{Margin=new Thickness(12,6,12,6),FontSize=12};

 public ArchiveDesk(string file){
  archivePath=Path.GetFullPath(file);
  LoadEntries();

  SetResourceReference(BackgroundProperty,"Surface");
  SetResourceReference(ForegroundProperty,"Ink");
  var root=new DockPanel{Margin=new Thickness(8,3,8,6)};
  Content=root;

  var toolbar=new Border{CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,0,6),Padding=new Thickness(6,3,6,3)};
  toolbar.SetResourceReference(BackgroundProperty,"Bar");
  var bar=new WrapPanel();toolbar.Child=bar;
  DockPanel.SetDock(toolbar,Dock.Top);root.Children.Add(toolbar);

  MakeBtn(bar,"Extract selected…",()=>Extract(SelectedPaths()),"Extract selected entries safely");
  MakeBtn(bar,"Extract all…",()=>Extract(allEntries.Where(e=>!e.IsFolder).Select(e=>e.FullPath).ToList()),"Extract the entire archive into a folder");
  bar.Children.Add(new TextBlock{Text="Filter",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)});
  search.ToolTip="Filter archive entries by name";
  search.TextChanged+=(s,e)=>ApplyFilter();
  bar.Children.Add(search);

  DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);

  var grid=new GridView();
  grid.Columns.Add(new GridViewColumn{Header="Name",Width=480,DisplayMemberBinding=new System.Windows.Data.Binding("Name")});
  grid.Columns.Add(new GridViewColumn{Header="Size",Width=110,DisplayMemberBinding=new System.Windows.Data.Binding("SizeText")});
  grid.Columns.Add(new GridViewColumn{Header="Saved",Width=80,DisplayMemberBinding=new System.Windows.Data.Binding("RatioText")});
  list.View=grid;
  list.SelectionMode=SelectionMode.Extended;
  list.SetResourceReference(BackgroundProperty,"Bar");
  list.SetResourceReference(ForegroundProperty,"Ink");

  var frame=new Border{CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),Child=list};
  frame.SetResourceReference(BorderBrushProperty,"Hover");
  root.Children.Add(frame);
  ApplyFilter();
 }
 Button MakeBtn(Panel parent,string text,Action action,string tip){
  var b=new Button{Content=text,ToolTip=tip,MinHeight=28,Padding=new Thickness(10,3,10,3),Margin=new Thickness(2)};
  b.Click+=(s,e)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};
  parent.Children.Add(b);return b;
 }
 void LoadEntries(){
  allEntries.Clear();
  using(var z=ZipFile.OpenRead(archivePath)){
   if(z.Entries.Count>50000)throw new IOException("Archive exceeds 50,000-entry preview limit.");
   foreach(var e in z.Entries.OrderBy(x=>x.FullName,StringComparer.OrdinalIgnoreCase)){
    bool folder=e.FullName.EndsWith("/")&&e.Length==0;
    string ratio=folder||e.Length==0?"—":Math.Max(0,(int)Math.Round(100.0*(1.0-(double)e.CompressedLength/e.Length)))+"%";
    allEntries.Add(new EntryRow{
     Name=e.FullName,FullPath=e.FullName,Size=e.Length,IsFolder=folder,
     SizeText=folder?"Folder":FormatBytes(e.Length),RatioText=ratio
    });
   }
  }
 }
 void ApplyFilter(){
  string q=search.Text.Trim();
  var items=q.Length==0?allEntries:allEntries.Where(e=>e.FullPath.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();
  list.ItemsSource=items;
  long total=items.Sum(e=>e.Size);
  status.Text=items.Count+" entries  •  "+FormatBytes(total)+" uncompressed  •  "+Path.GetExtension(archivePath).TrimStart('.').ToUpperInvariant()+" archive";
 }
 List<string> SelectedPaths(){
  return list.SelectedItems.Cast<EntryRow>().Where(e=>!e.IsFolder).Select(e=>e.FullPath).ToList();
 }
 void Extract(List<string> paths){
  if(paths.Count==0){status.Text="Select at least one file to extract.";return;}
  using(var pick=new System.Windows.Forms.FolderBrowserDialog{Description="Extract files to",SelectedPath=Path.GetDirectoryName(archivePath)}){
   if(pick.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
   int extracted=ExtractSafe(archivePath,pick.SelectedPath,paths);
   status.Text="Extracted "+extracted+" file"+(extracted==1?"":"s")+" to "+pick.SelectedPath;
  }
 }
 public static int ExtractSafe(string zipPath,string destination,IEnumerable<string> selected){
  string destRoot=Path.GetFullPath(destination);
  if(!destRoot.EndsWith(Path.DirectorySeparatorChar.ToString()))destRoot+=Path.DirectorySeparatorChar;
  Directory.CreateDirectory(destRoot);
  var filter=selected==null?null:new HashSet<string>(selected,StringComparer.Ordinal);
  int count=0;long totalBytes=0;
  using(var z=ZipFile.OpenRead(zipPath)){
   foreach(var entry in z.Entries){
    if(entry.FullName.EndsWith("/")&&entry.Length==0)continue;
    if(filter!=null&&!filter.Contains(entry.FullName))continue;
    string target=Path.GetFullPath(Path.Combine(destRoot,entry.FullName.Replace('/',Path.DirectorySeparatorChar)));
    if(!target.StartsWith(destRoot,StringComparison.OrdinalIgnoreCase))
     throw new IOException("Blocked unsafe path in archive: "+entry.FullName);
    totalBytes+=entry.Length;
    if(totalBytes>2L*1024*1024*1024)throw new IOException("Extraction stopped: exceeds 2 GB safety limit.");
    Directory.CreateDirectory(Path.GetDirectoryName(target));
    entry.ExtractToFile(target,true);
    count++;
   }
  }
  return count;
 }
 public static void CreateArchive(string destZip,IEnumerable<string> files){
  string tmp=destZip+".diskbound.tmp";
  try{
   using(var z=ZipFile.Open(tmp,ZipArchiveMode.Create)){
    var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(string f in files){
     string baseName=Path.GetFileName(f),name=baseName;int i=1;
     while(!used.Add(name))name=Path.GetFileNameWithoutExtension(baseName)+" ("+(i++)+")"+Path.GetExtension(baseName);
     z.CreateEntryFromFile(f,name,CompressionLevel.Optimal);
    }
   }
   if(File.Exists(destZip))File.Replace(tmp,destZip,null);else File.Move(tmp,destZip);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static string FormatBytes(long b){
  if(b<1024)return b+" B";
  if(b<1048576)return (b/1024.0).ToString("0.0")+" KB";
  if(b<1073741824)return (b/1048576.0).ToString("0.0")+" MB";
  return (b/1073741824.0).ToString("0.00")+" GB";
 }
}
