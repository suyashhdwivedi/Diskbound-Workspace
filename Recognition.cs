using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

static class Recognition {
 public static async Task<string> Read(BitmapSource source){
  return (await Recognize(source)).Text;
 }
 static double Scale(BitmapSource source){
  return Math.Min(1.0, Math.Min(3200.0,OcrEngine.MaxImageDimension)/Math.Max(source.PixelWidth,source.PixelHeight));
 }
 public static async Task<string> Layer(BitmapSource source,string width,string height){
  var result=await Recognize(source);
  double scale=Scale(source);
  double sx=double.Parse(width)/(source.PixelWidth*scale);
  double sy=double.Parse(height)/(source.PixelHeight*scale);
  var layer=new System.Text.StringBuilder();
  var encoding=System.Text.Encoding.GetEncoding(1252, System.Text.EncoderFallback.ExceptionFallback,System.Text.DecoderFallback.ExceptionFallback);
  foreach(var line in result.Lines){
   foreach(var word in line.Words){
    var box=word.BoundingRect;
    if(string.IsNullOrWhiteSpace(word.Text))continue;
    byte[] bytes;
    try{bytes=encoding.GetBytes(word.Text);}catch(System.Text.EncoderFallbackException){throw new InvalidOperationException("OCR found characters outside Western European text. Use text export for this page.");}
    string hex=BitConverter.ToString(bytes).Replace("-","");
    layer.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,
     "BT /OCR 1 Tf 3 Tr {0:F3} 0 0 {1:F3} {2:F3} {3:F3} Tm <{4}> Tj ET\n",
     box.Width*sx/(bytes.Length*.6),box.Height*sy,box.X*sx,double.Parse(height)-(box.Y+box.Height*.85)*sy,hex);
   }
  }
  return layer.ToString();
 }
 static async Task<OcrResult> Recognize(BitmapSource source){
  var engine=OcrEngine.TryCreateFromUserProfileLanguages();
  if(engine==null)throw new InvalidOperationException("Install an OCR language in Windows language settings to read scans.");
  double factor=Scale(source);
  if(factor<1)source=new TransformedBitmap(source,new ScaleTransform(factor,factor));
  var pixels=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
  int width=pixels.PixelWidth,height=pixels.PixelHeight;
  var bytes=new byte[width*height*4];
  pixels.CopyPixels(bytes,width*4,0);
  using(var data=new DataWriter()){
   data.WriteBytes(bytes);
   using(var bitmap=SoftwareBitmap.CreateCopyFromBuffer(data.DetachBuffer(),BitmapPixelFormat.Bgra8,width,height,BitmapAlphaMode.Ignore)){
    var pending=engine.RecognizeAsync(bitmap);
    // Framework WinRT extensions reference a unified metadata assembly.
    var bridge=typeof(WindowsRuntimeSystemExtensions).GetMethods().Single(m=>m.Name=="AsTask" && m.GetParameters().Length==1 && m.GetParameters()[0].ParameterType.Name=="IAsyncOperation`1");
    var task=(Task<OcrResult>)bridge.MakeGenericMethod(typeof(OcrResult)).Invoke(null,new object[]{pending});
    var result=await task;
    return result;
   }
  }
 }
}

