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
 readonly List<EntryRow> allEntries;
 readonly ListView list=new ListView{BorderThickness=new Thickness(0)};
 readonly TextBox search=new TextBox{MaxLength=256,Width=200,Height=26,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,8,0)};
 readonly TextBlock status=new TextBlock{Margin=new Thickness(12,6,12,6),FontSize=12};

 public ArchiveDesk(string file):this(file,Prepare(file)){}
 internal ArchiveDesk(string file,List<EntryRow> rows){
  archivePath=Path.GetFullPath(file);
  allEntries=rows;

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
 internal static List<EntryRow> Prepare(string archivePath){
  var allEntries=new List<EntryRow>();
  using(var z=ZipFile.OpenRead(archivePath)){
   if(z.Entries.Count>50000)throw new IOException("Archive exceeds 50,000-entry preview limit.");
   foreach(var e in z.Entries.OrderBy(x=>x.FullName,StringComparer.OrdinalIgnoreCase)){
    FileSafety.CheckName(e.FullName.Length>1024?"":Path.GetFileName(e.FullName.TrimEnd('/')));
    bool folder=e.FullName.EndsWith("/")&&e.Length==0;
    string ratio=folder||e.Length==0?"—":Math.Max(0,(int)Math.Round(100.0*(1.0-(double)e.CompressedLength/e.Length)))+"%";
    allEntries.Add(new EntryRow{
     Name=e.FullName,FullPath=e.FullName,Size=e.Length,IsFolder=folder,
     SizeText=folder?"Folder":FormatBytes(e.Length),RatioText=ratio
    });
   }
  }
  return allEntries;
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
   int skipped=0;
   try{
    int extracted=ExtractSafe(archivePath,pick.SelectedPath,paths,target=>{
     var choice=AskConflict(target);
     if(choice==Conflict.Skip)skipped++;
     return choice;
    });
    status.Text=extracted+" extracted, "+skipped+" skipped  ·  "+pick.SelectedPath;
   }catch(OperationCanceledException){status.Text="Cancelled. Files already extracted were kept.";}
  }
 }
 internal enum Conflict { KeepBoth, Skip, Replace, Cancel }
 Conflict AskConflict(string path){
  var owner=Window.GetWindow(this);
  var panel=new StackPanel{Margin=new Thickness(18)};
  var dialog=new Window{Title="File already exists",Owner=owner,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   SizeToContent=SizeToContent.Height,Width=454,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
   Content=panel,Background=owner.Background,Foreground=owner.Foreground,Resources=owner.Resources};
  panel.Children.Add(new TextBlock{Text="A file with this name already exists.",FontWeight=FontWeights.SemiBold,FontSize=15});
  panel.Children.Add(new TextBlock{Text=path,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,16)});
  var row=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
  panel.Children.Add(row);
  var answer=Conflict.Cancel;
  Func<string,Conflict,Button> add=(label,choice)=>MakeBtn(row,label,()=>{answer=choice;dialog.Close();},label);
  add("Keep both",Conflict.KeepBoth).IsDefault=true;
  add("Skip",Conflict.Skip);
  add("Replace",Conflict.Replace);
  add("Cancel",Conflict.Cancel).IsCancel=true;
  dialog.ShowDialog();
  return answer;
 }
 static void CheckFolders(string root,string folder){
  var directory=new DirectoryInfo(folder);
  while(directory!=null && directory.FullName.Length>=root.Length){
   if(directory.Exists && (directory.Attributes&FileAttributes.ReparsePoint)!=0)
    throw new IOException("Choose a regular folder for extraction.");
   directory=directory.Parent;
  }
 }
 public static int ExtractSafe(string zipPath,string destination,IEnumerable<string> selected,Func<string,Conflict> conflict=null){
  var root=Path.GetFullPath(destination);
  string prefix=root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
  var filter=selected==null?null:new HashSet<string>(selected,StringComparer.Ordinal);
  int count=0;
  long remaining=2L*1024*1024*1024;
  var plan=new List<Tuple<ZipArchiveEntry,string,bool>>();
  var reserved=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  using(var z=ZipFile.OpenRead(zipPath)){
   if(z.Entries.Count>50000)throw new IOException("Archive exceeds the 50,000 entry limit.");
   var buffer=new byte[81920];
   foreach(var entry in z.Entries){
    if(entry.FullName.EndsWith("/")&&entry.Length==0)continue;
    if(filter!=null&&!filter.Contains(entry.FullName))continue;
    var relative=entry.FullName.Replace('/','\\');
    if(Path.IsPathRooted(relative)||relative.Contains(":")||relative.Split('\\').Any(part=>part==".."||part.EndsWith(".")||part.EndsWith(" ")))
     throw new IOException("Invalid archive entry name.");
    foreach(string part in relative.Split('\\'))FileSafety.ArchivePart(part);
    string target=Path.GetFullPath(Path.Combine(root,relative));
    if(!target.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new IOException("Invalid archive path.");
    string folder=Path.GetDirectoryName(target);
    CheckFolders(root,folder);
    bool replace=false;
    if(File.Exists(target)){
     var choice=conflict==null?Conflict.Skip:conflict(target);
     if(choice==Conflict.Skip)continue;
     if(choice==Conflict.Cancel)throw new OperationCanceledException();
     if(choice==Conflict.KeepBoth){
      string stem=Path.GetFileNameWithoutExtension(target),ext=Path.GetExtension(target);
      int index=1;
      do{target=Path.Combine(folder,stem+" ("+(index++)+")"+ext);}while(File.Exists(target)||Directory.Exists(target)||reserved.Contains(target));
     }else{
      if(string.Equals(target,Path.GetFullPath(zipPath),StringComparison.OrdinalIgnoreCase)||
         (File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)
       throw new IOException("Cannot replace the open archive or a link.");
      replace=true;
     }
    }
    if(entry.Length>remaining)throw new IOException("Extraction exceeds the 2 GB limit.");
    remaining-=entry.Length;
    if(!reserved.Add(target)||Directory.Exists(target))throw new IOException("Conflicting archive paths.");
    plan.Add(Tuple.Create(entry,target,replace));
   }
   // Resolve every conflict before writing and fully read all entries before replacing any file.
   var staged=new List<string>();
   var backups=new List<string>();
   try{
    foreach(var item in plan){
     var entry=item.Item1;
     string folder=Path.GetDirectoryName(item.Item2);
     CheckFolders(root,folder);
     Directory.CreateDirectory(folder);
     CheckFolders(root,folder);
     string temp=Path.Combine(folder,".diskbound-"+Guid.NewGuid().ToString("N")+".tmp");
     using(var input=entry.Open())
     using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      staged.Add(temp);
      int read;
      while((read=input.Read(buffer,0,buffer.Length))>0){
       if(output.Length+read>entry.Length)throw new IOException("Extraction exceeds the 2 GB limit.");
       output.Write(buffer,0,read);
      }
      if(output.Length!=entry.Length)throw new IOException("Incomplete archive entry.");
     }
    }
    foreach(var item in plan){
     string target=item.Item2,temp=staged[count];
     CheckFolders(root,Path.GetDirectoryName(target));
     string backup=item.Item3?temp+".bak":null;
     backups.Add(backup);
     if(item.Item3){
      if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("Cannot replace a link.");
      File.Replace(temp,target,backup);
     }else File.Move(temp,target);
     count++;
    }
   }catch{
    for(int i=count-1;i>=0;i--){
     var target=plan[i].Item2;
     try{
      CheckFolders(root,Path.GetDirectoryName(target));
      if(backups[i]!=null)File.Replace(backups[i],target,null);
      else File.Move(target,staged[i]);
     }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    throw;
   }finally{
    // If recovery failed, leave the backup next to the target.
    foreach(var path in staged)CleanupTemp(root,path);
    if(count==plan.Count)foreach(var path in backups)if(path!=null)CleanupTemp(root,path);
   }
  }
  return count;
 }
 static void CleanupTemp(string root,string path){
  try{CheckFolders(root,Path.GetDirectoryName(path));File.Delete(path);}
  catch(IOException){}catch(UnauthorizedAccessException){}
 }
 public static void CreateArchive(string destZip,IEnumerable<string> files){
  string tmp=destZip+"."+Guid.NewGuid().ToString("N")+".tmp";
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
