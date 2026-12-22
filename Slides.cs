using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

sealed partial class OfficeDesk {
 internal List<string> deck=new List<string>();
 ListBox strip;
 Viewbox stage;
 Canvas canvas;
 TextBox selectedText;
 XElement selectedShape;
 internal TextBox notes;
 XElement noteBody;
 int slide;
 double sw,sh;
 XDocument manifest,links;
 XElement ids;
 XNamespace a="http://schemas.openxmlformats.org/drawingml/2006/main";
 XNamespace relns="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
 string ActiveSlide{get{return deck[slide];}}
 string RelFile(string file){return "ppt/slides/_rels/"+Path.GetFileName(file)+".rels";}
 void Slides(){
  manifest=Part("ppt/presentation.xml");links=Part("ppt/_rels/presentation.xml.rels");
  ids=manifest==null?null:Child(manifest.Root,"sldIdLst");
  var size=manifest==null?null:Child(manifest.Root,"sldSz");
  sw=Math.Max(100,Math.Min(5000,Num(size,"cx",12192000)/9525d));sh=Math.Max(100,Math.Min(5000,Num(size,"cy",6858000)/9525d));
  if(ids!=null&&links!=null)foreach(var id in ids.Elements()){
   var link=links.Root.Elements().FirstOrDefault(x=>Attr(x,"Id")== (string)id.Attribute(relns+"id"));
   var file="ppt/slides/"+Path.GetFileName(Attr(link,"Target"));
   if(parts.ContainsKey(file))deck.Add(file);
  }
  if(deck.Count==0){ids=null;deck=parts.Keys.Where(k=>k.StartsWith("ppt/slides/slide")).ToList();}
  if(deck.Count==0)throw new Exception("No slides");
  strip=new ListBox{Width=180,BorderThickness=new Thickness(0)};
  strip.SetResourceReference(BackgroundProperty,"Surface");ScrollViewer.SetHorizontalScrollBarVisibility(strip,ScrollBarVisibility.Disabled);
  Docked(strip,Dock.Left);
  notes=new TextBox{Height=46,Margin=new Thickness(14,4,14,0),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,ToolTip="Speaker notes"};
  Docked(notes,Dock.Bottom);
  stage=new Viewbox{Stretch=Stretch.Uniform,Margin=new Thickness(16,9,16,8)};
  surface.Children.Add(stage);
  if(ids!=null&&ids.Elements().Count()==deck.Count&&Part("[Content_Types].xml")!=null){
   Cmd("New slide",()=>AddSlide(false));Cmd("Duplicate",()=>AddSlide(true));
   Cmd("Move up",()=>MoveSlide(-1));Cmd("Move down",()=>MoveSlide(1));
   Cmd("Delete slide",DeleteSlide).ToolTip="Safely remove the current slide and update presentation links.";
  }
  Group("Insert");Cmd("Picture",()=>{var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Picture|*.png;*.jpg;*.jpeg"};if(dlg.ShowDialog(Window.GetWindow(this))==true)InsertImage(dlg.FileName);});
  Cmd("Text box",()=>Shape("rect",true));Cmd("Rectangle",()=>Shape("rect",false));Cmd("Ellipse",()=>Shape("ellipse",false));
  Group("Arrange");Cmd("Wider",()=>ResizeShape(1.15,1));Cmd("Narrower",()=>ResizeShape(.85,1));Cmd("Taller",()=>ResizeShape(1,1.15));Cmd("Shorter",()=>ResizeShape(1,.85));
  Cmd("Front",()=>{if(selectedShape!=null){var parent=selectedShape.Parent;selectedShape.Remove();parent.Add(selectedShape);RefreshSlide();}});
  Cmd("Send to back",()=>{
   if(selectedShape==null)return;
   var parent=selectedShape.Parent;var anchor=Child(parent,"grpSpPr");if(anchor==null)return;
   var keep=selectedShape;keep.Remove();anchor.AddAfterSelf(keep);RefreshSlide();selectedShape=keep;
  });
  Cmd("Delete shape",()=>{if(selectedShape!=null){selectedShape.Remove();RefreshSlide();}});
  Group("Home");foreach(var item in new[]{"Bold","Italic","Underline","A−","A+","Left","Center","Right"})Cmd(item,()=>StyleShape(item));
  Group("Design");Label("Background");
  foreach(string color in new[]{"FFFFFF","F0EDFF","E1EFFF","FFEDD8","202433","171717"}){
   var button=Cmd("",()=>SetBackground(color));button.ToolTip="Background #"+color;
   button.Content=new Border{CornerRadius=new CornerRadius(6),Width=26,Height=18,BorderThickness=new Thickness(1),BorderBrush=Brushes.Gray,Background=(Brush)new BrushConverter().ConvertFromString("#"+color)};
  }
  Group("Transitions");foreach(var effect in new[]{"Fade","Push","Wipe","None"})Cmd(effect,()=>SlideEffect(effect));
  Group("Slide show");Cmd("Add notes",AddNotes);
  Cmd("Notes",()=>notes.Visibility=notes.IsVisible?Visibility.Collapsed:Visibility.Visible);
  Cmd("Present",()=>Present());
  Cmd("From start",()=>{strip.SelectedIndex=0;Present();});
  PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.F5){e.Handled=true;Present();return;}
   if(selectedShape!=null&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&new[]{Key.Left,Key.Right,Key.Up,Key.Down}.Contains(e.Key)){
    var off=Desc(Desc(selectedShape,"xfrm"),"off");
    if(off!=null){
     int step=(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?2:10)*9525;
     int dx=e.Key==Key.Left?-step:e.Key==Key.Right?step:0;
     int dy=e.Key==Key.Up?-step:e.Key==Key.Down?step:0;
     off.SetAttributeValue("x",Num(off,"x")+dx);off.SetAttributeValue("y",Num(off,"y")+dy);
     var keep=selectedShape;RefreshSlide();selectedShape=keep;e.Handled=true;
    }
   }
  };
  strip.SelectionChanged+=(s,e)=>{if(strip.SelectedIndex>=0)ShowSlide(strip.SelectedIndex);};
  notes.TextChanged+=(s,e)=>{if(noteBody!=null){SetShapeText(noteBody,notes.Text);MarkEdited(ActiveSlide);}};
  Thumbnails(0);
 }
 TextBlock SlideNumber(int i){var t=new TextBlock{Text=i.ToString(),Width=25,FontSize=11};t.SetResourceReference(ForegroundProperty,"Ink");return t;}
 void Thumbnails(int index){
  strip.Items.Clear();
  for(int i=0;i<deck.Count;i++){
   var line=new StackPanel{Orientation=Orientation.Horizontal};
   line.Children.Add(SlideNumber(i+1));
   var preview=new Viewbox{Width=118,Height=118*sh/sw,Child=RenderSlide(i,false)};
   line.Children.Add(preview);strip.Items.Add(line);
  }
  strip.SelectedIndex=index;strip.ScrollIntoView(strip.SelectedItem);
 }
 void UpdateThumb(){
  var line=(StackPanel)strip.Items[slide];((Viewbox)line.Children[1]).Child=RenderSlide(slide,false);
 }
 void RefreshSlide(){MarkEdited(ActiveSlide);UpdateThumb();ShowSlide(slide);}
 void ShowSlide(int index){
  slide=index;selectedText=null;selectedShape=null;
  canvas=RenderSlide(index,true);stage.Child=canvas;
  if(IsLoaded&&Equals(TryFindResource("Motion"),true))canvas.BeginAnimation(OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.65,1,TimeSpan.FromMilliseconds(135)){FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop});
  var rel=Part(RelFile(ActiveSlide));
  var n=rel==null?null:rel.Root.Elements().FirstOrDefault(x=>Attr(x,"Type").EndsWith("/notesSlide"));
  var doc=n==null?null:Part("ppt/notesSlides/"+Path.GetFileName(Attr(n,"Target")));
  var shape=doc==null?null:doc.Descendants().FirstOrDefault(x=>Name(x)=="sp"&&Attr(Desc(x,"ph"),"type")=="body");
  noteBody=null;notes.Text=shape==null?"No speaker notes in this slide":string.Join("\n",shape.Descendants().Where(x=>Name(x)=="p").Select(Text));noteBody=Desc(shape,"txBody");notes.IsReadOnly=noteBody==null;
  hint.Text="Slide "+(slide+1)+" of "+deck.Count+"      •      Click text to edit     /     Alt + drag to move     /     F5 to present";
 }
 Brush ColorOf(XElement node,Brush fallback){
  string val=Attr(Desc(node,"srgbClr"),"val");
  if(val.Length==6)try{return (Brush)new BrushConverter().ConvertFromString("#"+val);}catch{}
  string scheme=Attr(Desc(node,"schemeClr"),"val");
  if(scheme.Length>0){
   var theme=Part("ppt/theme/theme1.xml");
   var mapped=theme==null?null:Desc(theme.Root,"clrScheme");
   string slot=scheme=="tx1"?"dk1":scheme=="tx2"?"dk2":scheme=="bg1"?"lt1":scheme=="bg2"?"lt2":scheme;
   var colorEl=mapped==null?null:Child(mapped,slot);
   if(colorEl!=null){
    string hex=Attr(Desc(colorEl,"srgbClr"),"val");
    if(hex.Length!=6)hex=Attr(Desc(colorEl,"sysClr"),"lastClr");
    if(hex.Length==6)try{return (Brush)new BrushConverter().ConvertFromString("#"+hex);}catch{}
   }
  }
  return fallback;
 }
 Canvas RenderSlide(int index,bool live){
  var file=deck[index];var root=parts[file].Root;
  var panel=new Canvas{Width=sw,Height=sh,Background=ColorOf(Desc(root,"bg"),Brushes.White),ClipToBounds=true};
  int ordinal=0;
  foreach(var shape in root.Descendants().Where(x=>Name(x)=="sp"||Name(x)=="pic"||Name(x)=="graphicFrame")){
   var tr=Desc(shape,"xfrm");var off=Desc(tr,"off");var extn=Desc(tr,"ext");
   string type=Attr(Desc(shape,"ph"),"type");
   bool title=type=="title"||type=="ctrTitle",center=type=="ctrTitle"||type=="subTitle";
   double x=off==null?sw*.08:Num(off,"x")/9525d,y=off==null?sh*(type=="ctrTitle"?.34:type=="subTitle"?.53:title?.055:.24+ordinal*.08):Num(off,"y")/9525d;
   double w=extn==null?sw*.84:Num(extn,"cx")/9525d,h=extn==null?sh*(title||center?.17:.5):Num(extn,"cy")/9525d;
   if(w<=0||h<=0)continue;
   FrameworkElement element;
   if(Name(shape)=="pic"){
    var rel=Part(RelFile(file));string id=Attr(Desc(shape,"blip"),"embed");
    var target=rel==null?null:rel.Root.Elements().FirstOrDefault(t=>Attr(t,"Id")==id && Attr(t,"TargetMode")!="External");
    if(target==null)continue;
    string key="ppt/media/"+Path.GetFileName(Attr(target,"Target"));
    try{
     if(!images.ContainsKey(key))using(var z=ZipFile.OpenRead(path))using(var stream=z.GetEntry(key).Open()){
      var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=1024;b.StreamSource=stream;b.EndInit();b.Freeze();images[key]=b;
     }
     element=new Image{Source=images[key],Stretch=Stretch.Fill};
    }catch{continue;}
   }else{
    var body=Desc(shape,"txBody");var pr=Desc(body,"rPr")??Desc(body,"defRPr");
    string txt=string.Join("\n",(body??shape).Descendants().Where(t=>Name(t)=="p").Select(Text));
    var bg=ColorOf(Child(Desc(shape,"spPr")??shape,"solidFill"),Brushes.Transparent);
    if(Attr(Desc(shape,"prstGeom"),"prst")=="ellipse"){
     element=new System.Windows.Shapes.Ellipse{Fill=bg};
    }else{
     var tb=new TextBox{Style=null,IsReadOnly=!live||body==null,Text=txt,Background=bg,Foreground=ColorOf(pr,Brushes.Black),CaretBrush=Brushes.Black,BorderThickness=new Thickness(0),Padding=new Thickness(8,3,8,3),TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,FontFamily=new FontFamily("Calibri"),FontSize=Math.Min(350,Math.Max(6,Num(pr,"sz",title?4400:center?2200:1800)/75d)),FontWeight=Attr(pr,"b")=="1"?FontWeights.Bold:FontWeights.Normal,FontStyle=Attr(pr,"i")=="1"?FontStyles.Italic:FontStyles.Normal,VerticalContentAlignment=center||title||Attr(Desc(body,"bodyPr"),"anchor")=="ctr"?VerticalAlignment.Center:VerticalAlignment.Top};
     if(Attr(pr,"u")=="sng")tb.TextDecorations=TextDecorations.Underline;
     string align=Attr(Desc(body,"pPr"),"algn",center?"ctr":"l");tb.TextAlignment=align=="ctr"?TextAlignment.Center:align=="r"?TextAlignment.Right:TextAlignment.Left;
     if(live){
      tb.GotKeyboardFocus+=(s,e)=>{selectedText=tb;selectedShape=shape;tb.BorderBrush=Brushes.SteelBlue;tb.BorderThickness=new Thickness(1);};
      tb.LostKeyboardFocus+=(s,e)=>{tb.BorderThickness=new Thickness(0);UpdateThumb();};
      tb.TextChanged+=(s,e)=>{if(body!=null){SetShapeText(body,tb.Text);MarkEdited(file);}};
     }else tb.IsHitTestVisible=false;
     element=tb;
    }
   }
   element.Width=w;element.Height=h;Canvas.SetLeft(element,x);Canvas.SetTop(element,y);panel.Children.Add(element);ordinal++;
   if(live){
    Point? drag=null;
    System.Windows.Shapes.Rectangle handle=null;
    if(extn!=null&&off!=null){
     handle=new System.Windows.Shapes.Rectangle{Width=12,Height=12,Fill=Brushes.White,Stroke=Brushes.RoyalBlue,StrokeThickness=2,Cursor=Cursors.SizeNWSE,ToolTip="Drag corner to resize",Visibility=shape==selectedShape?Visibility.Visible:Visibility.Collapsed};
     Canvas.SetLeft(handle,x+w-6);Canvas.SetTop(handle,y+h-6);
     Point? resizing=null;
     handle.MouseLeftButtonDown+=(s,e)=>{resizing=e.GetPosition(panel);selectedShape=shape;handle.CaptureMouse();e.Handled=true;};
     handle.MouseMove+=(s,e)=>{
      if(!resizing.HasValue||!handle.IsMouseCaptured)return;
      var pos=e.GetPosition(panel);
      w=Math.Max(24,w+(pos.X-resizing.Value.X));h=Math.Max(18,h+(pos.Y-resizing.Value.Y));
      resizing=pos;element.Width=w;element.Height=h;
      Canvas.SetLeft(handle,x+w-6);Canvas.SetTop(handle,y+h-6);
      extn.SetAttributeValue("cx",(int)(w*9525));extn.SetAttributeValue("cy",(int)(h*9525));MarkEdited(file);
     };
     handle.MouseLeftButtonUp+=(s,e)=>{if(resizing.HasValue){resizing=null;handle.ReleaseMouseCapture();UpdateThumb();e.Handled=true;}};
     panel.Children.Add(handle);
    }
    element.PreviewMouseLeftButtonDown+=(s,e)=>{
     selectedShape=shape;selectedText=element as TextBox;
     foreach(var child in panel.Children.OfType<System.Windows.Shapes.Rectangle>().Where(r=>Equals(r.ToolTip,"Drag corner to resize")))child.Visibility=Visibility.Collapsed;
     if(handle!=null)handle.Visibility=Visibility.Visible;
     if(Keyboard.Modifiers==ModifierKeys.Alt&&off!=null){drag=e.GetPosition(panel);element.CaptureMouse();e.Handled=true;}
    };
    element.PreviewMouseMove+=(s,e)=>{if(!drag.HasValue||!element.IsMouseCaptured)return;var pos=e.GetPosition(panel);
     x+=pos.X-drag.Value.X;y+=pos.Y-drag.Value.Y;drag=pos;Canvas.SetLeft(element,x);Canvas.SetTop(element,y);
     if(handle!=null){Canvas.SetLeft(handle,x+w-6);Canvas.SetTop(handle,y+h-6);}
     off.SetAttributeValue("x",(int)(x*9525));off.SetAttributeValue("y",(int)(y*9525));MarkEdited(file);};
    element.PreviewMouseLeftButtonUp+=(s,e)=>{if(drag.HasValue){drag=null;element.ReleaseMouseCapture();UpdateThumb();e.Handled=true;}};
   }
  }
  return panel;
 }
 Dictionary<string,BitmapSource> images=new Dictionary<string,BitmapSource>();
 void SetShapeText(XElement body,string text){
  var ps=body.Elements(a+"p").ToArray();var lines=text.Replace("\r","").Split('\n');
  for(int i=0;i<lines.Length;i++){
   var p=i<ps.Length?ps[i]:new XElement(a+"p");
   if(i>=ps.Length)body.Add(p);
   if(Text(p)==lines[i])continue;
   var rp=Desc(p,"rPr");p.Elements().Where(e=>Name(e)!="pPr"&&Name(e)!="endParaRPr").Remove();
   var run=new XElement(a+"r",rp==null?null:new XElement(rp),new XElement(a+"t",lines[i]));
   var end=Child(p,"endParaRPr");if(end!=null)end.AddBeforeSelf(run);else p.Add(run);
  }
  foreach(var extra in ps.Skip(lines.Length))extra.Remove();
 }
 readonly Dictionary<string,byte[]> mediaBytes=new Dictionary<string,byte[]>();
 internal void InsertImage(string pathToImage){
  var tree=Desc(parts[ActiveSlide].Root,"spTree");
  var types=Part("[Content_Types].xml");
  if(tree==null||types==null)throw new InvalidDataException("This slide cannot contain an image.");
  if(new FileInfo(pathToImage).Length>25000000)throw new InvalidDataException("Choose a picture under 25 MB.");
  var data=File.ReadAllBytes(pathToImage);
  var bitmap=new BitmapImage();
  using(var source=new MemoryStream(data)){
   bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=1100;bitmap.StreamSource=source;bitmap.EndInit();bitmap.Freeze();
  }
  bool png=Path.GetExtension(pathToImage).ToLowerInvariant()==".png";
  var name="diskbound-"+Guid.NewGuid().ToString("N")+(png?".png":".jpg");
  string file="ppt/media/"+name;
  var relfile=RelFile(ActiveSlide);var linksDoc=Part(relfile);
  XNamespace r="http://schemas.openxmlformats.org/package/2006/relationships";
  if(linksDoc==null)linksDoc=parts[relfile]=new XDocument(new XElement(r+"Relationships"));
  string rid="rId"+Guid.NewGuid().ToString("N");
  var p=tree.Name.Namespace;
  int id=tree.Descendants(p+"cNvPr").Select(x=>Num(x,"id")).DefaultIfEmpty(1).Max()+1;
  double scale=Math.Min(sw*.6/bitmap.PixelWidth,sh*.6/bitmap.PixelHeight);
  double w=bitmap.PixelWidth*scale,h=bitmap.PixelHeight*scale;
  var picture=new XElement(p+"pic",
   new XElement(p+"nvPicPr",new XElement(p+"cNvPr",new XAttribute("id",id),new XAttribute("name","Picture "+id)),new XElement(p+"cNvPicPr"),new XElement(p+"nvPr")),
   new XElement(p+"blipFill",new XElement(a+"blip",new XAttribute(relns+"embed",rid)),new XElement(a+"stretch",new XElement(a+"fillRect"))),
   new XElement(p+"spPr",new XElement(a+"xfrm",new XElement(a+"off",new XAttribute("x",(int)((sw-w)*4762.5)),new XAttribute("y",(int)((sh-h)*4762.5))),
    new XElement(a+"ext",new XAttribute("cx",(int)(w*9525)),new XAttribute("cy",(int)(h*9525)))),new XElement(a+"prstGeom",new XAttribute("prst","rect"),new XElement(a+"avLst"))));
  linksDoc.Root.Add(new XElement(r+"Relationship",new XAttribute("Id",rid),new XAttribute("Type",relns.NamespaceName+"/image"),new XAttribute("Target","../media/"+name)));
  types.Root.Add(new XElement(types.Root.Name.Namespace+"Override",new XAttribute("PartName","/"+file),new XAttribute("ContentType",png?"image/png":"image/jpeg")));
  images[file]=bitmap;mediaBytes[file]=data;tree.Add(picture);RefreshSlide();selectedShape=picture;
 }
 void ResizeShape(double horizontal,double vertical){
  if(selectedShape==null)return;
  var extent=Desc(Desc(selectedShape,"xfrm"),"ext");if(extent==null){hint.Text="This placeholder inherits its size from the slide layout.";return;}
  var keep=selectedShape;
  extent.SetAttributeValue("cx",Math.Max(95250,Math.Min(50000000,(int)(Num(extent,"cx")*horizontal))));
  extent.SetAttributeValue("cy",Math.Max(95250,Math.Min(50000000,(int)(Num(extent,"cy")*vertical))));
  RefreshSlide();selectedShape=keep;
 }
 internal void AddNotes(){
  notes.Visibility=Visibility.Visible;
  if(noteBody!=null){notes.Focus();return;}
  var types=Part("[Content_Types].xml");
  if(types==null){hint.Text="Missing package types";return;}
  var filename=RelFile(ActiveSlide);XNamespace r="http://schemas.openxmlformats.org/package/2006/relationships";
  var rs=Part(filename);
  if(rs==null)rs=parts[filename]=new XDocument(new XElement(r+"Relationships"));
  if(rs.Root.Elements().Any(x=>Attr(x,"Type").EndsWith("/notesSlide"))){hint.Text="This slide has an unsupported notes layout.";return;}
  int n=1;while(Part("ppt/notesSlides/notesSlide"+n+".xml")!=null)n++;
  string file="ppt/notesSlides/notesSlide"+n+".xml";
  var p=parts[ActiveSlide].Root.Name.Namespace;
  var shape=new XElement(p+"sp",new XElement(p+"nvSpPr",new XElement(p+"cNvPr",new XAttribute("id",2),new XAttribute("name","Notes")),new XElement(p+"cNvSpPr"),new XElement(p+"nvPr",new XElement(p+"ph",new XAttribute("type","body"),new XAttribute("idx",1)))),new XElement(p+"spPr"),new XElement(p+"txBody",new XElement(a+"bodyPr"),new XElement(a+"lstStyle"),new XElement(a+"p")));
  var tree=new XElement(p+"spTree",new XElement(p+"nvGrpSpPr",new XElement(p+"cNvPr",new XAttribute("id",1),new XAttribute("name","")),new XElement(p+"cNvGrpSpPr"),new XElement(p+"nvPr")),new XElement(p+"grpSpPr"),shape);
  parts[file]=new XDocument(new XElement(p+"notes",new XElement(p+"cSld",tree)));
  var back=new XElement(r+"Relationships",new XElement(r+"Relationship",new XAttribute("Id","rId1"),new XAttribute("Type",relns.NamespaceName+"/slide"),new XAttribute("Target","../slides/"+Path.GetFileName(ActiveSlide))));
  if(Part("ppt/notesMasters/notesMaster1.xml")!=null)back.Add(new XElement(r+"Relationship",new XAttribute("Id","rId2"),new XAttribute("Type",relns.NamespaceName+"/notesMaster"),new XAttribute("Target","../notesMasters/notesMaster1.xml")));
  parts["ppt/notesSlides/_rels/"+Path.GetFileName(file)+".rels"]=new XDocument(back);
  rs.Root.Add(new XElement(r+"Relationship",new XAttribute("Id","rId"+Guid.NewGuid().ToString("N")),new XAttribute("Type",relns.NamespaceName+"/notesSlide"),new XAttribute("Target","../notesSlides/"+Path.GetFileName(file))));
  types.Root.Add(new XElement(types.Root.Name.Namespace+"Override",new XAttribute("PartName","/"+file),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.presentationml.notesSlide+xml")));
  MarkEdited(file);ShowSlide(slide);notes.Focus();
 }
 void StyleShape(string name){
  if(selectedText==null||selectedShape==null)return;
  if(name=="Left"||name=="Center"||name=="Right"){
   foreach(var p in selectedShape.Descendants(a+"p"))Props(p,"pPr").SetAttributeValue("algn",name=="Left"?"l":name=="Right"?"r":"ctr");
  }else foreach(var r in selectedShape.Descendants(a+"r")){
   var rp=Props(r,"rPr");
   if(name=="A+"||name=="A−")rp.SetAttributeValue("sz",Math.Max(600,(int)Math.Round(selectedText.FontSize*75)+(name=="A+"?200:-200)));
   else{var k=name=="Bold"?"b":name=="Italic"?"i":"u";rp.SetAttributeValue(k,k=="u"?(Attr(rp,k)=="sng"?"none":"sng"):Attr(rp,k)=="1"?"0":"1");}
  }
  int i=canvas.Children.IndexOf(selectedText);RefreshSlide();if(i>=0&&i<canvas.Children.Count)canvas.Children[i].Focus();
 }
 internal void SetBackground(string color){
  var common=Child(parts[ActiveSlide].Root,"cSld");var ns=common.Name.Namespace;
  common.Elements(ns+"bg").Remove();
  common.AddFirst(new XElement(ns+"bg",new XElement(ns+"bgPr",new XElement(a+"solidFill",new XElement(a+"srgbClr",new XAttribute("val",color))))));
  RefreshSlide();
 }
 void SlideEffect(string name){
  var root=parts[ActiveSlide].Root;var ns=root.Name.Namespace;
  root.Elements(ns+"transition").Remove();
  if(name!="None"){
   var t=new XElement(ns+"transition",new XElement(ns+name.ToLowerInvariant()));
   var last=Child(root,"timing")??Child(root,"extLst");if(last!=null)last.AddBeforeSelf(t);else root.Add(t);
  }
  MarkEdited(ActiveSlide);hint.Text="Slide "+(slide+1)+"   •   Saved transition selection — "+name;
 }
 internal void Shape(string kind,bool text){
  var tree=Desc(parts[ActiveSlide].Root,"spTree");if(tree==null)return;
  var p=tree.Name.Namespace;int id=tree.Descendants(p+"cNvPr").Select(x=>Num(x,"id")).DefaultIfEmpty(1).Max()+1;
  var el=new XElement(p+"sp",new XElement(p+"nvSpPr",new XElement(p+"cNvPr",new XAttribute("id",id),new XAttribute("name","Shape "+id)),new XElement(p+"cNvSpPr"),new XElement(p+"nvPr")),
   new XElement(p+"spPr",new XElement(a+"xfrm",new XElement(a+"off",new XAttribute("x",900000),new XAttribute("y",850000)),new XElement(a+"ext",new XAttribute("cx",text?3400000:1800000),new XAttribute("cy",text?700000:1250000))),
   new XElement(a+"prstGeom",new XAttribute("prst",kind),new XElement(a+"avLst")),text?new XElement(a+"noFill"):new XElement(a+"solidFill",new XElement(a+"srgbClr",new XAttribute("val","5985CD")))),
   new XElement(p+"txBody",new XElement(a+"bodyPr"),new XElement(a+"lstStyle"),new XElement(a+"p",new XElement(a+"r",new XElement(a+"rPr",new XAttribute("sz",2200)),new XElement(a+"t",text?"Text":"")))));
  tree.Add(el);RefreshSlide();var tb=canvas.Children[canvas.Children.Count-1] as TextBox;if(tb!=null){tb.Focus();tb.SelectAll();}
 }
 internal void MoveSlide(int direction){
  int to=slide+direction;if(to<0||to>=deck.Count)return;
  var item=ids.Elements().ElementAt(slide);var target=ids.Elements().ElementAt(to);item.Remove();if(direction<0)target.AddBeforeSelf(item);else target.AddAfterSelf(item);
  var file=ActiveSlide;deck.RemoveAt(slide);deck.Insert(to,file);MarkEdited(file);Thumbnails(to);
 }
 internal void DeleteSlide(){
  if(deck.Count<=1){hint.Text="A presentation must keep at least one slide.";return;}
  string file=ActiveSlide;
  var idEl=ids.Elements().ElementAt(slide);
  string rid=(string)idEl.Attribute(relns+"id");
  idEl.Remove();
  if(links!=null&&!string.IsNullOrEmpty(rid)){
   var relEl=links.Root.Elements().FirstOrDefault(x=>Attr(x,"Id")==rid);
   if(relEl!=null)relEl.Remove();
  }
  var types=parts["[Content_Types].xml"].Root;
  var overrideEl=types.Elements().FirstOrDefault(x=>Attr(x,"PartName")=="/"+file);
  if(overrideEl!=null)overrideEl.Remove();
  parts.Remove(file);removedParts.Add(file);
  if(parts.Remove(RelFile(file)))removedParts.Add(RelFile(file));
  deck.RemoveAt(slide);
  MarkEdited("ppt/presentation.xml");MarkEdited("ppt/_rels/presentation.xml.rels");MarkEdited("[Content_Types].xml");
  int next=Math.Min(slide,deck.Count-1);
  Thumbnails(next);
  hint.Text="Slide deleted. "+deck.Count+" remaining.";
 }
 internal void AddSlide(bool duplicate){
  int n=1;while(parts.ContainsKey("ppt/slides/slide"+n+".xml"))n++;
  string file="ppt/slides/slide"+n+".xml",rid="rId"+Guid.NewGuid().ToString("N");
  var copy=new XDocument(parts[ActiveSlide]);var tree=Desc(copy.Root,"spTree");var p=tree.Name.Namespace;
  if(!duplicate){copy.Root.Elements().Where(x=>Name(x)=="extLst").Remove();tree.Elements().Where(x=>Name(x)!="nvGrpSpPr"&&Name(x)!="grpSpPr").Remove();copy.Root.Elements().Where(x=>Name(x)=="transition"||Name(x)=="timing").Remove();}
  var old=Part(RelFile(ActiveSlide));
  if(old!=null){
   var rs=new XDocument(old);rs.Root.Elements().Where(x=>Attr(x,"Type").EndsWith("/notesSlide")||Attr(x,"Type").EndsWith("/comments")||(!duplicate&&!Attr(x,"Type").EndsWith("/slideLayout"))).Remove();parts[RelFile(file)]=rs;
  }
  parts[file]=copy;
  var types=parts["[Content_Types].xml"].Root;
  types.Add(new XElement(types.Name.Namespace+"Override",new XAttribute("PartName","/"+file),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.presentationml.slide+xml")));
  links.Root.Add(new XElement(links.Root.Name.Namespace+"Relationship",new XAttribute("Id",rid),new XAttribute("Type",relns.NamespaceName+"/slide"),new XAttribute("Target","slides/slide"+n+".xml")));
  int id=ids.Elements().Max(x=>Num(x,"id"))+1;
  ids.Elements().ElementAt(slide).AddAfterSelf(new XElement(p+"sldId",new XAttribute("id",id),new XAttribute(relns+"id",rid)));
  deck.Insert(slide+1,file);MarkEdited(file);Thumbnails(slide+1);
 }
 void Present(){
  var w=new Window{Owner=Window.GetWindow(this),WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,WindowState=WindowState.Maximized,Background=Brushes.Black};
  var view=new Viewbox();w.Content=view;int i=slide;
  var frame=new Grid{Width=sw,Height=sh,ClipToBounds=true};view.Child=frame;
  Action<int> go=d=>{
   i=Math.Max(0,i+d);if(i>=deck.Count){w.Close();return;}
   var old=frame.Children.Count>0?frame.Children[frame.Children.Count-1] as Canvas:null;
   frame.Children.Clear();var next=RenderSlide(i,false);
   var transition=Child(parts[deck[i]].Root,"transition");
   var kind=transition==null?"":transition.Elements().Select(Name).FirstOrDefault();
   if(d<=0||old==null||!Equals(TryFindResource("Motion"),true)||!new[]{"fade","push","wipe"}.Contains(kind)){frame.Children.Add(next);return;}
   old.RenderTransform=Transform.Identity;old.Opacity=1;old.Clip=null;
   frame.Children.Add(old);frame.Children.Add(next);
   var duration=TimeSpan.FromMilliseconds(410);
   var easing=new CubicEase{EasingMode=EasingMode.EaseInOut};
   var anim=new DoubleAnimation(0,1,duration){EasingFunction=easing,FillBehavior=FillBehavior.Stop};
   anim.Completed+=(sender,args)=>frame.Children.Remove(old);
   if(kind=="fade")next.BeginAnimation(UIElement.OpacityProperty,anim);
   else if(kind=="push"){
    var incoming=new TranslateTransform();var outgoing=new TranslateTransform();
    next.RenderTransform=incoming;old.RenderTransform=outgoing;
    anim.From=sw;anim.To=0;incoming.BeginAnimation(TranslateTransform.XProperty,anim);
    outgoing.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,-sw,duration){EasingFunction=easing});
   }else{
    var clip=new RectangleGeometry(new Rect(0,0,sw,sh));next.Clip=clip;
    var scale=new ScaleTransform(1,1);clip.Transform=scale;
    scale.BeginAnimation(ScaleTransform.ScaleXProperty,anim);
   }
  };
  w.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)w.Close();else if(e.Key==Key.Space||e.Key==Key.Right||e.Key==Key.PageDown)go(1);else if(e.Key==Key.Left||e.Key==Key.PageUp)go(-1);};
  w.MouseLeftButtonDown+=(s,e)=>go(1);go(0);w.ShowDialog();
 }
}
