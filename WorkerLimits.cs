using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

// Bounds resource use. This is not a filesystem or network security boundary.
internal sealed class WorkerLimits : IDisposable {
 [StructLayout(LayoutKind.Sequential)]
 struct JobInfo {
  public long processTime,jobTime;
  public uint flags;
  public UIntPtr minimum,maximum;
  public uint active;
  public UIntPtr affinity;
  public uint priority,scheduling;
  public ulong reads,writes,other,readBytes,writeBytes,otherBytes;
  public UIntPtr processMemory,jobMemory,peakProcess,peakJob;
 }
 [DllImport("kernel32.dll",EntryPoint="CreateJobObjectW",SetLastError=true)]
 static extern IntPtr CreateJobObject(IntPtr attributes,IntPtr name);
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool SetInformationJobObject(IntPtr job,int kind,ref JobInfo info,int size);
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 IntPtr handle;
 Timer deadline;
 public WorkerLimits(Process worker,int seconds=120){
  try{
   handle=CreateJobObject(IntPtr.Zero,IntPtr.Zero);
   var info=new JobInfo{flags=0x2000|0x200,jobMemory=new UIntPtr(2147483648UL)};
   if(handle==IntPtr.Zero||!SetInformationJobObject(handle,9,ref info,Marshal.SizeOf(typeof(JobInfo)))||
      (!AssignProcessToJobObject(handle,worker.Handle)&&!worker.HasExited))
    throw new IOException("Could not apply worker resource limits.");
   deadline=new Timer(delegate(object state){Dispose();},null,seconds*1000,Timeout.Infinite);
  }catch{
   Dispose();
   try{if(!worker.HasExited)worker.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   throw;
  }
 }
 public void Restart(int seconds){deadline.Change(seconds*1000,Timeout.Infinite);}
 public void Dispose(){
  var h=Interlocked.Exchange(ref handle,IntPtr.Zero);
  if(h!=IntPtr.Zero)CloseHandle(h);
  if(deadline!=null)deadline.Dispose();
 }
}
