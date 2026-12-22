using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

partial class Studio {
 [StructLayout(LayoutKind.Sequential)]
 struct NativePoint { public int x,y; }
 [StructLayout(LayoutKind.Sequential)]
 struct NativeBox {public int left,top,right,bottom;}
 [StructLayout(LayoutKind.Sequential)]
 struct MonitorBounds {public int size;public NativeBox monitor,work;public int flags;}
 [StructLayout(LayoutKind.Sequential)]
 struct Limits {public NativePoint reserved,maxSize,maxPosition,minTrack,maxTrack;}
 [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr windowHandle,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Auto)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorBounds bounds);
 IntPtr ApplyBounds(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled){
  if(msg!=0x24 || full || lParam==IntPtr.Zero)return IntPtr.Zero;
  var info=new MonitorBounds{size=Marshal.SizeOf(typeof(MonitorBounds))};
  if(!GetMonitorInfo(MonitorFromWindow(hwnd,2),ref info))return IntPtr.Zero;
  var limits=(Limits)Marshal.PtrToStructure(lParam,typeof(Limits));
  limits.maxPosition.x=info.work.left-info.monitor.left;
  limits.maxPosition.y=info.work.top-info.monitor.top;
  limits.maxSize.x=info.work.right-info.work.left;
  limits.maxSize.y=info.work.bottom-info.work.top;
  var dpi=HwndSource.FromHwnd(hwnd).CompositionTarget.TransformToDevice;
  limits.minTrack.x=(int)Math.Ceiling(window.MinWidth*dpi.M11);
  limits.minTrack.y=(int)Math.Ceiling(window.MinHeight*dpi.M22);
  Marshal.StructureToPtr(limits,lParam,false);handled=true;return IntPtr.Zero;
 }
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out NativeBox rect);
 async System.Threading.Tasks.Task CheckMaximize(){
  if(window.WindowState!=WindowState.Maximized)throw new Exception("Initial window must be maximized");
  window.WindowState=WindowState.Maximized;await System.Threading.Tasks.Task.Delay(350);
  var handle=new WindowInteropHelper(window).Handle;
  var info=new MonitorBounds{size=Marshal.SizeOf(typeof(MonitorBounds))};NativeBox actual;
  if(!GetMonitorInfo(MonitorFromWindow(handle,2),ref info)||!GetWindowRect(handle,out actual))throw new Exception("Could not measure window");
  var work=info.work;
  window.WindowState=WindowState.Normal;await System.Threading.Tasks.Task.Delay(180);
  if(Math.Abs(actual.left-work.left)>2||Math.Abs(actual.top-work.top)>2||Math.Abs(actual.bottom-work.bottom)>2||Math.Abs(actual.right-work.right)>2)
   throw new Exception(string.Format("Maximized {0},{1},{2},{3} work {4},{5},{6},{7}",actual.left,actual.top,actual.right,actual.bottom,work.left,work.top,work.right,work.bottom));
 }
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr handle,int key,ref int value,int length);
 static void RoundWindow(Window target){
  int round=2;
  DwmSetWindowAttribute(new WindowInteropHelper(target).Handle,33,ref round,sizeof(int));
 }
 void InitBounds(){
  window.SourceInitialized+=(s,e)=>{
   var source=(HwndSource)PresentationSource.FromVisual(window);
   source.AddHook(ApplyBounds);
  };
 }
}


