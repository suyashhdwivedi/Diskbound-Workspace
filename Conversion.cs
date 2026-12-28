using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;

// One job owns its temporary files. Publish only a complete output with a new name.
static class Conversion {
 internal const string Images="*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.webp;*.avif;*.heic;*.heif;*.svg;*.psd;*.ico;*.dng;*.cr2;*.nef;*.arw;*.orf;*.rw2;*.jp2;*.qoi;*.tga";
 internal const string Filter="Supported files|"+Player.Extensions+";"+Images+";"+DocumentConvert.Extensions+"|Documents|"+DocumentConvert.Extensions+"|Media|"+Player.Extensions+"|Images|"+Images;
 static readonly string[] video={"MP4","MOV","MKV","WEBM"};
 static readonly string[] audio={"MP3","M4A","WAV","FLAC","OGG","OPUS","AAC"};
 static readonly string[] still={"PNG","JPG","WEBP","AVIF","BMP","TIF","PDF"};
 internal static string ToolPath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ffmpeg","ffmpeg.exe");}}
 static readonly Dictionary<string,string> Readers=new Dictionary<string,string>{
  {"mp4","mov"},{"mov","mov"},{"m4v","mov"},{"m4a","mov"},{"webm","matroska"},{"mkv","matroska"},
  {"wmv","asf"},{"avi","avi"},{"flv","flv"},{"mpeg","mpeg"},{"mpg","mpeg"},{"ts","mpegts"},
  {"mp3","mp3"},{"wav","wav"},{"aac","aac"},{"flac","flac"},{"ogg","ogg"},{"opus","ogg"},
  {"jpg","jpeg_pipe"},{"jpeg","jpeg_pipe"},{"png","png_pipe"},{"bmp","bmp_pipe"},{"tif","tiff_pipe"},
  {"tiff","tiff_pipe"},{"gif","gif"},{"webp","webp_pipe"}
 };
 internal static string Extension(string file){return Path.GetExtension(file).TrimStart('.').ToLowerInvariant();}
 internal static bool Picture(string file){return Images.Split(';').Contains("*."+Extension(file));}
 internal static bool Document(string file){return DocumentConvert.Handles(file);}
 internal static int Category(string file){return Picture(file)?1:Document(file)?2:Readers.ContainsKey(Extension(file))?0:-1;}
 internal static bool Accepts(string file){return Category(file)>=0;}
 internal static string OutputExtension(string target){return Document(target=="DOCX (OCR)"?"a.pdf":"a."+target.ToLowerInvariant())&&target!="PDF"?DocumentConvert.OutputExtension(target):"."+target.ToLowerInvariant();}
 internal static string[] Targets(IEnumerable<string> items){
  var list=items.ToList();
  if(list.Count==0||list.Any(f=>!Accepts(f)))return new string[0];
  int cat=Category(list[0]);
  if(list.Any(f=>Category(f)!=cat))return new string[0];
  if(cat==1)return still;
  if(cat==2){
   IEnumerable<string> common=DocumentConvert.TargetsFor(list[0]);
   foreach(var f in list.Skip(1))common=common.Intersect(DocumentConvert.TargetsFor(f));
   return common.ToArray();
  }
  return list.Any(f=>"mp3 wav aac m4a flac ogg opus".Split(' ').Contains(Extension(f)))?audio:video.Concat(audio).ToArray();
 }
 internal static string Explain(string output){
  if(new[]{"DOCX","DOCX (OCR)","ODT","ODS","ODP","XLSX","PPTX","CSV","RTF","TXT"}.Contains(output))
   return DocumentConvert.Explain(output);
  switch(output){
   case "WEBM":return "VP9 video and Opus audio. Encoding can take longer.";
   case "MP4":case "MOV":case "MKV":return "H.264 video and AAC audio. Keeps the original frame size.";
   case "PDF":return "Layout-preserving PDF copy rendered locally on this computer.";
   case "AVIF":return "Still AVIF. Higher quality takes longer to encode.";
   case "WEBP":return "Still WebP. Choose High for lossless encoding.";
   case "JPG":return "JPEG uses a white background for transparent areas.";
   case "PNG":case "TIF":case "BMP":return "Original image dimensions. Animated and multipage inputs use the first frame.";
   case "WAV":case "FLAC":return "Lossless audio encoding. Video inputs export their first audio track.";
   default:return "Audio only. Video inputs export their first audio track.";
  }
 }
 internal static bool CanCopy(string fmt){return video.Contains(fmt);}
 internal static bool QualityApplies(string fmt){return !new[]{"WAV","FLAC","BMP","TIF","PNG","DOCX","DOCX (OCR)","ODT","ODS","ODP","XLSX","PPTX","CSV","RTF","TXT"}.Contains(fmt);}
 static string Quote(string name){
  if(name.IndexOfAny(new[]{'"','\r','\n','\0'})>=0)throw new IOException("Invalid file name.");
  return "\""+name+"\"";
 }
 static string Local(string name){
  var path=Path.GetFullPath(name);
  if(path.StartsWith(@"\\")||new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network)throw new IOException("Choose a local drive.");
  return path;
 }
 static string MediaArguments(string file,string output,string target,int preset){
  var input=Extension(file);
  string bitrate=new[]{"96k","160k","256k"}[Math.Min(preset,2)];
  string options="-hide_banner -nostats -nostdin -n -progress pipe:1 -protocol_whitelist file,pipe -threads 3 -f "+Readers[input]+" -i "+Quote(file)+" -map_metadata -1 -map_chapters -1 -sn -dn ";
  if(Picture(file)){
   options+="-map 0:v:0 -frames:v 1 -an ";
   if(target=="WEBP")options+="-c:v libwebp "+(preset==2?"-lossless 1 ":"-quality "+(preset==0?64:84)+" ")+"-f webp ";
   else options+="-c:v png -f image2 -update 1 ";
  }else if(video.Contains(target)){
   if(preset==3)return options+"-map 0:V:0 -map 0:a:0? -c copy "+Quote(output);
   options+="-map 0:V:0 -map 0:a:0? -vf pad=ceil(iw/2)*2:ceil(ih/2)*2,format=yuv420p -threads 4 ";
   if(target=="WEBM")options+="-c:v libvpx-vp9 -deadline good -cpu-used 4 -row-mt 1 -crf "+new[]{39,32,25}[preset]+" -b:v 0 -c:a libopus ";
   else options+="-c:v libx264 -preset veryfast -crf "+new[]{28,22,17}[preset]+" -c:a aac "+(target=="MKV"?"":"-movflags +faststart ");
   options+="-ac 2 -b:a "+bitrate+" ";
  }else{
   options+="-map 0:a:0 -vn ";
   switch(target){
    case "WAV":options+="-c:a pcm_s24le ";break;
    case "FLAC":options+="-c:a flac ";break;
    case "MP3":options+="-c:a libmp3lame -ac 2 -b:a "+bitrate+" ";break;
    case "OPUS":options+="-c:a libopus -ac 2 -b:a "+bitrate+" ";break;
    case "OGG":options+="-c:a libvorbis -ac 2 -q:a "+new[]{2,5,8}[preset]+" ";break;
    case "M4A":case "AAC":options+="-c:a aac -ac 2 -b:a "+bitrate+" ";break;
    default:throw new InvalidOperationException("Unsupported target.");
   }
  }
  return options+Quote(output);
 }
 // Run in a background task. Both pipes must be drained while FFmpeg is running.
 static void Execute(string file,string target,string temp,int quality,Action<int> report,CancellationToken token){
  bool native=Picture(file);
  string exe=native?typeof(Studio).Assembly.Location:ToolPath;
  if(!File.Exists(exe))throw new IOException("FFmpeg missing. Extract the complete Windows ZIP.");
  var start=new ProcessStartInfo(exe,native?"--export":MediaArguments(file,temp,target,quality)){
   WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,
   RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
  };
  start.EnvironmentVariables.Remove("FFREPORT");
  long duration=0;
  var log=new StringBuilder();
  using(var process=new Process{StartInfo=start}){
   process.ErrorDataReceived+=(s,e)=>{
    if(e.Data==null)return;
    if(e.Data.Contains("Duration:")){
     var m=Regex.Match(e.Data,@"Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)");
     double h,min,sec;
     if(m.Success&&double.TryParse(m.Groups[1].Value,out h)&&double.TryParse(m.Groups[2].Value,out min)&&double.TryParse(m.Groups[3].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out sec))
      Interlocked.Exchange(ref duration,(long)((h*3600+min*60+sec)*1000000));
    }
    if(log.Length>8192)log.Remove(0,4096);
    log.AppendLine(e.Data.Length>1000?e.Data.Substring(0,1000):e.Data);
   };
   token.ThrowIfCancellationRequested();
   start.EnvironmentVariables.Remove("FFREPORT");
   process.Start();
   using(var limits=new WorkerLimits(process,3600))
   try{
    using(token.Register(()=>{try{if(!process.HasExited)process.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}})){
     process.BeginErrorReadLine();
     if(native){
      string json=new JavaScriptSerializer().Serialize(new[]{new Page{Index=-1,FileName=file}});
      process.StandardInput.WriteLine(target.ToLowerInvariant());
      process.StandardInput.WriteLine(new[]{65,85,96}[quality]);
      process.StandardInput.WriteLine(0);
      foreach(string text in new[]{temp,json})process.StandardInput.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(text)));
     }
     process.StandardInput.Close();
     string line;int last=0;
     while((line=process.StandardOutput.ReadLine())!=null){
      long total=Interlocked.Read(ref duration),us;
      if(total<=0||!line.StartsWith("out_time_us=")||!long.TryParse(line.Substring(12),out us))continue;
      int percent=(int)Math.Min(99,us*100.0/total);
      if(percent>last){report(percent);last=percent;}
     }
     process.WaitForExit();
    }
   }finally{
    if(!process.HasExited){process.Kill();process.WaitForExit();}
   }
   token.ThrowIfCancellationRequested();
   if(process.ExitCode!=0||!File.Exists(temp)||new FileInfo(temp).Length==0){
    string msg=log.ToString();
    if(msg.Contains("matches no streams")||msg.Contains("does not contain any stream"))throw new IOException(video.Contains(target)?"No video track found.":"No audio track found.");
    if(msg.IndexOf("No space left",StringComparison.OrdinalIgnoreCase)>=0)throw new IOException("Not enough disk space.");
    if(msg.IndexOf("Permission denied",StringComparison.OrdinalIgnoreCase)>=0)throw new IOException("Cannot read or write this location.");
    if(quality==3)throw new IOException("Cannot copy these tracks. Choose Balanced to re-encode.");
    throw new IOException("Cannot decode or encode this file. Check the format and destination.");
   }
  }
 }
 internal static string Run(string source,string folder,string target,int quality,Action<int> report,CancellationToken token){
  token.ThrowIfCancellationRequested();
  string file=Local(source);
  if(!File.Exists(file))throw new IOException("Source file missing.");
  if(!Targets(new[]{file}).Contains(target)||quality<0||quality>(CanCopy(target)?3:2))throw new IOException("Invalid output settings.");
  string directory=Local(folder??Path.GetDirectoryName(file));
  if(!Directory.Exists(directory))throw new IOException("Destination folder missing.");
  string ext=Document(file)?DocumentConvert.OutputExtension(target):"."+target.ToLowerInvariant();
  string unique=Path.Combine(directory,".diskbound-"+Guid.NewGuid().ToString("N"));
  string temp=unique+ext,decoded=unique+"-frame.png";
  try{
   if(Document(file))DocumentConvert.Run(file,target,temp,report,token);
   else Execute(file,target,temp,quality,report,token);
   token.ThrowIfCancellationRequested();
   string stem=Path.Combine(directory,Path.GetFileNameWithoutExtension(source));
   for(int i=0;i<10000;i++){
    string result=stem+(i==0?"":" ("+i+")")+ext;
    token.ThrowIfCancellationRequested();
    try{File.Move(temp,result);return result;}
    catch(IOException){if(!File.Exists(result)&&!Directory.Exists(result))throw;}
   }
   throw new IOException("Too many files with this name.");
  }finally{
   if(File.Exists(temp))File.Delete(temp);
   if(File.Exists(decoded))File.Delete(decoded);
  }
 }
}




