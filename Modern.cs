using System;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Threading.Tasks;
using ImageMagick;

static class Modern {
 // Configure once, before any decoder starts. Never raise thread limits during a decode.
 static Modern(){
  ResourceLimits.Width=32768;
  ResourceLimits.Height=32768;
  ResourceLimits.ListLength=600;
  ResourceLimits.Memory=512UL*1048576;
  ResourceLimits.Disk=1024UL*1048576;
  ResourceLimits.MaxMemoryRequest=512UL*1048576;
  ResourceLimits.MaxProfileSize=16UL*1048576;
 }
 public static bool Handles(string file){return "svg webp heic heif avif tif tiff psd ico dng cr2 nef arw orf rw2 jp2 qoi tga".Split(' ').Contains(Conversion.Extension(file));}
 public static int TiffCount(string file){
  using(var s=File.OpenRead(file)){
   int count=new TiffBitmapDecoder(s,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames.Count;
   if(count>1000)throw new IOException("Too many TIFF pages.");return count;
  }
 }
 static BitmapSource Bitmap(MagickImage m){
  using(var s=new MemoryStream(m.ToByteArray(MagickFormat.Png))){
   var frame=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);frame.Freeze();return frame;
  }
 }
 static MagickImage Load(BitmapSource image){
  using(var s=new MemoryStream()){Export.Encode(image,s,new PngBitmapEncoder());return new MagickImage(s.ToArray(),MagickFormat.Png);}
 }
 public static BitmapSource Read(string file,int frame){
  FileSafety.Limit(file,256L*1048576);
  string ext=Conversion.Extension(file);
  if(ext=="tif"||ext=="tiff"){
   using(var s=File.OpenRead(file)){FileSafety.Raster(s);var bmp=new TiffBitmapDecoder(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[frame];bmp.Freeze();return bmp;}
  }
  if(ext=="svg"&&new FileInfo(file).Length>8000000)throw new IOException("SVG exceeds the 8 MB preview limit.");
  var data=File.ReadAllBytes(file);
  if(ext=="svg"){
   var settings=new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8000000};
   using(var scan=System.Xml.XmlReader.Create(new MemoryStream(data),settings)){
    int elements=0;
    while(scan.Read()){
     if(scan.Depth>128||(scan.NodeType==System.Xml.XmlNodeType.Element&&++elements>100000))
      throw new IOException("SVG exceeds the drawing complexity limit.");
    }
   }
   using(var reader=System.Xml.XmlReader.Create(new MemoryStream(data),settings)){
    var svg=System.Xml.Linq.XElement.Load(reader);
    if(svg.Name.LocalName!="svg")throw new IOException("Invalid SVG");
    foreach(var n in svg.DescendantsAndSelf()){
     if(!("svg g path rect circle ellipse line polygon polyline defs linearGradient radialGradient stop text tspan title desc clipPath".Split(' ').Contains(n.Name.LocalName)))throw new IOException("Only self-contained SVG shapes and text are supported.");
     foreach(var attr in n.Attributes())if(attr.Name.LocalName=="href"||attr.Name.LocalName=="base"||attr.Name.LocalName=="style"||attr.Value.Contains("\\")||attr.Value.Contains("@")||attr.Value.Contains("(")&&!System.Text.RegularExpressions.Regex.IsMatch(attr.Value,@"^(url\(#[\w-]+\)|((translate|rotate|matrix|scale|rgb)\([0-9.eE,% +\-]+\)\s*)+)$",System.Text.RegularExpressions.RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(150)))throw new IOException("Unsupported SVG reference or style.");
    }
    return LocalRender.Svg(System.Text.Encoding.UTF8.GetBytes(svg.ToString()));
   }
  }
  MagickFormat fmt;
  switch(ext){
   case "webp":fmt=MagickFormat.WebP;break;case "avif":fmt=MagickFormat.Avif;break;
   case "psd":fmt=MagickFormat.Psd;break;case "ico":fmt=MagickFormat.Ico;break;
   case "dng":fmt=MagickFormat.Dng;break;case "cr2":fmt=MagickFormat.Cr2;break;
   case "nef":fmt=MagickFormat.Nef;break;case "arw":fmt=MagickFormat.Arw;break;
   case "orf":fmt=MagickFormat.Orf;break;case "rw2":fmt=MagickFormat.Rw2;break;
   case "jp2":fmt=MagickFormat.Jp2;break;case "qoi":fmt=MagickFormat.Qoi;break;
   case "tga":fmt=MagickFormat.Tga;break;case "heic":case "heif":fmt=MagickFormat.Heic;break;
   default:throw new IOException("Unsupported image format.");
  }
  using(var probe=new MagickImage()){
   // The legacy framework compiler cannot bind the nullable settings overload directly.
   var ping=typeof(MagickImage).GetMethod("Ping",new[]{typeof(byte[]),typeof(MagickReadSettings)});
   ping.Invoke(probe,new object[]{data,new MagickReadSettings{Format=fmt}});
   FileSafety.Pixels(probe.Width,probe.Height);
  }
  using(var m=new MagickImage(data,fmt)){
   FileSafety.Pixels(m.Width,m.Height);m.AutoOrient();return Bitmap(m);
  }
 }
 public static void Encode(BitmapSource image,Stream output,string format,int quality){
  using(var m=Load(image)){
   m.Quality=(uint)(quality==0?90:quality);
   if(format=="webp"&&quality>=96)((dynamic)m).Settings.SetDefine(MagickFormat.WebP,"lossless","true");
   m.Write(output,format=="webp"?MagickFormat.WebP:MagickFormat.Avif);
  }
 }
 public static BitmapSource Apply(BitmapSource image,string mode){
  using(var m=Load(image)){
   switch(mode){
    case "Half":m.Resize(new Percentage(50));break;
    case "Sharp":m.Sharpen(0,1);break;
    case "Blur":m.Blur(0,3);break;
    case "Color":m.Modulate(new Percentage(100),new Percentage(125));break;
    case "Contrast":m.Contrast();break;
    default:m.Modulate(new Percentage(mode=="Bright"?115:85));break;
   }
   return Bitmap(m);
  }
 }
 public static List<Tuple<BitmapSource,int>> Animation(string path){
  var result=new List<Tuple<BitmapSource,int>>();
  using(var frames=new MagickImageCollection()){
   FileSafety.Limit(path,128L*1048576);
   var bytes=File.ReadAllBytes(path);
   var header=System.Text.Encoding.ASCII.GetString(bytes,0,Math.Min(bytes.Length,6));
   if(header!="GIF87a"&&header!="GIF89a")throw new IOException("Expected a GIF animation.");
   if(bytes.Length<10||(long)BitConverter.ToUInt16(bytes,6)*BitConverter.ToUInt16(bytes,8)>17500000)throw new IOException("Invalid or oversized GIF.");
   var ping=typeof(MagickImageCollection).GetMethod("Ping",new[]{typeof(byte[]),typeof(MagickReadSettings)});
   ping.Invoke(frames,new object[]{bytes,new MagickReadSettings{Format=MagickFormat.Gif}});
   if(frames.Count>600||(long)BitConverter.ToUInt16(bytes,6)*BitConverter.ToUInt16(bytes,8)*frames.Count>35000000)throw new IOException("GIF too large for animation preview.");
   frames.Clear();
   frames.Read(bytes,MagickFormat.Gif);
   if(frames.Count<2)throw new IOException("Single-frame GIF.");
   var sequence=((System.Collections.IEnumerable)frames).Cast<MagickImage>();var first=sequence.First();
   if(frames.Count>600||(long)Math.Max(first.Width,(uint)((dynamic)first).Page.Width)*Math.Max(first.Height,(uint)((dynamic)first).Page.Height)*frames.Count>35000000)throw new IOException("GIF too large for animation preview.");
   frames.Coalesce();
   foreach(var f in sequence)result.Add(Tuple.Create(Bitmap((MagickImage)f),Math.Max(20,(int)f.AnimationDelay*10)));
  }
  return result;
 }
}
partial class Studio{
 int playVersion;
 bool animating;
 void Adjust(string mode){Apply(new Edit{Kind="Adjust",Text=mode});}
 void StopAnimation(){playVersion++;animating=false;Button("Animate").Content="Play GIF";}
 async void ToggleAnimation(){
  if(animating){Display();return;}
  var page=Current;if(page==null)return;
  if(page.HasEdits||page.Turns!=0){Status("Animation preview requires an unedited GIF.");return;}
  int id=++playVersion;animating=true;Button("Animate").Content="Stop GIF";
  try{
   var frames=await Task.Run(()=>Modern.Animation(page.FileName));
   for(int i=0;id==playVersion;i=(i+1)%frames.Count){preview.Source=frames[i].Item1;Resize();await Task.Delay(frames[i].Item2);}
  }catch(Exception ex){if(id==playVersion){StopAnimation();Status(ex.Message);}}
 }
}




