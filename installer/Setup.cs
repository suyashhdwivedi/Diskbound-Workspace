using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Diskbound Setup")]
[assembly: System.Reflection.AssemblyProduct("Diskbound Workspace Installer")]

// Single-file native WPF GUI installer (supports appended SFX ZIP payload OR side-by-side app\ folder).
static class SetupApp {
 static readonly Version MinVcRuntime=new Version(14,52,37029,0);
 static readonly byte[] Magic=Encoding.ASCII.GetBytes("DBPKG001");
 static readonly Regex VcDllPattern=new Regex(@"^(vcruntime|msvcp|vccorlib|concrt)140.*\.dll$",RegexOptions.IgnoreCase);
 static readonly string[] Extensions={
  ".zip",".cbz",".epub",".srt",".vtt",".ass",".sub",".psd",".ico",".dng",".cr2",".nef",".arw",".orf",".rw2",".jp2",".qoi",".tga",
  ".txt",".md",".markdown",".csv",".tsv",".json",".xml",".log",
  ".odt",".ods",".odp",".odg",".doc",".ppt",".xls",".rtf",".pps",".ppsx",
  ".heif",".heic",".avif",".svg",".webp",".pdf",".png",".jpeg",".jpg",".bmp",".gif",".tif",".tiff",
  ".docx",".xlsx",".pptx",
  ".mp4",".mov",".mkv",".webm",".avi",".m4v",".wmv",".flv",".mpeg",".mpg",".ts",
  ".mp3",".wav",".flac",".ogg",".aac",".m4a",".opus"
 };

 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
 static extern void SHChangeNotify(int evt,uint flags,string path,IntPtr unused);

 [STAThread]
 static void Main(string[] args){
  if(args.Length>0&&args[0]=="--uninstall"){
   RunUninstallUi();
   return;
  }
  var app=new Application();
  app.Run(new InstallerWindow());
 }

 static bool HasEmbeddedPayload(string exePath,out long offset,out long length){
  offset=0;length=0;
  try{
   using(var fs=new FileStream(exePath,FileMode.Open,FileAccess.Read,FileShare.Read)){
    if(fs.Length<16)return false;
    fs.Seek(-16,SeekOrigin.End);
    var buf=new byte[16];
    if(fs.Read(buf,0,16)!=16)return false;
    for(int i=0;i<8;i++)if(buf[8+i]!=Magic[i])return false;
    long off=BitConverter.ToInt64(buf,0);
    if(off<=0||off>=fs.Length-16)return false;
    offset=off;length=fs.Length-16-off;
    return true;
   }
  }catch{return false;}
 }

 sealed class SubStream : Stream {
  readonly FileStream inner;
  readonly long start,len;
  long pos;
  public SubStream(FileStream s,long offset,long length){inner=s;start=offset;len=length;inner.Seek(start,SeekOrigin.Begin);}
  public override bool CanRead{get{return true;}}
  public override bool CanSeek{get{return true;}}
  public override bool CanWrite{get{return false;}}
  public override long Length{get{return len;}}
  public override long Position{get{return pos;}set{Seek(value,SeekOrigin.Begin);}}
  public override void Flush(){}
  public override int Read(byte[] buffer,int offset,int count){
   long rem=len-pos;if(rem<=0)return 0;
   int toRead=(int)Math.Min(count,rem);
   inner.Seek(start+pos,SeekOrigin.Begin);
   int n=inner.Read(buffer,offset,toRead);
   pos+=n;return n;
  }
  public override long Seek(long offset,SeekOrigin origin){
   long target=origin==SeekOrigin.Begin?offset:origin==SeekOrigin.Current?pos+offset:len+offset;
   if(target<0)target=0;if(target>len)target=len;
   pos=target;inner.Seek(start+pos,SeekOrigin.Begin);return pos;
  }
  public override void SetLength(long value){throw new NotSupportedException();}
  public override void Write(byte[] buffer,int offset,int count){throw new NotSupportedException();}
 }

