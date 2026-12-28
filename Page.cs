using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Media;
class Edit {
 public string Kind,Text;
 public double[] Stroke;
 public double X,Y,W,H;
}
class Page {
 public System.Collections.Generic.List<Edit> Edits=new System.Collections.Generic.List<Edit>();
 public bool HasEdits {get{return Edits.Count>0;}}
 BitmapSource Apply(BitmapSource image,Edit edit){
  int w=image.PixelWidth,h=image.PixelHeight;
  if(edit.Kind=="Vertical")return new TransformedBitmap(image,new ScaleTransform(1,-1));
  if(edit.Kind=="Adjust")return Modern.Apply(image,edit.Text);
  if(edit.Kind=="Rotate")return new TransformedBitmap(image,new RotateTransform(90));
  if(edit.Kind=="Mirror")return new TransformedBitmap(image,new ScaleTransform(-1,1));
  if(edit.Kind=="Grayscale")return new FormatConvertedBitmap(image,PixelFormats.Gray8,null,0);
  int x=Math.Min(w-1,(int)(edit.X*w)),y=Math.Min(h-1,(int)(edit.Y*h));
  int width=Math.Min(w-x,Math.Max(1,(int)(edit.W*w)));
  int height=Math.Min(h-y,Math.Max(1,(int)(edit.H*h)));
  if(edit.Kind=="Crop")return new CroppedBitmap(image,new System.Windows.Int32Rect(x,y,width,height));
  var visual=new DrawingVisual();
  using(var draw=visual.RenderOpen()){
   draw.DrawImage(image,new System.Windows.Rect(0,0,w,h));
   if(edit.Kind=="Redact"){
    draw.DrawRectangle(Brushes.Black,null,new System.Windows.Rect(Math.Max(0,x-2),Math.Max(0,y-2),width+5,height+5));
   }
   else if(edit.Kind=="Pen"){
    var pen=new Pen(Brushes.DarkBlue,Math.Max(1,w*.0025)){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
    var line=edit.Stroke;
    for(int i=2;i<line.Length;i+=2)draw.DrawLine(pen,new System.Windows.Point(line[i-2]*w,line[i-1]*h),new System.Windows.Point(line[i]*w,line[i+1]*h));
   }
   else if(edit.Kind=="Highlight")draw.DrawRectangle(new SolidColorBrush(Color.FromArgb(105,255,215,0)),null,new System.Windows.Rect(x,y,width,height));
   else{
    var text=new FormattedText(edit.Text,System.Globalization.CultureInfo.CurrentCulture,System.Windows.FlowDirection.LeftToRight,new Typeface("Segoe UI"),Math.Max(1,w*.027),Brushes.DarkBlue,1.0);
    draw.DrawText(text,new System.Windows.Point(x,y));
   }
  }
  var result=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
  result.Render(visual);
  return result;
 }
 [System.Web.Script.Serialization.ScriptIgnore] public double PageEdge;
 public string FileName,OfficeText,Section;
 public int Index, Turns,Frame;
 public override string ToString(){return Section??Path.GetFileName(FileName)+(Index<0?"":"  ·  "+(Index+1));}
 public Task<BitmapSource> Render(int size){
  BitmapSource image;
  if(OfficeText!=null)image=Office.Render(this);
  else if(Index<0&&Modern.Handles(FileName))image=Modern.Read(FileName,Frame);
  else if(Index<0){
   FileSafety.Limit(FileName,256L*1048576);
   using(var input=File.OpenRead(FileName)){
    FileSafety.Raster(input);
    var bmp=new BitmapImage();
    bmp.BeginInit(); bmp.StreamSource=input; bmp.CacheOption=BitmapCacheOption.OnLoad;
    
    bmp.EndInit(); bmp.Freeze(); image=bmp;
   }
  }else{
   image=Pdf.Render(this,size);
  }
  if(Turns!=0) image=new TransformedBitmap(image,new RotateTransform(90*Turns));
  foreach(var edit in Edits)image=Apply(image,edit);
  image.Freeze(); return Task.FromResult(image);
 }
}










