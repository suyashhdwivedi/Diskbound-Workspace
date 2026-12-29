using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using System.Web.Script.Serialization;

[assembly: System.Reflection.AssemblyVersion("0.1.2.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.1.2.0")]
[assembly: System.Reflection.AssemblyTitle("Diskbound")]
[assembly: System.Reflection.AssemblyProduct("Diskbound Workspace")]

partial class Studio {
 Window window;
 ListBox pages;
 Image preview;
 ScrollViewer view;
 int revision;
 double zoom=1;
 bool loading;
 Process worker;
 bool cancelled,argsTesting;
 T Find<T>(string name){return (T)window.FindName(name);}
 Button Button(string name){return Find<Button>(name);}
 Page Current {get{return active!=null && (active.InDesk||active.Text!=null||active.Archive!=null||active.Book!=null)?null:pages.SelectedItem as Page;}}
 void Status(string message){Find<TextBlock>("Status").Text=message;}
 void Bind(string name,Action action){Button(name).Click+=(s,e)=>action();}
 class Document : System.ComponentModel.INotifyPropertyChanged {
  public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
  string title;
  public string Name{get{return title;}set{title=value;if(PropertyChanged!=null)PropertyChanged(this,new System.ComponentModel.PropertyChangedEventArgs("Name"));}}
  public string SourcePath;
  public Player Video;
  public OfficeDesk Desk;
  public TextDesk Text;
  public ArchiveDesk Archive;
  public BookDesk Book;
  public bool InDesk;
  public bool Changed;
  public List<Page> Items=new List<Page>();
  public int Selected;
  public override string ToString(){return Name;}
 }
 ListBox tabs;
 Document active;
 bool switching,editing,full,light,autoFit=true;
 string tool;
 Point? anchor;
 WindowState previousState;
 const string Filter="Supported files|"+Conversion.Images+";*.pdf;"+DocumentEngine.Formats+";"+Office.Extensions+";"+TextDesk.Extensions+";"+ArchiveDesk.Extensions+";"+BookDesk.Extensions+";"+Player.Extensions;
 void Show(string name,bool visible){Find<UIElement>(name).Visibility=visible?Visibility.Visible:Visibility.Collapsed;}
 public Studio(bool testing=false){
  argsTesting=testing;Office.ExternalEnabled=!testing;
  using(var file=typeof(Studio).Assembly.GetManifestResourceStream("Studio.xaml"))window=(Window)XamlReader.Load(file);
  using(var icon=typeof(Studio).Assembly.GetManifestResourceStream("Diskbound.ico"))
   window.Icon=System.Windows.Media.Imaging.BitmapFrame.Create(icon,System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
  using(var mark=typeof(Studio).Assembly.GetManifestResourceStream("Mark.xaml"))
   Button("Home").Content=XamlReader.Load(mark);
  tabs=Find<ListBox>("Tabs");
  pages=Find<ListBox>("Pages");
  preview=Find<Image>("Preview");
  view=Find<ScrollViewer>("View");
  tabs.SelectionChanged+=(s,e)=>{if(e.OriginalSource==tabs)Switch();};
  pages.SelectionChanged+=(s,e)=>{if(e.OriginalSource==pages&&!switching)Display();};
  Bind("OfficePdf",PreviewLayout);
  Bind("OfficeTools",()=>{active.InDesk=!active.InDesk;Display();if(active.InDesk)Reveal(active.Desk);});
  Bind("Add",Choose);Bind("Browse",Choose);Bind("Append",()=>Pick(true));
  Bind("Up",()=>Move(-1));Bind("Down",()=>Move(1));Bind("Remove",()=>Move(0));
  Bind("Edit",()=>{editing=!editing;tool=null;Layout();if(editing)Reveal(Find<WrapPanel>("Tools"));});
  Bind("Rotate",()=>{
   if(Current.HasEdits)Current.Edits.Add(new Edit{Kind="Rotate"});
   else Current.Turns=(Current.Turns+1)%4;
   Display();
  });
  Bind("Undo",()=>{
   if(Current.Edits.Count>0)Current.Edits.RemoveAt(Current.Edits.Count-1);
   else if(Current.Turns>0)Current.Turns--;
   Display();
  });
  Bind("Pen",()=>SelectTool("Pen"));
  Bind("Reset",()=>{Current.Turns=0;Current.Edits.Clear();Display();});
  Bind("Adjust",()=>Menu("Adjust",new Dictionary<string,Action>{
   {"Flip vertically",()=>Apply(new Edit{Kind="Vertical"})},{"Brighten",()=>Adjust("Bright")},{"Darken",()=>Adjust("Dark")},{"Increase contrast",()=>Adjust("Contrast")},{"Boost saturation",()=>Adjust("Color")},{"Sharpen",()=>Adjust("Sharp")},{"Blur",()=>Adjust("Blur")},{"Resize to 50%",()=>Adjust("Half")}}));
  Bind("Animate",ToggleAnimation);
  Bind("Flip",()=>Apply(new Edit{Kind="Mirror"}));
  Bind("Gray",()=>Apply(new Edit{Kind="Grayscale"}));
  Bind("Crop",()=>SelectTool("Crop"));Bind("Mark",()=>SelectTool("Highlight"));Bind("Stamp",()=>SelectTool("Text"));
  LoadPreferences();ConfigureShell();
  Button("Add").PreviewMouseRightButtonUp+=(s,e)=>{e.Handled=true;NewMenu();};
  Button("NewDocument").Click+=(s,e)=>CreateFile("docx");
  Button("NewWorkbook").Click+=(s,e)=>CreateFile("xlsx");
  Button("NewPresentation").Click+=(s,e)=>CreateFile("pptx");
  Bind("AllTools",AllTools);Bind("ConvertHome",ShowConverter);Bind("ConvertFile",ShowConverter);
  Bind("Settings",Settings);
  Bind("Compress",Compress);
  tabs.AddHandler(System.Windows.Controls.Button.ClickEvent,new RoutedEventHandler((s,e)=>{
   var button=e.OriginalSource as Button;
   if(button!=null && Equals(button.Tag,"CloseDocument")){
    e.Handled=true;
    CloseDocument(button.DataContext as Document);
   }
  }));
  Bind("Theme",ToggleTheme);
  Bind("Previous",()=>Navigate(-1));
  Bind("Next",()=>Navigate(1));
  Bind("Sidebar",()=>Sidebar(!sidebarVisible));
  Bind("HideRail",()=>Sidebar(false));
  Bind("Scan",InspectText);
  Find<TextBox>("Query").KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;ReadText(true);}};
  Bind("Print",PrintPage);
  Bind("CopyText",()=>ReadText(false));Bind("FindNext",()=>ReadText(true));
  Bind("Full",Full);Bind("ExitFull",Full);
  Bind("Fit",()=>{autoFit=true;Resize();});
  Bind("Actual",()=>SetZoom(1));Bind("Zoom",()=>SetZoom(zoom*1.25));Bind("Minus",()=>SetZoom(zoom/1.25));
  Find<Slider>("Scale").ValueChanged+=(s,e)=>{if(Math.Abs(e.NewValue-zoom*100)>.01)SetZoom(e.NewValue/100);};
  Bind("Save",()=>Menu("Save",new Dictionary<string,Action>{
   {"Searchable PDF (OCR)",()=>Save("ocr")},{"All pages to PDF",()=>Save("pdf")},{"Extract current page to PDF",()=>Save("pdf",true)},
   {"WebP image",()=>Save("webp")},{"AVIF image",()=>Save("avif")},{"PNG image",()=>Save("png")},{"JPEG image",()=>Save("jpg")},{"Bitmap",()=>Save("bmp")},{"TIFF image",()=>Save("tif")}}));
  Bind("More",()=>Menu("More",new Dictionary<string,Action>{
   {"Combine all tabs into PDF",()=>Save("pdf",false,true)},{"Export text (.txt)",SaveText},{"Add pages from files",()=>Pick(true)},{"Duplicate page",Duplicate},{"Copy image",CopyImage},
   {"Show in File Explorer",()=>Process.Start("explorer.exe","/select,\""+Current.FileName+"\"")},{"Close tab",CloseTab}}));
  Bind("Cancel",()=>{if(worker!=null && !worker.HasExited){cancelled=true;worker.Kill();}});
  window.Loaded+=(s,e)=>WarmPreview();
  window.Closed+=(s,e)=>{EndPreviews();foreach(Document doc in tabs.Items){if(doc.Video!=null)doc.Video.Dispose();if(doc.Desk!=null)doc.Desk.ClearDraft();}LocalRender.Close();};
  window.Closing+=(s,e)=>{if(worker!=null){e.Cancel=true;Status("Finish or cancel the export before closing.");return;}
   if(argsTesting)return;
   if(tabs.Items.Cast<Document>().Any(d=>(d.Desk!=null && d.Desk.Dirty) || d.Changed || d.Items.Any(p=>p.HasEdits||p.Turns!=0)))e.Cancel=MessageBox.Show(window,"Close the workspace and discard working edits? Exported copies will be kept.","Diskbound",MessageBoxButton.OKCancel)!=MessageBoxResult.OK;};
  window.Drop+=(s,e)=>{var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null)Add(paths);};
  window.PreviewKeyDown+=(s,e)=>{
   if(active!=null&&active.InDesk&&e.Key==Key.S&&(Keyboard.Modifiers==ModifierKeys.Control||Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift))){
    e.Handled=true;if(!e.IsRepeat)active.Desk.RequestSave(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));return;
   }
   if(e.Key==Key.C&&Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&(active==null||!active.InDesk)){
    e.Handled=true;if(!e.IsRepeat)ShowConverter();return;
   }
   if(e.Key==Key.F11 || (full && e.Key==Key.Escape)){if(!e.IsRepeat)Full();e.Handled=true;return;}
   if(active!=null && active.Video!=null && e.Key==Key.Space){if(!e.IsRepeat)active.Video.TogglePlayback();e.Handled=true;return;}
   if(Current!=null && (e.Key==Key.PageDown || e.Key==Key.PageUp) && !(Keyboard.FocusedElement is TextBox)){
    Navigate(e.Key==Key.PageDown?1:-1);e.Handled=true;return;
   }
   if(e.Key==Key.F4 && Current!=null){e.Handled=true;Sidebar(!sidebarVisible);return;}
   if(e.Key==Key.Escape && sidebarVisible && !full && tool==null){e.Handled=true;Sidebar(false);return;}
   if(active!=null && active.Video!=null && Keyboard.Modifiers==ModifierKeys.None && active.Video.IsKeyboardFocusWithin)return;
   
   if(e.Key==Key.Escape){tool=null;anchor=null;Find<System.Windows.Shapes.Polyline>("Stroke").Points.Clear();Show("Outline",false);}
   if(Keyboard.Modifiers!=ModifierKeys.Control)return;
   if(e.Key==Key.N){if(full)Full();e.Handled=true;if(!e.IsRepeat)NewMenu();return;}
   if(e.Key==Key.O)Choose();
   if(e.Key==Key.W){CloseTab();return;}
   if(Current==null)return;
   if(e.Key==Key.P)PrintPage();
   if(e.Key==Key.F){e.Handled=true;Sidebar(true,true);}
  };
  view.SizeChanged+=(s,e)=>Resize();
  view.PreviewMouseWheel+=(s,e)=>{if(Keyboard.Modifiers==ModifierKeys.Control){SetZoom(zoom*(e.Delta>0?1.12:1/1.12));e.Handled=true;}};
  var canvas=Find<Canvas>("Canvas");
  var stroke=Find<System.Windows.Shapes.Polyline>("Stroke");
  canvas.MouseLeftButtonDown+=(s,e)=>{
   if(tool==null || Current==null)return;
   anchor=e.GetPosition(canvas);
   stroke.Points.Clear();
   if(tool=="Pen")stroke.Points.Add(anchor.Value);
   canvas.CaptureMouse();
  };
  canvas.MouseMove+=(s,e)=>{
   if(!anchor.HasValue || tool=="Text")return;
   var box=new Rect(anchor.Value,e.GetPosition(canvas));
   if(tool=="Pen"){stroke.Points.Add(e.GetPosition(canvas));return;}
   var border=Find<Border>("Outline");
   Canvas.SetLeft(border,box.X);Canvas.SetTop(border,box.Y);
   border.Width=box.Width;border.Height=box.Height;Show("Outline",true);
  };
  canvas.MouseLeftButtonUp+=(s,e)=>{
   canvas.ReleaseMouseCapture();Show("Outline",false);
   if(!anchor.HasValue || tool==null)return;
   var box=new Rect(anchor.Value,e.GetPosition(canvas));
   anchor=null;
   if(tool=="Pen"){
    if(stroke.Points.Count>1)Apply(new Edit{Kind="Pen",Stroke=stroke.Points.SelectMany(pt=>new[]{pt.X/canvas.ActualWidth,pt.Y/canvas.ActualHeight}).ToArray()});
    stroke.Points.Clear();return;
   }
   box.Intersect(new Rect(0,0,canvas.ActualWidth,canvas.ActualHeight));
   if(box.IsEmpty || (tool!="Text" && (box.Width<3||box.Height<3)))return;
   Apply(new Edit{Kind=tool,Text=Find<TextBox>("Note").Text,X=box.X/canvas.ActualWidth,Y=box.Y/canvas.ActualHeight,W=box.Width/canvas.ActualWidth,H=box.Height/canvas.ActualHeight});
  };
  Display();
 }
 void SelectTool(string kind){
  if(kind=="Text" && string.IsNullOrWhiteSpace(Find<TextBox>("Note").Text)){Status("Enter text in the box first.");return;}
  tool=kind;
  if(kind=="Pen"){Status("Drag to draw a freehand mark or signature.");return;}
  Status(kind=="Text"?"Click the page to place text.":"Drag a rectangle on the page to "+kind.ToLower()+".");
 }
 void Apply(Edit edit){Current.Edits.Add(edit);Display();}
 void Menu(string id,Dictionary<string,Action> actions){
  var menu=new ContextMenu{Resources=window.Resources,PlacementTarget=Button(id),Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
  foreach(var pair in actions){
   Action run=pair.Value;
   var item=new MenuItem{Header=pair.Key,Padding=new Thickness(10,6,10,6)};
   item.Click+=(s,e)=>run();menu.Items.Add(item);
  }
  menu.Opened+=(s,e)=>Reveal(menu);
  menu.IsOpen=true;
 }
 ResizeMode oldResize;
 void Full(){
  if(!full){previousState=window.WindowState;oldResize=window.ResizeMode;}
  full=!full;
  window.WindowState=WindowState.Normal;
  window.ResizeMode=full?ResizeMode.NoResize:oldResize;
  if(active!=null && active.Video!=null){
   active.Video.Cinema(full);
  }
  Layout();
  System.Windows.Shell.WindowChrome.SetWindowChrome(window,full?null:chrome);
  window.WindowState=full?WindowState.Maximized:previousState;
 }
 void Choose(){Pick(false);}
 void Pick(bool append){
  if(loading)return;
  var dialog=new OpenFileDialog{Multiselect=true,Filter=Filter};
  if(dialog.ShowDialog(window)==true)Add(dialog.FileNames,append);
 }
 async void Add(string[] paths,bool append=false){
  if(loading)return;
  loading=true;
  var target=append?active:null;
  try{
   foreach(var candidate in paths)FileSafety.Local(candidate);
   var media=paths.Where(Player.Supports).Select(Path.GetFullPath).ToArray();
   if(media.Length>0){
    if(append)throw new IOException("Open videos separately using Open.");
    var player=new Player(window,media,Full);player.Testing=argsTesting;player.Motion=()=>animated && SystemParameters.ClientAreaAnimation;
    foreach(var mediaPath in media.Reverse())Remember(mediaPath);
    var movie=new Document{SourcePath=media[0],Name=Path.GetFileName(media[0]),Video=player};
    player.TrackChanged=path=>{
     movie.Name=path==null?"Queue":Path.GetFileName(path);
     movie.SourcePath=path;
     if(active==movie)Find<TextBlock>("Title").Text=movie.Name;
    };
    tabs.Items.Add(movie);tabs.SelectedItem=movie;
    Find<Grid>("Workspaces").Children.Add(player);
    player.Focus();
   }
   paths=paths.Where(p=>!Player.Supports(p)).ToArray();
   foreach(var raw in paths){
    var path=Path.GetFullPath(raw);
    string ext=Path.GetExtension(path).ToLowerInvariant();
    if(!File.Exists(path)||ext.Length<2||!Filter.Split('|')[1].Split(';').Contains("*"+ext))throw new IOException("Unsupported or missing file: "+Path.GetFileName(path));
    var doc=target??new Document{Name=Path.GetFileName(path)};
    int first=doc.Items.Count;
    if(ArchiveDesk.Supports(path)&&target==null){
     var arch=new ArchiveDesk(path,await Task.Run(()=>ArchiveDesk.Prepare(path)));
     doc.Archive=arch;doc.SourcePath=path;Remember(path);
     Find<Grid>("Workspaces").Children.Add(arch);
     tabs.Items.Add(doc);
     if(raw==paths.Last()){tabs.SelectedItem=doc;tabs.ScrollIntoView(doc);}
     continue;
    }
    if(BookDesk.Supports(path)&&target==null){
     var book=new BookDesk(await Task.Run(()=>BookDesk.Prepare(path)));
     doc.Book=book;doc.SourcePath=path;Remember(path);
     Find<Grid>("Workspaces").Children.Add(book);
     tabs.Items.Add(doc);
     if(raw==paths.Last()){tabs.SelectedItem=doc;tabs.ScrollIntoView(doc);}
     continue;
    }
    if(TextDesk.Supports(path)&&target==null){
     var editor=new TextDesk(path,p=>{doc.SourcePath=p;doc.Name=Path.GetFileName(p);Remember(p);if(active==doc)Layout();},await Task.Run(()=>TextDesk.Prepare(path)));
     editor.InUse=p=>tabs.Items.Cast<Document>().Any(t=>t!=doc&&string.Equals(t.SourcePath,p,StringComparison.OrdinalIgnoreCase));
     doc.Text=editor;doc.SourcePath=path;Remember(path);
     Find<Grid>("Workspaces").Children.Add(editor);
     tabs.Items.Add(doc);
     if(raw==paths.Last()){tabs.SelectedItem=doc;tabs.ScrollIntoView(doc);}
     continue;
    }
    if(Office.Supports(path)){
     if(target!=null)doc.Items.AddRange(await Task.Run(()=>Office.Open(path)));
     else{
      var prepared=await Task.Run(()=>OfficeDesk.Prepare(path));
      doc.Items.AddRange(prepared.Pages);
      doc.Desk=new OfficeDesk(path,p=>SavedOffice(doc,p),prepared);
      doc.Desk.InUse=p=>tabs.Items.Cast<Document>().Any(t=>t!=doc&&string.Equals(t.SourcePath,p,StringComparison.OrdinalIgnoreCase));
      Find<Grid>("Workspaces").Children.Add(doc.Desk);
      doc.InDesk=true;
     }
    }else if(DocumentEngine.Supports(ext)){
     var rendered=await Task.Run(()=>DocumentEngine.Layout(path));
     int count=await Task.Run(()=>Pdf.Count(rendered));
     for(int i=0;i<count;i++)doc.Items.Add(new Page{FileName=rendered,Index=i});
    }else if(ext==".pdf"){
     var pdf=await Task.Run(()=>Pdf.Count(path));
     for(int i=0;i<pdf;i++)doc.Items.Add(new Page{FileName=path,Index=i});
    }else if(ext==".tif"||ext==".tiff"){
     int frames=await Task.Run(()=>Modern.TiffCount(path));
     for(int f=0;f<frames;f++)doc.Items.Add(new Page{FileName=path,Index=-1,Frame=f,Section="Frame "+(f+1)});
    }else doc.Items.Add(new Page{FileName=path,Index=-1});
    if(doc.Items.Count==0)throw new IOException("The PDF has no pages.");
    if(target==null){doc.SourcePath=path;Remember(path);tabs.Items.Add(doc);if(raw==paths.Last()){tabs.SelectedItem=doc;tabs.ScrollIntoView(doc);}}
    else{sidebarVisible=true;target.Changed=true;RefreshPages(first);}
   }
  }catch(Exception ex){Status(ex.Message);if(Current==null&&!argsTesting)MessageBox.Show(window,ex.Message,"Could not open file",MessageBoxButton.OK,MessageBoxImage.Information);}
  finally{loading=false;if(active==null && tabs.Items.Count>0)tabs.SelectedIndex=0;}
 }
 void SavedOffice(Document doc,string path){
  doc.SourcePath=path;doc.Name=Path.GetFileName(path);Remember(path);
  if(!doc.Changed&&!doc.Items.Any(x=>x.HasEdits||x.Turns!=0)){
   doc.Items=Office.Open(path);doc.Selected=Math.Min(doc.Items.Count-1,doc.Selected);
   if(active==doc){switching=true;pages.ItemsSource=doc.Items;pages.SelectedIndex=doc.Selected;switching=false;}
  }
  if(active==doc)Layout();
 }
 void Switch(){
  if(full)Full();
  switching=true;
  if(active!=null && active.Desk!=null)active.Desk.Visibility=Visibility.Collapsed;
  if(active!=null && active.Text!=null)active.Text.Visibility=Visibility.Collapsed;
  if(active!=null && active.Archive!=null)active.Archive.Visibility=Visibility.Collapsed;
  if(active!=null && active.Book!=null)active.Book.Visibility=Visibility.Collapsed;
  if(active!=null && active.Video!=null){active.Video.Suspend();active.Video.Visibility=Visibility.Collapsed;}
  if(active!=null)active.Selected=Math.Max(0,pages.SelectedIndex);
  active=tabs.SelectedItem as Document;
  if(active!=null && active.Video!=null){active.Video.Visibility=Visibility.Visible;active.Video.Focus();}
  if(active!=null && active.Text!=null){active.Text.Visibility=Visibility.Visible;}
  if(active!=null && active.Archive!=null){active.Archive.Visibility=Visibility.Visible;}
  if(active!=null && active.Book!=null){active.Book.Visibility=Visibility.Visible;}
  pages.ItemsSource=active==null?null:active.Items;
  if(active!=null)pages.SelectedIndex=active.Selected;
  Find<TextBox>("Note").Clear();Find<TextBox>("Query").Clear();
  switching=false;editing=Current!=null && Current.Index>=0;Display();
  SurfaceFade.Show(Find<TextBlock>("Title"),animated,.75,150);
  var selectedTab=active==null?null:tabs.ItemContainerGenerator.ContainerFromItem(active) as ListBoxItem;
  if(selectedTab!=null)SurfaceFade.Show(selectedTab,animated,.78,140);
  if(active==null){DisplayHistory();Reveal(Find<ScrollViewer>("Empty"));}
  else if(active.Desk!=null)Reveal(active.Desk);
  else if(active.Text!=null)Reveal(active.Text);
  else if(active.Archive!=null)Reveal(active.Archive);
  else if(active.Book!=null)Reveal(active.Book);
 }
 void CloseTab(){CloseDocument(active);}
 void CloseDocument(Document target){
  if(target==null || loading)return;
  if(target.Items.Any(p=>p.HasEdits||p.Turns!=0)||target.Changed || (target.Desk!=null && target.Desk.Dirty) || (target.Text!=null && target.Text.Dirty)){
   if(MessageBox.Show(window,"Discard the working copy of "+target.Name+"?","Diskbound",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
  }
  int i=tabs.Items.IndexOf(target);
  if(i<0)return;
  bool selected=target==active;
  if(target.Desk!=null)target.Desk.ClearDraft();
  foreach(var item in target.Items)Forget(item);
  if(selected&&tabs.Items.Count>1)tabs.SelectedIndex=i+1<tabs.Items.Count?i+1:i-1;
  tabs.Items.RemoveAt(i);
  if(target.Desk!=null)Find<Grid>("Workspaces").Children.Remove(target.Desk);
  if(target.Text!=null)Find<Grid>("Workspaces").Children.Remove(target.Text);
  if(target.Book!=null)Find<Grid>("Workspaces").Children.Remove(target.Book);
  if(target.Archive!=null)Find<Grid>("Workspaces").Children.Remove(target.Archive);
  if(target.Video!=null){target.Video.Dispose();Find<Grid>("Workspaces").Children.Remove(target.Video);}

 }
 void Duplicate(){
  sidebarVisible=true;
  var p=Current;
  active.Changed=true;
  active.Items.Insert(pages.SelectedIndex+1,new Page{FileName=p.FileName,Index=p.Index,Frame=p.Frame,OfficeText=p.OfficeText,Section=p.Section,Turns=p.Turns,Edits=new List<Edit>(p.Edits)});
  int next=pages.SelectedIndex+1;
  RefreshPages(next);
 }
 void Move(int delta){
  if(Current==null || loading)return;
  if(active.Items.Count==1){CloseTab();return;}
  int i=pages.SelectedIndex;
  var item=Current;
  active.Changed=true;
  active.Items.RemoveAt(i);
  if(delta!=0)active.Items.Insert(i+delta,item);else Forget(item);
  RefreshPages(Math.Min(i+delta,pages.Items.Count-1));
 }
 void RefreshPages(int index){
  switching=true;
  try{pages.Items.Refresh();pages.SelectedIndex=index;pages.ScrollIntoView(Current);}
  finally{switching=false;}
  Display();
 }
 void SetZoom(double value){autoFit=false;zoom=Math.Max(.05,Math.Min(5,value));Resize();}
 void Resize(){
  var image=preview.Source as BitmapSource;
  if(image==null)return;
  if(autoFit)zoom=Math.Max(.01,Math.Min(Current!=null && Current.Index<0?1:5,Math.Min((view.ActualWidth-36)/image.PixelWidth,(view.ActualHeight-36)/image.PixelHeight)));
  var board=Find<Grid>("Board");
  double width=image.PixelWidth*zoom,height=image.PixelHeight*zoom;
  if(board.Width!=width)board.Width=width;
  if(board.Height!=height)board.Height=height;
  Find<TextBlock>("Percent").Text=Math.Round(zoom*100)+"%";
  if(zoom>=.05)Find<Slider>("Scale").Value=zoom*100;
 }
 bool sidebarVisible;
 int textRequest;
 void Navigate(int step){
  int next=pages.SelectedIndex+step;
  if(next<0 || next>=pages.Items.Count)return;
  pages.SelectedIndex=next;
  pages.ScrollIntoView(Current);
 }
 void Sidebar(bool visible,bool focus=false){
  sidebarVisible=visible;
  if(visible)Reveal(Find<DockPanel>("Rail"));
  Layout();
  if(focus){
   var field=Find<TextBox>("Query");
   field.Focus();
   field.SelectAll();
  }else if(!visible)Button("Sidebar").Focus();
 }
 async Task<string> PageText(Page page,bool forceOcr=false){
  if(!forceOcr && page.OfficeText!=null && !page.HasEdits)return page.OfficeText;
  if(!forceOcr && page.Index>=0 && !page.HasEdits){
   string native=await Task.Run(()=>Pdf.Text(page));
   if(!string.IsNullOrWhiteSpace(native))return native;
  }
  var snapshot=new JavaScriptSerializer().Deserialize<Page>(new JavaScriptSerializer().Serialize(page));
  return await Task.Run(async ()=>{
   var source=await snapshot.Render(2000);
   return await Recognition.Read(source);
  });
 }
 async void InspectText(){
  if(Current==null)return;
  int version=revision,request=++textRequest;
  Status("Reading this page with Windows OCR…");
  try{
   string words=await PageText(Current,true);
   if(version!=revision || request!=textRequest)return;
   if(string.IsNullOrWhiteSpace(words)){Status("No text recognized on this page.");return;}
   var box=new TextBox{Text=words,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(12),FontSize=15};
   var panel=new DockPanel{Margin=new Thickness(12)};
   var copy=new Button{Content="Copy all",Padding=new Thickness(12,5,12,5),HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0)};
   DockPanel.SetDock(copy,Dock.Bottom);
   panel.Children.Add(copy);
   panel.Children.Add(box);
   var dialog=new Window{Owner=window,Title="Recognized text  ·  Diskbound",Width=510,Height=320,MinWidth=300,MinHeight=180,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel,Background=window.Background};
   dialog.Resources=window.Resources;
   copy.Click+=(s,e)=>{try{Clipboard.SetText(words);copy.Content="Copied";}catch(Exception ex){Status(ex.Message);}};
   dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)dialog.Close();};
   dialog.ShowDialog();
   Status("Read with offline OCR. Check the text for errors.");
  }catch(Exception ex){Status(ex.GetBaseException().Message);}
 }
 void Layout(){
  var page=Current;

  Show("Animate",page!=null&&page.Index<0&&Conversion.Extension(page.FileName)=="gif");
  Show("Tools",editing && page!=null);
  Show("Navigation",page!=null && pages.Items.Count>1);
  Button("Previous").IsEnabled=pages.SelectedIndex>0;
  Button("Next").IsEnabled=page!=null && pages.SelectedIndex+1<pages.Items.Count;
  Find<TextBlock>("Position").Text=(pages.SelectedIndex+1)+" / "+pages.Items.Count;
  Find<Border>("RailIndicator").Opacity=sidebarVisible?1:.55;
  Show("Sidebar",page!=null);
  Show("Rail",page!=null && sidebarVisible);
  Button("Sidebar").ToolTip=sidebarVisible?"Hide sidebar (F4)":"Pages and search (F4)";
  Show("SearchBar",page!=null);
  bool cinema=full&&active!=null&&active.Video!=null;
  Show("Header",!cinema);Show("TabBar",!full);
  Show("ExitFull",full&&!cinema&&page==null);
  Icons.Apply(Button("Full"),full?"Exit full screen":"Full screen",full?"Exit full screen (Esc)":"Full screen (F11)");
  Show("Compress",page!=null && worker==null);
  bool desk=active!=null && active.Desk!=null;
  Show("OfficeTools",desk);Show("OfficePdf",desk);
  if(desk){
   active.Desk.Visibility=active.InDesk?Visibility.Visible:Visibility.Collapsed;
   Button("OfficeTools").Content=active.InDesk?"Text export":"Office editor";
  }
  bool movie=active!=null && (active.Video!=null || active.InDesk || active.Text!=null || active.Archive!=null || active.Book!=null);
  Show("AllTools",!movie);
  Show("ConvertFile",active!=null&&(active.Video!=null||(page!=null&&page.Index<0&&active.Desk==null&&active.Text==null&&active.Archive==null&&active.Book==null)));
  Show("Workspaces",movie);Show("Footer",!cinema && (page!=null || worker!=null));
  foreach(string id in new[]{"Edit","Print","More","Rotate","Save"})Show(id,page!=null);
  Show("Empty",page==null && !movie);
  Show("Board",page!=null);
  Find<TextBlock>("Title").Text=movie?active.Name:page==null?"Diskbound Workspace":Path.GetFileName(page.FileName);
  Find<TextBlock>("Count").Text="Pages   ·   "+pages.Items.Count;
  Icons.Apply(Button("Edit"),editing?"Hide tools":"Edit");
  foreach(string name in new[]{"Rotate","Print","Edit","Save","More","Fit","Actual","Zoom","Minus"})Button(name).IsEnabled=page!=null;
  Button("Up").IsEnabled=pages.SelectedIndex>0;
  Button("Down").IsEnabled=page!=null && pages.SelectedIndex<pages.Items.Count-1;
 }
 async void Display(){
  StopAnimation();
  int version=++revision;
  if(pendingPreview!=null)pendingPreview.Cancel();
  var page=Current;
  tool=null;anchor=null;Find<System.Windows.Shapes.Polyline>("Stroke").Points.Clear();Show("Outline",false);
  preview.Source=null;autoFit=true;view.ScrollToHome();
  Layout();
  if(page==null){Status("Ready   ·   Files stay on this device");return;}
  Status("Opening "+page);
  try{
   var request=new System.Threading.CancellationTokenSource();
   pendingPreview=request;
   BitmapSource bitmap;
   try{bitmap=await PreviewPage(page,request.Token);}
   finally{if(pendingPreview==request)pendingPreview=null;request.Dispose();}
   if(version!=revision)return;
   preview.Source=bitmap;Resize();
   SurfaceFade.Show(preview,animated,.64,175);
   string detail=page.OfficeText!=null?"Text preview   ·   "+page.Section:page.Index>=0?(pages.Items.Count==1?"1 page":pages.Items.Count+" pages"):bitmap.PixelWidth+" × "+bitmap.PixelHeight;
   Status(Path.GetExtension(page.FileName).TrimStart('.').ToUpperInvariant()+"     |     "+detail+"     |     "+(new FileInfo(page.FileName).Length/1024.0).ToString("N1")+" KB");
  }catch(Exception ex){if(version==revision)Status("Could not open file. "+ex.Message);}
 }
 async void ReadText(bool search){
  string query=Find<TextBox>("Query").Text.Trim();
  if(search && query==""){Status("Enter a word to search for.");return;}
  int start=pages.SelectedIndex,version=revision,request=++textRequest;
  try{
   var items=active.Items.ToArray();
   for(int i=0;i<(search?items.Length:1);i++){
    int n=(start+i+(search?1:0))%items.Length;
    var item=items[n];
    Status("Reading page "+(n+1)+" of "+items.Length+"…");
    string text=await PageText(item);
    if(version!=revision || request!=textRequest)return;
    if(!search){
     if(text.Length>0)Clipboard.SetText(text);
     Status(text.Length>0?"Page text copied.":"No selectable text on this page.");return;
    }
    if(text.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0){
     pages.SelectedIndex=n;pages.ScrollIntoView(Current);Status("Match on page "+(n+1));return;
    }
   }
   Status("No matching text found.");
  }catch(Exception ex){Status(ex.Message);}
 }
 void CopyImage(){
  try{if(preview.Source!=null)Clipboard.SetImage((BitmapSource)preview.Source);}
  catch(Exception ex){Status(ex.Message);}
 }
 void PrintPage(){
  if(preview.Source==null)return;
  try{
   var print=new PrintDialog();
   if(print.ShowDialog()!=true)return;
   var image=new Image{Source=preview.Source};
   var size=new Size(print.PrintableAreaWidth,print.PrintableAreaHeight);
   image.Measure(size);image.Arrange(new Rect(size));image.UpdateLayout();
   print.PrintVisual(image,"Diskbound page");
  }catch(Exception ex){Status(ex.Message);}
 }
 async void SaveText(){
  var items=active.Items.ToArray();
  if(items.Length==0){Status("Open a PDF to extract text.");return;}
  var dialog=new SaveFileDialog{Filter="Plain text|*.txt",FileName="Document.txt"};
  if(dialog.ShowDialog(window)!=true)return;
  try{
   int request=++textRequest;
   var lines=new List<string>();
   foreach(var page in items){
    Status("Extracting text from page "+(lines.Count+1)+" of "+items.Length+"…");
    lines.Add(await PageText(page));
    if(request!=textRequest)return;
   }
   string result=string.Join(Environment.NewLine,lines.ToArray());
   if(string.IsNullOrWhiteSpace(result)){Status("No selectable text found.");return;}
   if(tabs.Items.Cast<Document>().SelectMany(d=>d.Items).Any(p=>string.Equals(p.FileName,dialog.FileName,StringComparison.OrdinalIgnoreCase)))throw new IOException("Choose a different output file.");
   File.WriteAllText(dialog.FileName,result);Status("Text saved. Review recognized words for errors.");
  }catch(Exception ex){Status(ex.Message);}
 }
 async void Save(string format,bool single=false,bool all=false){
  if(worker!=null || Current==null || loading)return;
  bool searchable=format=="ocr";
  if(searchable)format="pdf";
  var selected=all?tabs.Items.Cast<Document>().SelectMany(d=>d.Items).ToList():format=="pdf"&&!single?active.Items.ToList():new List<Page>{Current};
  if(searchable){
   if(MessageBox.Show(window,"Create a flattened PDF with a searchable OCR layer? Recognition can make mistakes. This preview supports Western European text.","Searchable PDF",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
  }else if(format=="pdf" && selected.Any(p=>p.Index>=0)){
   string warning="Creates a new PDF from these pages. Document signatures, bookmarks and interactive forms may be lost.";
   if(selected.Any(p=>p.Index>=0&&p.HasEdits))warning+=" Cropped or marked pages become images and lose selectable text.";
   if(MessageBox.Show(window,warning+" Continue?","Export PDF",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
  }
  var dialog=new SaveFileDialog{Filter=format.ToUpperInvariant()+"|*."+format,DefaultExt="."+format,FileName=Path.GetFileNameWithoutExtension(active.Name)+" - export."+format};
  if(dialog.ShowDialog(window)!=true)return;
  if(tabs.Items.Cast<Document>().SelectMany(d=>d.Items).Any(p=>string.Equals(p.FileName,dialog.FileName,StringComparison.OrdinalIgnoreCase))){Status("Choose a new file name to preserve the original.");return;}
  try{
   await Run(selected,dialog.FileName,searchable?"ocr":format);
   Status("Saved   ·   "+dialog.FileName);
  }catch(Exception ex){Status(cancelled?"Export cancelled":ex.Message);}
 }
 async Task Run(List<Page> items,string destination,string format,int quality=0,int limit=0){
  string temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
  cancelled=false;
  var info=new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location,"--export"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardError=true,CreateNoWindow=true};
  try{
   worker=Process.Start(info);
   using(var limits=new WorkerLimits(worker,3600)){
   Button("Cancel").Visibility=Visibility.Visible;
   Status("Exporting…");
   string json=new JavaScriptSerializer().Serialize(items);
   worker.StandardInput.WriteLine(format);
   worker.StandardInput.WriteLine(quality);
   worker.StandardInput.WriteLine(limit);
   worker.StandardInput.WriteLine(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(temp)));
   worker.StandardInput.WriteLine(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json)));
   worker.StandardInput.Close();
   var errors=worker.StandardError.ReadToEndAsync();
   await Task.Run(()=>worker.WaitForExit());
   if(worker.ExitCode!=0)throw new Exception("Export failed. "+await errors);
   }
   if(File.Exists(destination))File.Replace(temp,destination,null);else File.Move(temp,destination);
  }finally{
   if(worker!=null)worker.Dispose();
   worker=null;Button("Cancel").Visibility=Visibility.Collapsed;
   if(File.Exists(temp))File.Delete(temp);
  }
 }
 static string Read(){return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(Console.ReadLine()));}
 [STAThread] static int Main(string[] args){
  AppDomain.CurrentDomain.SetData("REGEX_DEFAULT_MATCH_TIMEOUT",TimeSpan.FromSeconds(2));
  
  if(args.Length==1 && args[0]=="--preview")return PreviewWorker.Serve();
  var app=new Application();
  if(args.Length>1 && args[0]=="--test")app.DispatcherUnhandledException+=(s,e)=>{File.WriteAllText(Path.Combine(args[1],"error.txt"),e.Exception.ToString());e.Handled=true;app.Shutdown(2);};
  if(args.Length>0 && args[0]=="--export"){
   app.Startup+=async(s,e)=>{
    try{
     string format=Console.ReadLine();
     int quality=int.Parse(Console.ReadLine()),limit=int.Parse(Console.ReadLine());
     string path=Read();
     await new Export{Quality=quality,Limit=limit}.Save(new JavaScriptSerializer().Deserialize<List<Page>>(Read()),path,format);
     app.Shutdown(0);
    }catch(Exception ex){Console.Error.WriteLine(ex.Message);app.Shutdown(1);}
   };
   return app.Run();
  }
  Studio studio;
  try{studio=new Studio(args.Length>0 && args[0]=="--test");}
  catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Diskbound startup failed");return 1;}
  studio.window.Loaded+=async(s,e)=>{
   if(args.Length>0 && args[0]=="--test"){
    try{
     if(args.Length==3 && args[2]=="--timings")await studio.MeasurePreviews(args[1]);
     else if(args.Length==3 && args[2]=="--dialogs"){
      await studio.CaptureOptions(args[1],true);
      await studio.CaptureOptions(args[1],false);
     }else await studio.Test(args[1]);
     studio.window.Close();
    }
    catch(Exception ex){File.WriteAllText(Path.Combine(args[1],"error.txt"),ex.ToString());app.Shutdown(1);}
   }else{
    studio.StartRecovery();
    if(args.Length>0)studio.Add(args);
   }
  };
  if(args.Length>0 && args[0]=="--test"){studio.argsTesting=true;studio.window.Opacity=0;studio.window.ShowInTaskbar=false;}
  return app.Run(studio.window);
 }
 async Task Capture(string dir,string label){
  bool workspace=active==null || active.Video!=null || active.InDesk;
  for(int i=0;i<100 && (loading||(!workspace && preview.Source==null));i++)await Task.Delay(100);
  if(!workspace && preview.Source==null)throw new Exception("Preview failed "+Find<TextBlock>("Status").Text);
  await Task.Delay(200);
  var root=(FrameworkElement)window.Content;
  root.UpdateLayout();
  var shot=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
  shot.Render(root);
  using(var file=File.Create(Path.Combine(dir,label+".png")))Export.Encode(shot,file,new PngBitmapEncoder());
 }
 static Button FindClose(DependencyObject root){
  var button=root as Button;
  if(button!=null && Equals(button.Tag,"CloseDocument"))return button;
  for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);i++){
   var child=FindClose(System.Windows.Media.VisualTreeHelper.GetChild(root,i));
   if(child!=null)return child;
  }
  return null;
 }
 async Task CaptureOptions(string dir,bool settings){
  var dialog=Options(settings,false);
  dialog.ShowInTaskbar=false;dialog.Opacity=0;dialog.Show();
  var content=(FrameworkElement)dialog.Content;
  if(animated&&SystemParameters.ClientAreaAnimation){
   var move=content.RenderTransform as System.Windows.Media.TranslateTransform;
   if(move==null||content.Margin.Bottom<10||!dialog.AllowsTransparency)throw new Exception("Dialog animation missing or clipped");
   // Sample the actual dialog clock at a deterministic time, even on a busy desktop.
   for(int frame=0;frame<200 && content.Tag==null;frame++)await Task.Delay(15);
   var intro=content.Tag as System.Windows.Media.Animation.ClockGroup;
   if(intro==null)throw new Exception("Dialog did not start its transition");
   intro.Controller.Pause();
   await Task.Delay(40);
   intro.Controller.SeekAlignedToLastTick(TimeSpan.FromMilliseconds(120),System.Windows.Media.Animation.TimeSeekOrigin.BeginTime);
   await Task.Delay(40);
   if(content.Opacity<=0||content.Opacity>=1||move.Y<=0||move.Y>=10)throw new Exception("Incorrect dialog midpoint: "+content.Opacity+" / "+move.Y+" / "+intro.CurrentTime);
   intro.Controller.Resume();
   for(int frame=0;frame<200 && (move.Y!=0||content.Opacity!=1);frame++)await Task.Delay(15);
   if(move.Y!=0)throw new Exception("Dialog position did not settle");
  }
  if(content.Opacity!=1)throw new Exception("Dialog animation did not settle");
  var shot=new RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
  var visual=new System.Windows.Media.DrawingVisual();
  using(var dc=visual.RenderOpen()){
   var bounds=new Rect(0,0,shot.PixelWidth,shot.PixelHeight);
   dc.DrawRectangle(dialog.Background,null,bounds);
   dc.DrawRectangle(new System.Windows.Media.VisualBrush(content),null,bounds);
  }
  shot.Render(visual);
  using(var file=File.Create(Path.Combine(dir,settings?"settings.png":"compress.png")))Export.Encode(shot,file,new PngBitmapEncoder());
  dialog.Close();
 }
 async Task Exercise(string dir){
  Add(new[]{Path.Combine(dir,"test.png")});
  await Capture(dir,"image-view");
  await Run(new List<Page>{Current},Path.Combine(dir,"small.jpg"),"jpg",52,300);
  var resized=await new Page{FileName=Path.Combine(dir,"small.jpg"),Index=-1}.Render(0);
  if(resized.PixelWidth!=300)throw new Exception("Compression dimensions");
  await CaptureOptions(dir,true);
  await CaptureOptions(dir,false);
  bool oldMotion=animated;
  animated=false;
  try{
   var still=Options(true,false);
   var card=(FrameworkElement)still.Content;
   if(card.Opacity!=1 || card.HasAnimatedProperties)throw new Exception("Reduced motion dialog");
   still.Close();
  }finally{animated=oldMotion;}
  var original=active;
  Add(new[]{Path.Combine(dir,"test.png")});
  await Capture(dir,"two-tabs");
  var newer=active;
  var tab=(ListBoxItem)tabs.ItemContainerGenerator.ContainerFromItem(original);
  var close=FindClose(tab);
  if(close==null)throw new Exception("No tab close button");
  close.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent,close));
  if(active!=newer || tabs.Items.Count!=1)throw new Exception("Wrong tab closed");
  Apply(new Edit{Kind="Crop",X=.1,Y=.1,W=.5,H=.5});
  await Run(new List<Page>{Current},Path.Combine(dir,"crop.png"),"png");
  var cropped=await new Page{FileName=Path.Combine(dir,"crop.png"),Index=-1}.Render(0);
  if(cropped.PixelWidth!=300)throw new Exception("Crop");
  ToggleTheme();
  window.Width=825;editing=true;
  Add(new[]{Path.Combine(dir,"sample.pdf")});
  await Capture(dir,"pdf-view");
  if(Find<DockPanel>("Rail").IsVisible)throw new Exception("Sidebar initially open");
  Sidebar(true,true);
  await Capture(dir,"sidebar");
  if(!Find<DockPanel>("Rail").IsVisible)throw new Exception("Sidebar unavailable");
  Sidebar(false);
  window.Width=1180;
  await Capture(dir,"wide");
  var words=await PageText(Current,true);
  string scan=Path.Combine(dir,"scan.png");
  using(var output=File.Create(scan))Export.Encode((BitmapSource)preview.Source,output,new PngBitmapEncoder());
  if(!(await PageText(new Page{FileName=scan,Index=-1})).Contains("Diskbound"))throw new Exception("Image recognition");
  var scanPages=new List<Page>{new Page{FileName=scan,Index=-1}};
  string searchable=Path.Combine(dir,"searchable.pdf");
  await Run(scanPages,searchable,"ocr");
  if(!Pdf.Text(new Page{FileName=searchable,Index=0}).Contains("Diskbound"))throw new Exception("OCR text layer");
  string small=Path.Combine(dir,"small.pdf");
  await Run(new List<Page>{new Page{FileName=searchable,Index=0}},small,"pdf",45,960);
  var compressedScan=Path.Combine(dir,"compressed-scan.pdf");
  await Run(scanPages,compressedScan,"ocr",55,960);
  if(!Pdf.Text(new Page{FileName=compressedScan,Index=0}).Contains("Diskbound"))throw new Exception("Compressed OCR");
  if(Pdf.Count(small)!=1 || new FileInfo(small).Length>=new FileInfo(searchable).Length)throw new Exception("PDF compression");
  if(!words.Contains("Diskbound"))throw new Exception("OCR failed: "+words);
  File.WriteAllText(Path.Combine(dir,"recognized.txt"),words);
  if(!editing)throw new Exception("Missing PDF toolbar");
  if(!Pdf.Extract(active.Items.ToArray()).Contains("Diskbound"))throw new Exception("Text");
  Current.Turns=1;
  await Run(new List<Page>{Current,Current},Path.Combine(dir,"copy.pdf"),"pdf");
  var duplicate=new Page{FileName=Path.Combine(dir,"copy.pdf"),Index=1};
  if(!Pdf.Text(duplicate).Contains("Diskbound"))throw new Exception("Text lost");
  Duplicate();
  Sidebar(false);
  Navigate(-1);
  if(pages.SelectedIndex!=0)throw new Exception("Page navigation");
  Navigate(1);
  await Capture(dir,"pages");
  if(pages.SelectedIndex!=1 || Find<DockPanel>("Rail").IsVisible)throw new Exception("Hidden sidebar");
  Apply(new Edit{Kind="Text",Text="Review",X=.2,Y=.3});
  await Run(new List<Page>{Current},Path.Combine(dir,"annotated.pdf"),"pdf");
  for(int i=0;i<Palettes.Length;i++){palette=i;ToggleTheme();}
  await Task.Delay(320);
  if(!Button("Theme").IsVisible)throw new Exception("Theme shortcut missing");
 }
 async Task TestSuite(string dir){
  await TestConversion(dir);
  TestNewFiles(dir);
  string rtfFixture=Path.Combine(dir,"example.rtf");
  File.WriteAllText(rtfFixture,@"{\rtf1\ansi Diskbound sample}");
  await TestDocumentConversions(dir);
  Milestone4Tests.Run(dir);
  Milestone5Tests.Run(dir);
  Milestone6Tests.Run(dir);
  Add(new[]{rtfFixture});while(loading)await Task.Delay(80);
  if(Current==null||!Pdf.Text(Current).Contains("Diskbound"))throw new Exception("RTF layout");
  CloseTab();
  foreach(var suffix in new[]{"docx","xlsx","pptx"}){
   string saved=Path.Combine(dir,"Blank."+suffix);
   Add(new[]{saved});while(loading)await Task.Delay(80);
   if(active==null||active.Desk==null)throw new Exception("Missing editor "+suffix);
   Button("OfficePdf").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   while(loading)await Task.Delay(80);
   if(Current==null||active.Desk!=null)throw new Exception("Missing print tab "+suffix+" "+Find<TextBlock>("Status").Text);
   var layout=Current.FileName;
   if(Pdf.Count(layout)<(suffix=="pptx"?2:1))throw new Exception("Layout failed "+suffix);
   if(suffix=="docx"){
    string copy=Path.Combine(dir,"layout-export.pdf");
    await Run(new List<Page>{new Page{FileName=layout,Index=0}},copy,"pdf");
    if(!Pdf.Text(new Page{FileName=copy,Index=0}).Contains("First"))throw new Exception("Print layout text lost");
   }
   CloseTab();CloseTab();
  }
  var sample=Path.Combine(dir,"sample.pdf");
  foreach(var input in new[]{sample,Path.Combine(dir,"test.png")}){
   Add(new[]{input});for(int i=0;i<60&&loading;i++)await Task.Delay(100);
   if(Current==null)throw new Exception("Cannot check document fullscreen");
   Sidebar(true);bool hadTools=editing;
   Button("Full").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   await Task.Delay(250);Layout();window.UpdateLayout();
   if(Find<DockPanel>("TabBar").IsVisible||Find<WrapPanel>("Tools").IsVisible!=hadTools)throw new Exception("Document fullscreen layout");
   foreach(var name in new[]{"Header","Rail","Footer","Full"})if(!Find<UIElement>(name).IsVisible)throw new Exception("Hidden in fullscreen "+name);
   Button("Full").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   await Task.Delay(150);Sidebar(false);if(!Button("Add").IsVisible)throw new Exception("Tabs not restored");
   CloseTab();
  }
  if(!File.Exists(Path.Combine(dir,"motion.mp4")))return;
  foreach(var ext in new[]{"docx","xlsx","pptx"}){
      var rich=new OfficeDesk(Path.Combine(dir,"structured."+ext),p0=>{});
   if((ext=="docx"&&rich.paper==null)||(ext=="xlsx"&&rich.grid==null)||(ext=="pptx"&&rich.deck.Count==0))throw new Exception("Missing visual "+ext);
   rich.box.Text=ext=="xlsx"?"23":"Edited";
   if(ext=="xlsx")rich.CellStyle(10,null);
   else rich.Format("b");
   if(ext=="pptx")rich.Transition(true);
   string richCopy=Path.Combine(dir,"styled."+ext);
   rich.Save(richCopy);
   using(var zip=System.IO.Compression.ZipFile.OpenRead(richCopy)){
    string xml=string.Join("",zip.Entries.Select(en=>Office.Read(en).ToString()));
    if(ext=="xlsx" && (!xml.Contains("A1*2")||!xml.Contains("fullCalcOnLoad=\"1\"")||!xml.Contains("numFmtId=\"10\"")||!xml.Contains(">23<")))throw new Exception("Cell format failed");
    if(ext=="docx" && (!xml.Contains("w:b")||!xml.Contains("Beta")))throw new Exception("Word style failed");
    if(ext=="pptx" && (!xml.Contains("p:fade")||!xml.Contains("b=\"1\"")))throw new Exception("Slide format failed");
   }
   Add(new[]{Path.Combine(dir,"structured."+ext)});
   for(int i=0;i<60&&loading;i++)await Task.Delay(100);
   var visual=active.Desk;
   var click=new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent);
   visual.ribbonToggle.RaiseEvent(click);
   if(visual.RibbonVisible)throw new Exception("Ribbon collapse");
   visual.ribbonToggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   if(!visual.RibbonVisible)throw new Exception("Ribbon expand");
   if(ext=="docx"){visual.paper.Document.Blocks.Add(new System.Windows.Documents.Paragraph(new System.Windows.Documents.Run("Paper check")));}
   if(ext=="xlsx"){
    visual.PasteCells("Bad\tBad");
    if(visual.GridValue("A1")!="5"||visual.GridValue("B1")!="=A1*2")throw new Exception("Grid state");
    visual.PasteCells("5\n6");
    visual.HistoryStep(false);visual.HistoryStep(true);
    if(visual.GridValue("A2")!="6")throw new Exception("Redo paste");
    visual.InsertAggregate("A3","=SUM(A1:A2)");
    visual.WriteCell("A1","7");
    visual.HistoryStep(false);
    if(visual.GridValue("A1")!="5")throw new Exception("Undo A1");
    visual.HistoryStep(true);
    visual.WriteCell("C3","Grid check");
   }
   if(ext=="pptx"){visual.Shape("rect",true);visual.AddSlide(true);visual.MoveSlide(-1);visual.AddSlide(false);visual.MoveSlide(1);visual.AddNotes();visual.notes.Text="Speaker check";visual.InsertImage(Path.Combine(dir,"test.png"));}
   await Capture(dir,"layout-"+ext);
   var output=Path.Combine(dir,"visual."+ext);
   await visual.Checkpoint(Path.Combine(dir,"Recovery"));
   string draftPath=visual.DraftPath;
   if(!File.Exists(draftPath)||!visual.Dirty||Office.Open(draftPath).Count==0)throw new Exception("Recovery failed "+ext);
   visual.Save(output);
   if(File.Exists(draftPath))throw new Exception("Saved draft retained "+ext);
   if(visual.CurrentPath!=output||active.SourcePath!=output||active.Name!=Path.GetFileName(output))throw new Exception("Save As binding");
   if(ext=="xlsx")visual.WriteCell("D4","Second save");
   if(ext=="pptx")visual.notes.Text="Speaker check two";
   if(ext=="docx")visual.paper.AppendText(" Second save");
   visual.saveIcon.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   if(visual.Dirty)throw new Exception("Save button failed");
   if(ext=="docx")using(var source=System.IO.Compression.ZipFile.OpenRead(Path.Combine(dir,"structured.docx")))using(var written=System.IO.Compression.ZipFile.OpenRead(output)){
    var first=Office.Read(source.GetEntry("word/document.xml")).Descendants().First(x=>x.Name.LocalName=="p");
    var saved=Office.Read(written.GetEntry("word/document.xml")).Descendants().First(x=>x.Name.LocalName=="p");
    if(!System.Xml.Linq.XNode.DeepEquals(first,saved))throw new Exception("Unchanged Word paragraph changed");
   }
   if(ext!="pptx"&&!Office.Open(output).Any(x=>x.OfficeText.Contains("Second save")))throw new Exception("Overwrite missing "+ext);
   if(Office.Open(Path.Combine(dir,"structured."+ext)).Any(x=>x.OfficeText.Contains("Second save")))throw new Exception("Original overwritten");
   if(ext=="pptx")using(var z=System.IO.Compression.ZipFile.OpenRead(output)){
    if(z.Entries.Count(x=>x.FullName.StartsWith("ppt/media/"))!=1||!Office.Read(z.GetEntry("ppt/notesSlides/notesSlide1.xml")).ToString().Contains("Speaker check two"))throw new Exception("Duplicate media or stale notes");
   }
   if(ext=="pptx"){
    var reopened=new OfficeDesk(output,p0=>{});
    if(reopened.deck.Count!=3 || reopened.deck[0]!="ppt/slides/slide2.xml" || reopened.deck[2]!="ppt/slides/slide3.xml")throw new Exception("Slide order failed");
   }
   if(ext=="xlsx"&&(!Office.Open(output)[0].OfficeText.Contains("B1  14")||!Office.Open(output)[0].OfficeText.Contains("A3  13")))throw new Exception("Aggregate failed");
   if(ext=="xlsx"&&(!Office.Open(output)[0].OfficeText.Contains("A2  6")||Office.Open(output)[0].OfficeText.Contains("Bad")))throw new Exception("Grid paste");
   if(ext=="pptx")using(var z=System.IO.Compression.ZipFile.OpenRead(output)){if(!z.Entries.Any(en=>en.FullName.StartsWith("ppt/media/")))throw new Exception("No slide image");
    if(!Office.Read(z.GetEntry("ppt/notesSlides/notesSlide1.xml")).ToString().Contains("Speaker check"))throw new Exception("Notes failed");}
   if(!Office.Open(output).Any(page=>page.OfficeText.Contains(ext=="docx"?"Paper check":ext=="pptx"?"Text":"Grid check")))throw new Exception("Visual save failed "+ext);
   if(ext=="docx"){
    var conflict=new OfficeDesk(output,p0=>{});conflict.paper.AppendText(" Protected edit");File.SetLastWriteTimeUtc(output,File.GetLastWriteTimeUtc(output).AddSeconds(10));
    bool refused=false;try{conflict.Save(output);}catch(IOException){refused=true;}
    if(!refused||!conflict.Dirty)throw new Exception("Missed external edit");

   }
   CloseTab();
   var items=Office.Open(Path.Combine(dir,"sample."+ext));
   if(!items[0].OfficeText.Contains("Diskbound"))throw new Exception(ext);
   Add(new[]{Path.Combine(dir,"sample."+ext)});
   for(int attempt=0;attempt<60 && loading;attempt++)await Task.Delay(100);
   await Task.Delay(100);
   if(active==null||active.Desk==null||!active.Desk.IsVisible)throw new Exception("Missing desk "+ext);
   var desk=active.Desk;
   if(ext=="docx"){window.Width=820;window.Height=540;await Capture(dir,"desk");}
   desk.box.Text="Changed & saved";
   if(!desk.Dirty)throw new Exception("Edit missing");
   string dest=Path.Combine(dir,"edited."+ext);
   desk.Save(dest);
   if(!Office.Open(dest)[0].OfficeText.Contains("Changed & saved"))throw new Exception("Save failed "+ext);
   Button("OfficeTools").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   if(Current==null || desk.IsVisible)throw new Exception("Preview failed "+ext);
   CloseTab();
   await Run(items,Path.Combine(dir,ext+".pdf"),"pdf");
  }
  await EncryptFile(sample,Path.Combine(dir,"protected.pdf"),"Sample-Password-47");
  var p=new Page{Index=0,FileName=sample};
  p.Edits.Add(new Edit{Kind="Redact",X=.03,Y=.06,W=.9,H=.25});
  string redacted=Path.Combine(dir,"redacted.pdf");
  await Run(new List<Page>{p},redacted,"pdf");
  if(Pdf.Text(new Page{FileName=redacted,Index=0}).Length>0)throw new Exception("Redaction failed");
  var pixels=await new Page{Index=0,FileName=redacted}.Render(400);
  var samplePixel=new byte[4];
  pixels.CopyPixels(new Int32Rect(70,80,1,1),samplePixel,4,0);
  if(samplePixel.Take(3).Any(b=>b>15))throw new Exception("Redaction pixels");
  Add(new[]{Path.Combine(dir,"motion.mp4")});
  var video=active.Video;
  try{
   for(int i=0;i<40 && !video.Started;i++)await Task.Delay(150);
   await Task.Delay(1200);
   File.WriteAllText(Path.Combine(dir,"details.txt"),video.Details());
   if(!video.Started || !video.Details().StartsWith("160x96"))throw new Exception("Media error "+video.Details());
   if(video.Duration<8000)throw new Exception(video.Details());
   if(!video.Transport.IsVisible || video.Transport.ActualWidth<28 || video.Transport.ActualWidth>48 || Window.GetWindow(video)!=window)throw new Exception("Transport hidden");
   video.Transport.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent,video.Transport));
   await Task.Delay(400);
   if(!video.Paused)throw new Exception("Pause failed");
   video.Transport.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent,video.Transport));
   await Task.Delay(400);
   if(video.Paused)throw new Exception("Resume failed");
   video.Jump(5000);
   await Task.Delay(650);
   if(video.Elapsed<4400)throw new Exception("Seek failed");
   video.CheckQueue(Path.Combine(dir,"motion.mp4"));
   for(int i=0;i<30&&!video.Started;i++)await Task.Delay(100);
   if(!video.Started)throw new Exception("Queue restart");
   await Capture(dir,"transport");
   Full();await Task.Delay(420);
   if(video.Transport.IsVisible || Find<DockPanel>("Header").IsVisible || Find<DockPanel>("TabBar").IsVisible || video.ActualHeight<window.ActualHeight-4)throw new Exception("Fullscreen chrome "+video.Transport.IsVisible+" / "+Find<DockPanel>("Header").IsVisible+" / "+Find<DockPanel>("TabBar").IsVisible+" / "+video.ActualHeight+" / "+window.ActualHeight);
   video.PointerMoved();await Task.Delay(240);
   if(!video.Showing || !video.Transport.IsVisible)throw new Exception("Pointer controls");
   await Task.Delay(1250);video.PointerMoved();await Task.Delay(1350);
   if(!video.Showing)throw new Exception("Timer did not reset");
   await Task.Delay(1500);
   if(video.Showing)throw new Exception("Overlay did not hide");
   Full();await Task.Delay(420);
   if(!video.Transport.IsVisible)throw new Exception("Transport restore");
   Add(new[]{Path.Combine(dir,"test.png")});
   await Task.Delay(450);
   if(video.IsVisible || !video.Paused)throw new Exception("Background playback");
   CloseTab();
   await Task.Delay(200);
   if(!video.IsVisible)throw new Exception("Return to player");
   Button("Home").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   if(active!=null||history.Count<2)throw new Exception("Home history");
   await Capture(dir,"home");tabs.SelectedIndex=0;
   window.Width=1160;window.Height=760;
   File.WriteAllText(Path.Combine(dir,"media.txt"),video.Details());
  }finally{CloseTab();}
 }
 async Task Test(string dir){
  await CheckMaximize();
  await CheckPreviewSafety(dir);
  await TestSuite(dir);
  string photo=Path.Combine(dir,"test.png"),pdf=Path.Combine(dir,"book.pdf");
  var first=new Page{FileName=photo,Index=-1};
  await Run(new List<Page>{first,new Page{FileName=photo,Index=-1,Turns=1}},pdf,"pdf");
  var doc=await Task.Run(()=>Pdf.Count(pdf));
  if(doc!=2)throw new Exception("Page count");
  var second=new Page{FileName=pdf,Index=1};
  await Run(new List<Page>{second},Path.Combine(dir,"page.png"),"png");
  
  var image=await new Page{FileName=Path.Combine(dir,"page.png"),Index=-1}.Render(0);
  var check=await PreviewPage(second);
  preview.Source=check;
  await Task.Delay(300);
  await Run(new List<Page>{second,second},Path.Combine(dir,"reordered.pdf"),"pdf");
  if(image.PixelHeight<=image.PixelWidth)throw new Exception("Rotation");
  if(File.Exists(Path.Combine(dir,"sample.pdf")))await Exercise(dir);
 }
}








































