 static bool CheckVcRuntime(out string detected){
  detected="Not installed";
  try{
   using(var hklm=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64))
   using(var key=hklm.OpenSubKey(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64")){
    if(key==null)return false;
    object inst=key.GetValue("Installed");
    string ver=(key.GetValue("Version") as string??"").TrimStart('v','V');
    if(ver.Length>0)detected="v"+ver;
    Version parsed;
    return inst!=null&&Convert.ToInt32(inst)==1&&Version.TryParse(ver,out parsed)&&parsed>=MinVcRuntime;
   }
  }catch{return false;}
 }

 static void CreateShortcut(string linkPath,string targetExe,string iconFile,string workDir,string description){
  Type shellType=Type.GetTypeFromProgID("WScript.Shell");
  if(shellType==null)return;
  dynamic shell=Activator.CreateInstance(shellType);
  dynamic sc=shell.CreateShortcut(linkPath);
  sc.TargetPath=targetExe;
  sc.WorkingDirectory=workDir;
  sc.IconLocation=iconFile+",0";
  sc.Description=description;
  sc.Save();
 }

 static void RefreshShellIcons(string folder,string exe){
  try{
   SHChangeNotify(0x2000,0x1005,exe,IntPtr.Zero);
   SHChangeNotify(0x2000,0x1005,Path.Combine(folder,"Diskbound.ico"),IntPtr.Zero);
   SHChangeNotify(0x1000,0x1005,folder,IntPtr.Zero);
  }catch{}
 }

 static void RegisterApp(string installDir,string exe,bool openWith){
  if(openWith){
   string baseKey=@"Software\Classes\Applications\Diskbound.exe";
   using(var cmd=Registry.CurrentUser.CreateSubKey(baseKey+@"\shell\open\command"))
    cmd.SetValue("","\""+exe+"\" \"%1\"");
   using(var types=Registry.CurrentUser.CreateSubKey(baseKey+@"\SupportedTypes"))
    foreach(string ext in Extensions)types.SetValue(ext,"");
  }
  string uninstExe=Path.Combine(installDir,"DiskboundUninstall.exe");
  using(var u=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Diskbound")){
   u.SetValue("DisplayName","Diskbound Workspace");
   u.SetValue("Publisher","Diskbound Workspace (MIT License)");
   u.SetValue("DisplayIcon",exe+",0");
   u.SetValue("InstallLocation",installDir);
   u.SetValue("DisplayVersion","0.1-preview");
   u.SetValue("UninstallString","\""+uninstExe+"\" --uninstall");
   u.SetValue("NoModify",1,RegistryValueKind.DWord);
   u.SetValue("NoRepair",1,RegistryValueKind.DWord);
  }
 }

 static void WriteCleanUninstallerStub(string selfExe,string destPath){
  // Copy only the PE stub (without the 620 MB payload) as the uninstaller.
  long off,len;
  if(HasEmbeddedPayload(selfExe,out off,out len)){
   using(var src=new FileStream(selfExe,FileMode.Open,FileAccess.Read,FileShare.Read))
   using(var dst=new FileStream(destPath,FileMode.Create,FileAccess.Write,FileShare.None)){
    var buf=new byte[65536];long rem=off;
    while(rem>0){
     int n=src.Read(buf,0,(int)Math.Min(buf.Length,rem));
     if(n<=0)break;
     dst.Write(buf,0,n);rem-=n;
    }
   }
  }else{
   File.Copy(selfExe,destPath,true);
  }
 }

