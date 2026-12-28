using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

static class Pdf {
 const string Lib="pdfium.dll";
 [DllImport(Lib)] static extern void FPDF_InitLibrary();
 [DllImport(Lib)] static extern IntPtr FPDF_CreateNewDocument();
 [DllImport(Lib)] static extern IntPtr FPDF_LoadMemDocument64(IntPtr data,UIntPtr size,IntPtr password);
 [DllImport(Lib)] static extern void FPDF_CloseDocument(IntPtr doc);
 [DllImport(Lib)] static extern IntPtr FPDF_LoadPage(IntPtr doc,int index);
 [DllImport(Lib)] static extern void FPDF_ClosePage(IntPtr page);
 [DllImport(Lib)] static extern int FPDFPage_GetRotation(IntPtr page);
 [DllImport(Lib)] static extern void FPDFPage_SetRotation(IntPtr page,int angle);
 [DllImport(Lib)] static extern int FPDF_ImportPagesByIndex(IntPtr dest,IntPtr src,int[] indices,uint count,int index);
 [DllImport(Lib)] static extern IntPtr FPDFText_LoadPage(IntPtr page);
 [DllImport(Lib)] static extern int FPDFText_CountChars(IntPtr text);
 [DllImport(Lib)] static extern int FPDFText_GetText(IntPtr text,int start,int count,[Out] ushort[] buffer);
 [DllImport(Lib)] static extern void FPDFText_ClosePage(IntPtr text);
 delegate int WriteBlock(IntPtr sender,IntPtr data,uint length);
 [StructLayout(LayoutKind.Sequential)] struct Writer { public int version; public WriteBlock write; }
 [DllImport(Lib)] static extern int FPDF_SaveAsCopy(IntPtr doc,ref Writer writer,uint flags);
 static Pdf(){FPDF_InitLibrary();}
 sealed class Input: IDisposable {
  GCHandle memory;
  public IntPtr Doc;
  public Input(byte[] data){
   memory=GCHandle.Alloc(data,GCHandleType.Pinned);
   Doc=FPDF_LoadMemDocument64(memory.AddrOfPinnedObject(),(UIntPtr)data.Length,IntPtr.Zero);
   if(Doc==IntPtr.Zero){memory.Free();throw new IOException("Cannot read this PDF.");}
  }
  public void Dispose(){FPDF_CloseDocument(Doc);memory.Free();}
 }
 [DllImport(Lib)] static extern int FPDF_GetPageCount(IntPtr doc);
 [DllImport(Lib)] static extern double FPDF_GetPageWidth(IntPtr page);
 [DllImport(Lib)] static extern double FPDF_GetPageHeight(IntPtr page);
 [DllImport(Lib)] static extern IntPtr FPDFBitmap_Create(int w,int h,int alpha);
 [DllImport(Lib)] static extern void FPDFBitmap_Destroy(IntPtr bmp);
 [DllImport(Lib)] static extern void FPDFBitmap_FillRect(IntPtr bmp,int x,int y,int width,int height,uint color);
 [DllImport(Lib)] static extern IntPtr FPDFBitmap_GetBuffer(IntPtr bmp);
 [DllImport(Lib)] static extern int FPDFBitmap_GetStride(IntPtr bmp);
 [DllImport(Lib)] static extern void FPDF_RenderPageBitmap(IntPtr bmp,IntPtr page,int x,int y,int w,int h,int rotate,int flags);
 public static int Count(string file){
  lock(gate)using(var input=new Input(FileSafety.PdfBytes(file))){int pages=FPDF_GetPageCount(input.Doc);if(pages<1||pages>10000)throw new IOException("PDF page limit exceeded or invalid document.");return pages;}
 }
 public static System.Windows.Media.Imaging.BitmapSource Render(Page p,int size){
  lock(gate)using(var input=new Input(FileSafety.PdfBytes(p.FileName))){
   var page=FPDF_LoadPage(input.Doc,p.Index);
   if(page==IntPtr.Zero)throw new IOException("Unable to load PDF page.");
   try{
    double width=FPDF_GetPageWidth(page),height=FPDF_GetPageHeight(page);
    if(!(width>0 && height>0))throw new IOException("Invalid page dimensions");
    p.PageEdge=Math.Max(width,height);
    double scale=Math.Min(size==0?192.0/72:size/width,8000/Math.Max(width,height));
    int w=Math.Max(1,(int)Math.Round(width*scale)),h=Math.Max(1,(int)Math.Round(height*scale));
    var bmp=FPDFBitmap_Create(w,h,1);
    if(bmp==IntPtr.Zero)throw new IOException("Unable to allocate page.");
    try{
     FPDFBitmap_FillRect(bmp,0,0,w,h,0xffffffff);
     FPDF_RenderPageBitmap(bmp,page,0,0,w,h,0,1);
     int stride=FPDFBitmap_GetStride(bmp);
     return System.Windows.Media.Imaging.BitmapSource.Create(w,h,96,96,System.Windows.Media.PixelFormats.Bgra32,null,FPDFBitmap_GetBuffer(bmp),stride*h,stride);
    }finally{FPDFBitmap_Destroy(bmp);}
   }finally{FPDF_ClosePage(page);}
  }
 }
 static readonly object gate=new object();
 public static string Extract(Page[] pages){
  lock(gate){
   var output=new System.Text.StringBuilder();
   string file=null;
   Input input=null;
   try{
    foreach(var page in pages){
     if(page.Index<0)continue;
     if(file!=page.FileName){
      if(input!=null)input.Dispose();
      input=null;
      file=page.FileName;
      input=new Input(FileSafety.PdfBytes(file));
     }
     output.AppendLine(ReadPage(input,page.Index));
    }
   }finally{if(input!=null)input.Dispose();}
   return output.ToString();
  }
 }
 public static string Text(Page item){
  lock(gate){
   using(var input=new Input(FileSafety.PdfBytes(item.FileName)))return ReadPage(input,item.Index);
  }
 }
 static string ReadPage(Input input,int index){
    var page=FPDF_LoadPage(input.Doc,index);
    if(page==IntPtr.Zero)throw new IOException("Page unavailable");
    try{
     var text=FPDFText_LoadPage(page);
     if(text==IntPtr.Zero)return "";
     try{
      int n=FPDFText_CountChars(text);
      if(n<=0)return "";
      var buffer=new ushort[n+1];
      int count=FPDFText_GetText(text,0,n,buffer);
      return new string(Array.ConvertAll(buffer,c=>(char)c),0,Math.Max(0,count-1));
     }finally{FPDFText_ClosePage(text);}
    }finally{FPDF_ClosePage(page);}
 }
 public static async Task Combine(List<Page> pages,Stream output){
  IntPtr doc=FPDF_CreateNewDocument();
  var files=new Dictionary<string,Input>();
  try{
   for(int i=0;i<pages.Count;i++){
    Page p=pages[i];
    bool raster=p.Index<0 || p.HasEdits;
    Input input;
    if(raster){
     using(var memory=new MemoryStream()){
      await new Export().Raster(new List<Page>{p},memory);
      input=new Input(memory.ToArray());
     }
    }else if(!files.TryGetValue(p.FileName,out input)){
     input=new Input(FileSafety.PdfBytes(p.FileName));
     files.Add(p.FileName,input);
    }
    try{
     if(FPDF_ImportPagesByIndex(doc,input.Doc,new[]{raster?0:p.Index},1,i)==0)throw new IOException("Page import failed");
     if(!raster && p.Turns!=0){
      var page=FPDF_LoadPage(doc,i);
      if(page==IntPtr.Zero)throw new IOException("Rotation failed");
      FPDFPage_SetRotation(page,(FPDFPage_GetRotation(page)+p.Turns)%4);
      FPDF_ClosePage(page);
     }
    }finally{if(raster)input.Dispose();}
   }
   var writer=new Writer{version=1,write=delegate(IntPtr sender,IntPtr data,uint length){
    try{var buffer=new byte[length];Marshal.Copy(data,buffer,0,buffer.Length);output.Write(buffer,0,buffer.Length);return 1;}
    catch{return 0;}
   }};
   if(FPDF_SaveAsCopy(doc,ref writer,2)==0)throw new IOException("PDF save failed");
  }finally{FPDF_CloseDocument(doc);foreach(var f in files.Values)f.Dispose();}
 }
}




