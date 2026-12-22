using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;

class Export {
 public int Quality,Limit;
 bool searchable;
 BitmapSource Resize(BitmapSource image){
  int edge=Math.Max(image.PixelWidth,image.PixelHeight);
  if(Limit<=0 || edge<=Limit)return image;
  double factor=Limit/(double)edge;
  return new TransformedBitmap(image,new ScaleTransform(factor,factor));
 }
 Stream output;
 List<long> offsets=new List<long>();
 void Write(string text){
  byte[] bytes=Encoding.ASCII.GetBytes(text);
  output.Write(bytes,0,bytes.Length);
 }
 void Object(string body){
  offsets.Add(output.Position);
  Write(offsets.Count+" 0 obj\n"+body+"\n");
 }
 public static void Encode(BitmapSource image, Stream stream, BitmapEncoder encoder){
  if(encoder is JpegBitmapEncoder){
   var canvas=new DrawingVisual();
   var bounds=new Rect(0,0,image.PixelWidth,image.PixelHeight);
   using(var draw=canvas.RenderOpen()){
    draw.DrawRectangle(Brushes.White,null,bounds);
    draw.DrawImage(image,bounds);
   }
   var flat=new RenderTargetBitmap(image.PixelWidth,image.PixelHeight,96,96,PixelFormats.Pbgra32);
   flat.Render(canvas);
   image=flat;
  }
  encoder.Frames.Add(BitmapFrame.Create(image));
  encoder.Save(stream);
 }
 public async Task Save(List<Page> pages,string path,string format){
  using(output=new FileStream(path,FileMode.CreateNew,FileAccess.Write)){
   searchable=format=="ocr";
   if(searchable)format="pdf";
   if(format=="pdf" && !searchable && Quality==0 && pages.Exists(p=>p.Index>=0)){await Pdf.Combine(pages,output);return;}
   if(format=="webp"||format=="avif"){
    Modern.Encode(Resize(await pages[0].Render(0)),output,format,Quality);return;
   }
   if(format!="pdf"){
    BitmapEncoder encoder=new PngBitmapEncoder();
    if(format=="bmp")encoder=new BmpBitmapEncoder();
    if(format=="tif")encoder=new TiffBitmapEncoder();
    if(format=="jpg") encoder=new JpegBitmapEncoder{QualityLevel=Quality==0?95:Quality};
    Encode(Resize(await pages[0].Render(0)),output,encoder);
    return;
   }
   await Raster(pages,output);
  }
 }
 public async Task Raster(List<Page> pages,Stream target){
   output=target;
   Write("%PDF-1.4\n");
   Object("<< /Type /Catalog /Pages 2 0 R >>\nendobj");
   var kids=new StringBuilder();
   for(int i=0;i<pages.Count;i++) kids.Append((3+i*3)+" 0 R ");
   Object("<< /Type /Pages /Count "+pages.Count+" /Kids ["+kids+"] >>\nendobj");
   foreach(var page in pages){
    var image=Resize(await page.Render(0));
    int w=image.PixelWidth,h=image.PixelHeight;
    double scale=(page.PageEdge>0?page.PageEdge:792.0)/Math.Max(w,h);
    string width=Math.Max(1,Math.Round(w*scale)).ToString();
    string height=Math.Max(1,Math.Round(h*scale)).ToString();
    int id=offsets.Count+1;
    string font=searchable?"/Font << /OCR << /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding /WinAnsiEncoding >> >> ":"";
    Object("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 "+width+" "+height+"] /Resources << "+font+"/XObject << /Photo "+(id+2)+" 0 R >> >> /Contents "+(id+1)+" 0 R >>\nendobj");
    string commands="q "+width+" 0 0 "+height+" 0 0 cm /Photo Do Q\n";
    if(searchable)commands+=await Recognition.Layer(image,width,height);
    Object("<< /Length "+commands.Length+" >>\nstream\n"+commands+"endstream\nendobj");
    using(var buffer=new MemoryStream()){
     Encode(image,buffer,new JpegBitmapEncoder{QualityLevel=Quality==0?95:Quality});
     Object("<< /Type /XObject /Subtype /Image /Width "+w+" /Height "+h+" /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length "+buffer.Length+" >>\nstream");
     buffer.WriteTo(output);
     Write("\nendstream\nendobj\n");
    }
   }
   long start=output.Position;
   Write("xref\n0 "+(offsets.Count+1)+"\n0000000000 65535 f \n");
   foreach(long offset in offsets) Write(offset.ToString("D10")+" 00000 n \n");
   Write("trailer\n<< /Size "+(offsets.Count+1)+" /Root 1 0 R >>\nstartxref\n"+start+"\n%%EOF\n");
 } 
}