 static void RunUninstallUi(){
  string installDir=Path.GetDirectoryName(typeof(SetupApp).Assembly.Location);
  var res=MessageBox.Show(
   "Remove Diskbound Workspace from this computer?\n\nYour personal documents, recent history, and recovery drafts will NOT be deleted.",
   "Uninstall Diskbound Workspace",MessageBoxButton.YesNo,MessageBoxImage.Question);
  if(res!=MessageBoxResult.Yes)return;
  string exe=Path.Combine(installDir,"Diskbound.exe");
  foreach(var p in Process.GetProcessesByName("Diskbound")){
   try{if(string.Equals(p.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase)){MessageBox.Show("Please close Diskbound Workspace first, then try again.","Uninstall Diskbound");return;}}
   catch{}
  }
  try{
   string startMenu=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Diskbound Workspace.lnk");
   string desktop=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Diskbound Workspace.lnk");
   if(File.Exists(startMenu))File.Delete(startMenu);
   if(File.Exists(desktop))File.Delete(desktop);
   Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Diskbound",false);
   Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Applications\Diskbound.exe",false);
   string cmd="/C timeout /t 2 /nobreak >nul & rmdir /s /q \""+installDir+"\"";
   Process.Start(new ProcessStartInfo("cmd.exe",cmd){WindowStyle=ProcessWindowStyle.Hidden,CreateNoWindow=true});
  }catch(Exception ex){
   MessageBox.Show("Uninstall error: "+ex.Message,"Uninstall Diskbound");
  }
 }

 static Style CreateButtonStyle(string bgHex,string hoverHex,string fgHex,string disabledBgHex,string disabledFgHex,string borderHex){
  string xaml=
   "<Style xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" TargetType=\"Button\">"+
   "<Setter Property=\"Background\" Value=\""+bgHex+"\"/>"+
   "<Setter Property=\"Foreground\" Value=\""+fgHex+"\"/>"+
   "<Setter Property=\"BorderBrush\" Value=\""+borderHex+"\"/>"+
   "<Setter Property=\"BorderThickness\" Value=\"1\"/>"+
   "<Setter Property=\"Cursor\" Value=\"Hand\"/>"+
   "<Setter Property=\"Template\">"+
   "<Setter.Value><ControlTemplate TargetType=\"Button\">"+
   "<Border x:Name=\"Bd\" Background=\"{TemplateBinding Background}\" BorderBrush=\"{TemplateBinding BorderBrush}\" BorderThickness=\"{TemplateBinding BorderThickness}\" CornerRadius=\"7\" Padding=\"{TemplateBinding Padding}\">"+
   "<ContentPresenter HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\" TextElement.Foreground=\"{TemplateBinding Foreground}\"/>"+
   "</Border>"+
   "<ControlTemplate.Triggers>"+
   "<Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"Bd\" Property=\"Background\" Value=\""+hoverHex+"\"/></Trigger>"+
   "<Trigger Property=\"IsPressed\" Value=\"True\"><Setter TargetName=\"Bd\" Property=\"Opacity\" Value=\"0.85\"/></Trigger>"+
   "<Trigger Property=\"IsEnabled\" Value=\"False\">"+
   "<Setter TargetName=\"Bd\" Property=\"Background\" Value=\""+disabledBgHex+"\"/>"+
   "<Setter Property=\"Foreground\" Value=\""+disabledFgHex+"\"/>"+
   "<Setter TargetName=\"Bd\" Property=\"BorderBrush\" Value=\""+disabledBgHex+"\"/>"+
   "<Setter Property=\"Cursor\" Value=\"Arrow\"/>"+
   "</Trigger>"+
   "</ControlTemplate.Triggers>"+
   "</ControlTemplate></Setter.Value></Setter></Style>";
  return (Style)XamlReader.Parse(xaml);
 }

 sealed class InstallerWindow : Window {
  readonly Color bg=Color.FromRgb(22,22,30);
  readonly Color card=Color.FromRgb(30,31,42);
  readonly Color border=Color.FromRgb(54,56,74);
  readonly Color ink=Color.FromRgb(241,241,246);
  readonly Color muted=Color.FromRgb(166,169,190);
  readonly Color accent=Color.FromRgb(124,98,240);
  readonly Color okColor=Color.FromRgb(92,214,141);
  readonly Color warnColor=Color.FromRgb(245,182,76);

  readonly Style primaryStyle=CreateButtonStyle("#7C62F0","#8E76F5","#FFFFFF","#3A3852","#A9A7BE","#7C62F0");
  readonly Style secondaryStyle=CreateButtonStyle("#2C2E3E","#3A3D52","#F1F1F6","#242533","#80839B","#3E4158");

  readonly TextBox pathBox=new TextBox();
  readonly CheckBox chkStart=new CheckBox{Content="Create Start menu shortcut",IsChecked=true};
  readonly CheckBox chkDesktop=new CheckBox{Content="Create Desktop shortcut",IsChecked=true};
  readonly CheckBox chkOpenWith=new CheckBox{Content="Register \"Open with Diskbound\" for 70 file types",IsChecked=true};
  readonly TextBlock vcStatus=new TextBlock();
  readonly Button vcBtn=new Button{Content="Download from Microsoft"};
  readonly Button vcRecheck=new Button{Content="Check again"};
  readonly ProgressBar progress=new ProgressBar{Height=6,Minimum=0,Maximum=100,Value=0};
  readonly TextBlock statusText=new TextBlock();
  readonly Button installBtn=new Button{Content="Install Diskbound"};
  readonly Button launchBtn=new Button{Content="Launch Diskbound",Visibility=Visibility.Collapsed};
  readonly Button closeBtn=new Button{Content="Cancel"};
  string installedExe;
  CancellationTokenSource cts;
  readonly bool isFullSfx;
  readonly long sfxOffset,sfxLength;

  public InstallerWindow(){
   isFullSfx=HasEmbeddedPayload(typeof(SetupApp).Assembly.Location,out sfxOffset,out sfxLength);
   Title="Diskbound Workspace Setup";
   Width=560;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;
   WindowStartupLocation=WindowStartupLocation.CenterScreen;
   Background=new SolidColorBrush(bg);Foreground=new SolidColorBrush(ink);
   FontFamily=new FontFamily("Segoe UI");FontSize=13;
   try{
    using(var s=typeof(SetupApp).Assembly.GetManifestResourceStream("Diskbound.ico"))
     if(s!=null)Icon=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
   }catch{}

   var root=new StackPanel{Margin=new Thickness(26,22,26,22)};
   Content=root;

   // Header
   var header=new DockPanel{Margin=new Thickness(0,0,0,16)};
   var iconImg=new Image{Width=46,Height=46,Margin=new Thickness(0,0,14,0)};
   try{
    using(var s=typeof(SetupApp).Assembly.GetManifestResourceStream("Diskbound.ico"))
     if(s!=null)iconImg.Source=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
   }catch{}
   DockPanel.SetDock(iconImg,Dock.Left);header.Children.Add(iconImg);
   var titleStack=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   titleStack.Children.Add(new TextBlock{Text="Diskbound Workspace",FontSize=21,FontWeight=FontWeights.SemiBold,Foreground=new SolidColorBrush(ink)});
   string modeTag=isFullSfx?"Standalone full installer  •  Windows x64 Preview":"Offline desktop file editor, viewer & converter  •  Windows x64";
   titleStack.Children.Add(new TextBlock{Text=modeTag,FontSize=12,Foreground=new SolidColorBrush(muted),Margin=new Thickness(0,2,0,0)});
   header.Children.Add(titleStack);
   root.Children.Add(header);

   // Install path card
   var optCard=MakeCard();
   var optStack=new StackPanel();optCard.Child=optStack;
   optStack.Children.Add(new TextBlock{Text="Install location",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)});
   var pathRow=new DockPanel{Margin=new Thickness(0,0,0,12)};
   var browse=new Button{Content="Browse…",Style=secondaryStyle,Padding=new Thickness(12,5,12,5),Margin=new Thickness(8,0,0,0)};
   browse.Click+=(s,e)=>{
    using(var pick=new System.Windows.Forms.FolderBrowserDialog{Description="Choose install folder",SelectedPath=pathBox.Text})
     if(pick.ShowDialog()==System.Windows.Forms.DialogResult.OK)pathBox.Text=pick.SelectedPath;
   };
   DockPanel.SetDock(browse,Dock.Right);pathRow.Children.Add(browse);
   pathBox.Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Diskbound");
   pathBox.Padding=new Thickness(8,5,8,5);pathBox.Background=new SolidColorBrush(bg);pathBox.Foreground=new SolidColorBrush(ink);pathBox.BorderBrush=new SolidColorBrush(border);
   pathRow.Children.Add(pathBox);
   optStack.Children.Add(pathRow);

   foreach(var cb in new[]{chkStart,chkDesktop,chkOpenWith}){
    cb.Foreground=new SolidColorBrush(ink);cb.Margin=new Thickness(0,3,0,3);optStack.Children.Add(cb);
   }
   root.Children.Add(optCard);

   // Runtime prerequisite card
   var vcCard=MakeCard();
   var vcStack=new StackPanel();vcCard.Child=vcStack;
   vcStack.Children.Add(new TextBlock{Text="Microsoft Visual C++ x64 Runtime",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,4)});
   vcStatus.TextWrapping=TextWrapping.Wrap;vcStatus.FontSize=12;
   vcStack.Children.Add(vcStatus);
   var vcRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,0)};
   vcBtn.Style=secondaryStyle;vcBtn.Padding=new Thickness(12,5,12,5);vcBtn.Margin=new Thickness(0,0,8,0);
   vcBtn.Click+=(s,e)=>{
    try{Process.Start("https://aka.ms/vc14/vc_redist.x64.exe");statusText.Text="Opened Microsoft download page in your browser. Run the installer, then click Check again.";}
    catch(Exception ex){statusText.Text="Could not open browser: "+ex.Message;}
   };
   vcRecheck.Style=secondaryStyle;vcRecheck.Padding=new Thickness(12,5,12,5);
   vcRecheck.Click+=async(s,e)=>{
    vcRecheck.IsEnabled=false;vcRecheck.Content="Checking…";
    await Task.Delay(180);
    RefreshRuntime(true);
    vcRecheck.Content="Check again";vcRecheck.IsEnabled=true;
   };
   vcRow.Children.Add(vcBtn);vcRow.Children.Add(vcRecheck);
   vcStack.Children.Add(vcRow);
   root.Children.Add(vcCard);

   // Progress & footer
   progress.Margin=new Thickness(0,6,0,6);progress.Foreground=new SolidColorBrush(accent);progress.Background=new SolidColorBrush(border);progress.BorderThickness=new Thickness(0);
   root.Children.Add(progress);
   statusText.Text="Works offline. Original code is MIT-licensed; third-party notices are included.";
   statusText.Foreground=new SolidColorBrush(muted);statusText.FontSize=12;statusText.TextWrapping=TextWrapping.Wrap;statusText.Margin=new Thickness(0,0,0,14);
   root.Children.Add(statusText);

   var footer=new DockPanel();
   installBtn.Style=primaryStyle;installBtn.Padding=new Thickness(20,8,20,8);installBtn.FontWeight=FontWeights.SemiBold;installBtn.MinWidth=150;
   launchBtn.Style=primaryStyle;launchBtn.Padding=new Thickness(20,8,20,8);launchBtn.FontWeight=FontWeights.SemiBold;launchBtn.MinWidth=150;
   closeBtn.Style=secondaryStyle;closeBtn.Padding=new Thickness(16,8,16,8);closeBtn.Margin=new Thickness(0,0,8,0);
   installBtn.Click+=async(s,e)=>await StartInstall();
   launchBtn.Click+=(s,e)=>{if(installedExe!=null&&File.Exists(installedExe)){Process.Start(installedExe);Close();}};
   closeBtn.Click+=(s,e)=>{if(cts!=null)cts.Cancel();else Close();};
   var rightBtns=new StackPanel{Orientation=Orientation.Horizontal};
   rightBtns.Children.Add(closeBtn);rightBtns.Children.Add(installBtn);rightBtns.Children.Add(launchBtn);
   DockPanel.SetDock(rightBtns,Dock.Right);footer.Children.Add(rightBtns);
   var note=new TextBlock{Text="No admin password needed",Foreground=new SolidColorBrush(muted),FontSize=11,VerticalAlignment=VerticalAlignment.Center};
   footer.Children.Add(note);
   root.Children.Add(footer);

   RefreshRuntime(false);
  }

  Border MakeCard(){
   return new Border{Background=new SolidColorBrush(card),BorderBrush=new SolidColorBrush(border),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(14),Margin=new Thickness(0,0,0,10)};
  }

  void RefreshRuntime(bool manual){
   string ver;
   bool ok=CheckVcRuntime(out ver);
   string stamp=manual?" (checked at "+DateTime.Now.ToString("HH:mm:ss")+")":"";
   if(ok){
    vcStatus.Text="✓ Detected ("+ver+"). Ready to install."+stamp;
    vcStatus.Foreground=new SolidColorBrush(okColor);
    vcBtn.Visibility=Visibility.Collapsed;vcRecheck.Visibility=Visibility.Collapsed;
    installBtn.IsEnabled=true;
    if(manual){statusText.Text="Runtime verified — click Install Diskbound to continue.";statusText.Foreground=new SolidColorBrush(okColor);}
   }else{
    vcStatus.Text="Requires Microsoft Visual C++ x64 Redistributable 14.52.37029.0+ (detected: "+ver+")."+stamp+"\nInstall it from Microsoft, then click Check again.";
    vcStatus.Foreground=new SolidColorBrush(warnColor);
    vcBtn.Visibility=Visibility.Visible;vcRecheck.Visibility=Visibility.Visible;
    installBtn.IsEnabled=false;
    if(manual){statusText.Text="Checked at "+DateTime.Now.ToString("HH:mm:ss")+" — still "+ver+" (need 14.52.37029.0+).";statusText.Foreground=new SolidColorBrush(warnColor);}
   }
  }

  void SetInputsEnabled(bool enabled){
   installBtn.IsEnabled=enabled;pathBox.IsEnabled=enabled;chkStart.IsEnabled=enabled;chkDesktop.IsEnabled=enabled;chkOpenWith.IsEnabled=enabled;
  }

  async Task StartInstall(){
   string selfExe=typeof(SetupApp).Assembly.Location;
   string sourceDir=Path.Combine(Path.GetDirectoryName(selfExe),"app");
   if(!isFullSfx&&(!Directory.Exists(sourceDir)||!File.Exists(Path.Combine(sourceDir,"Diskbound.exe")))){
    statusText.Text="Keep DiskboundSetup.exe inside the extracted folder right beside the \"app\" subfolder.";
    statusText.Foreground=new SolidColorBrush(warnColor);
    return;
   }
   string destDir=pathBox.Text.Trim();
   if(string.IsNullOrEmpty(destDir)){statusText.Text="Choose a valid install folder.";return;}
   string targetExe=Path.Combine(destDir,"Diskbound.exe");
   foreach(var p in Process.GetProcessesByName("Diskbound")){
    try{if(string.Equals(p.MainModule.FileName,targetExe,StringComparison.OrdinalIgnoreCase)){statusText.Text="Close Diskbound Workspace before installing an update.";statusText.Foreground=new SolidColorBrush(warnColor);return;}}
    catch{}
   }

   bool doStart=chkStart.IsChecked==true,doDesk=chkDesktop.IsChecked==true,doOpenWith=chkOpenWith.IsChecked==true;
   SetInputsEnabled(false);
   statusText.Foreground=new SolidColorBrush(muted);
   cts=new CancellationTokenSource();
   var token=cts.Token;

   try{
    Directory.CreateDirectory(destDir);
    if(isFullSfx){
     statusText.Text="Extracting Diskbound Workspace…";
     await Task.Run(()=>{
      using(var fs=new FileStream(selfExe,FileMode.Open,FileAccess.Read,FileShare.Read))
      using(var sub=new SubStream(fs,sfxOffset,sfxLength))
      using(var zip=new ZipArchive(sub,ZipArchiveMode.Read)){
       var entries=zip.Entries.Where(e=>e.FullName.StartsWith("app/",StringComparison.OrdinalIgnoreCase)&&!e.FullName.EndsWith("/"))
        .Where(e=>{
         string ext=Path.GetExtension(e.FullName).ToLowerInvariant();
         string n=Path.GetFileName(e.FullName);
         return ext!=".dmp"&&ext!=".log"&&ext!=".tmp"&&!VcDllPattern.IsMatch(n);
        }).ToList();
       int total=Math.Max(1,entries.Count),done=0;
       string destRoot=Path.GetFullPath(destDir);
       if(!destRoot.EndsWith(Path.DirectorySeparatorChar.ToString()))destRoot+=Path.DirectorySeparatorChar;
       foreach(var entry in entries){
        token.ThrowIfCancellationRequested();
        string rel=entry.FullName.Substring(4).Replace('/',Path.DirectorySeparatorChar);
        string dst=Path.GetFullPath(Path.Combine(destRoot,rel));
        if(!dst.StartsWith(destRoot,StringComparison.OrdinalIgnoreCase))continue;
        Directory.CreateDirectory(Path.GetDirectoryName(dst));
        using(var src=entry.Open())
        using(var outStream=File.Create(dst))src.CopyTo(outStream);
        done++;
        if(done%250==0||done==total){
         int pct=(int)Math.Min(96,done*96.0/total);
         int d=done;
         Dispatcher.BeginInvoke(new Action(()=>{progress.Value=pct;statusText.Text="Extracting files… "+d+" / "+total;}));
        }
       }
      }
      WriteCleanUninstallerStub(selfExe,Path.Combine(destDir,"DiskboundUninstall.exe"));
      string iconFile=Path.Combine(destDir,"Diskbound.ico");
      if(doStart)CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Diskbound Workspace.lnk"),targetExe,iconFile,destDir,"Diskbound Workspace");
      if(doDesk)CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Diskbound Workspace.lnk"),targetExe,iconFile,destDir,"Diskbound Workspace");
      RegisterApp(destDir,targetExe,doOpenWith);
      RefreshShellIcons(destDir,targetExe);
     },token);
    }else{
     statusText.Text="Preparing file list…";
     var files=await Task.Run(()=>Directory.EnumerateFiles(sourceDir,"*",SearchOption.AllDirectories)
      .Where(f=>{
       string e=Path.GetExtension(f).ToLowerInvariant();
       string n=Path.GetFileName(f);
       return e!=".dmp"&&e!=".log"&&e!=".tmp"&&!VcDllPattern.IsMatch(n);
      }).ToList(),token);
     int total=Math.Max(1,files.Count),done=0;
     await Task.Run(()=>{
      foreach(string src in files){
       token.ThrowIfCancellationRequested();
       string rel=src.Substring(sourceDir.Length).TrimStart('\\','/');
       string dst=Path.Combine(destDir,rel);
       Directory.CreateDirectory(Path.GetDirectoryName(dst));
       File.Copy(src,dst,true);
       done++;
       if(done%250==0||done==total){
        int pct=(int)Math.Min(96,done*96.0/total);
        int d=done;
        Dispatcher.BeginInvoke(new Action(()=>{progress.Value=pct;statusText.Text="Installing files… "+d+" / "+total;}));
       }
      }
      WriteCleanUninstallerStub(selfExe,Path.Combine(destDir,"DiskboundUninstall.exe"));
      string iconFile=Path.Combine(destDir,"Diskbound.ico");
      if(doStart)CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Diskbound Workspace.lnk"),targetExe,iconFile,destDir,"Diskbound Workspace");
      if(doDesk)CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Diskbound Workspace.lnk"),targetExe,iconFile,destDir,"Diskbound Workspace");
      RegisterApp(destDir,targetExe,doOpenWith);
      RefreshShellIcons(destDir,targetExe);
     },token);
    }

    installedExe=targetExe;
    progress.Value=100;
    statusText.Text="✓ Installed successfully. You can uninstall anytime from Windows Settings → Apps.";
    statusText.Foreground=new SolidColorBrush(okColor);
    installBtn.Visibility=Visibility.Collapsed;
    launchBtn.Visibility=Visibility.Visible;
    closeBtn.Content="Close";
   }catch(OperationCanceledException){
    statusText.Text="Installation cancelled.";
    SetInputsEnabled(true);
   }catch(Exception ex){
    statusText.Text="Install failed: "+ex.Message;
    statusText.Foreground=new SolidColorBrush(warnColor);
    SetInputsEnabled(true);
   }finally{
    cts.Dispose();cts=null;
   }
  }
 }
}
