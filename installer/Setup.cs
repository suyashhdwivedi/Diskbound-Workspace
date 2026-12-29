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

[assembly: System.Reflection.AssemblyVersion("0.1.2.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.1.2.0")]
[assembly: System.Reflection.AssemblyTitle("Diskbound Setup")]
[assembly: System.Reflection.AssemblyProduct("Diskbound Workspace Installer")]

// The standalone installer embeds the ZIP as a managed resource so it can be signed after compilation.
static class SetupApp {
 static readonly Version MinVcRuntime=new Version(14,52,37025,0);
 const string PayloadName="Diskbound.payload.zip";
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

 static bool RuntimeReady(object installed,string version){
  Version parsed;
  return Convert.ToString(installed)=="1"&&Version.TryParse(version,out parsed)&&parsed>=MinVcRuntime;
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
    return RuntimeReady(inst,ver);
   }
  }catch{return false;}
 }

 static void CreateShortcut(string linkPath,string targetExe,string iconFile,string workDir,string description){
  Type shellType=Type.GetTypeFromProgID("WScript.Shell");
  if(shellType==null)return;
  dynamic shell=Activator.CreateInstance(shellType);
  dynamic sc=shell.CreateShortcut(linkPath);
  if(File.Exists(linkPath)&&!string.Equals((string)sc.TargetPath,targetExe,StringComparison.OrdinalIgnoreCase))return;
  sc.TargetPath=targetExe;
  sc.WorkingDirectory=workDir;
  sc.IconLocation=iconFile+",0";
  sc.Description=description;
  sc.Save();
 }

 static void RemoveShortcut(string path,string exe){
  if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return;
  Type t=Type.GetTypeFromProgID("WScript.Shell");
  if(t==null)return;
  dynamic shell=Activator.CreateInstance(t);
  dynamic link=shell.CreateShortcut(path);
  if(string.Equals((string)link.TargetPath,exe,StringComparison.OrdinalIgnoreCase))File.Delete(path);
 }
 static void RefreshShellIcons(string folder,string exe){
  try{
   SHChangeNotify(0x2000,0x1005,exe,IntPtr.Zero);
   SHChangeNotify(0x2000,0x1005,Path.Combine(folder,"Diskbound.ico"),IntPtr.Zero);
   SHChangeNotify(0x1000,0x1005,folder,IntPtr.Zero);
  }catch{}
 }

 const string AppKey=@"Software\Classes\Applications\Diskbound.exe";
 const string UninstallKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Diskbound";
 static void RemoveRegistration(RegistryKey profile,string installDir,string exe){
  using(var info=profile.OpenSubKey(UninstallKey)){
   if(info==null||!string.Equals(info.GetValue("InstallLocation") as string,installDir,StringComparison.OrdinalIgnoreCase))return;
  }
  // Only remove associations that still point to this exact installation.
  using(var cmd=profile.OpenSubKey(AppKey+@"\shell\open\command",true)){
   if(cmd!=null&&string.Equals(cmd.GetValue("") as string,"\""+exe+"\" \"%1\"",StringComparison.OrdinalIgnoreCase)){
    cmd.DeleteValue("",false);
    using(var types=profile.OpenSubKey(AppKey+@"\SupportedTypes",true)){
     if(types!=null)foreach(var ext in Extensions)
      if(types.GetValue(ext) as string=="")types.DeleteValue(ext,false);
    }
   }
  }
  using(var info=profile.OpenSubKey(UninstallKey,true)){
   foreach(string name in new[]{"DisplayName","Publisher","DisplayIcon","InstallLocation","DisplayVersion","UninstallString","NoModify","NoRepair"})
    info.DeleteValue(name,false);
  }
  foreach(string path in new[]{UninstallKey,AppKey+@"\shell\open\command",AppKey+@"\shell\open",AppKey+@"\shell",AppKey+@"\SupportedTypes",AppKey}){
   using(var key=profile.OpenSubKey(path)){
    if(key==null||key.ValueCount!=0||key.SubKeyCount!=0)continue;
   }
   profile.DeleteSubKey(path,false);
  }
 }
 static void RegisterApp(RegistryKey profile,string installDir,string exe,bool openWith){
  if(openWith){
   string baseKey=@"Software\Classes\Applications\Diskbound.exe";
   using(var cmd=profile.CreateSubKey(baseKey+@"\shell\open\command"))
    cmd.SetValue("","\""+exe+"\" \"%1\"");
   using(var types=profile.CreateSubKey(baseKey+@"\SupportedTypes"))
    foreach(string ext in Extensions)types.SetValue(ext,"");
  }
  string uninstExe=Path.Combine(installDir,"DiskboundUninstall.exe");
  using(var u=profile.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Diskbound")){
   u.SetValue("DisplayName","Diskbound Workspace");
   u.SetValue("Publisher","Diskbound Workspace (MIT License)");
   u.SetValue("DisplayIcon",exe+",0");
   u.SetValue("InstallLocation",installDir);
   u.SetValue("DisplayVersion","0.1.2");
   u.SetValue("UninstallString","\""+uninstExe+"\" --uninstall");
   u.SetValue("NoModify",1,RegistryValueKind.DWord);
   u.SetValue("NoRepair",1,RegistryValueKind.DWord);
  }
 }

 static bool IsLinked(string path,string root){
  for(string current=path;current!=null && current.Length>=root.Length;current=Path.GetDirectoryName(current)){
   if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)return true;
  }
  return false;
 }

 // The build embeds this list in the standalone uninstaller. Preserve user files
 // and modified payloads, and only attempt non-recursive directory removal.
 static void RegularPath(string path){
  for(var d=new DirectoryInfo(path);d!=null;d=d.Parent){
   if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose a folder without links or junctions.");
  }
 }
 static string LocalFolder(string path){
  var full=Path.GetFullPath(path);
  if(full.StartsWith(@"\\")||full.Length<=Path.GetPathRoot(full).Length)
   throw new IOException("Choose a dedicated local application folder.");
  RegularPath(full);
  return full.TrimEnd(Path.DirectorySeparatorChar);
 }
 static void VerifyPayload(string stage){
  using(var input=typeof(SetupApp).Assembly.GetManifestResourceStream("Diskbound.files"))
  using(var reader=new StreamReader(input))
  using(var hash=System.Security.Cryptography.SHA256.Create()){
   int count=0;
   for(string row;(row=reader.ReadLine())!=null;){
    var path=Path.GetFullPath(Path.Combine(stage,row.Substring(66)));
    if(!path.StartsWith(stage+"\\",StringComparison.OrdinalIgnoreCase)||IsLinked(path,stage))
     throw new InvalidDataException("Invalid application file.");
    using(var f=File.OpenRead(path)){
     if(!BitConverter.ToString(hash.ComputeHash(f)).Replace("-","").Equals(row.Substring(0,64),StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException("Application file verification failed. Get a fresh copy of the installer.");
    }
    count++;
   }
   if(count==0||Directory.EnumerateFiles(stage,"*",SearchOption.AllDirectories).Count()!=count)
    throw new InvalidDataException("Unexpected application files.");
  }
 }
 // Only remove files created inside this process's private staging directory.
 static void ClearStage(string path){
  if(!Directory.Exists(path))return;
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return;
  foreach(var f in Directory.EnumerateFiles(path))File.Delete(f);
  foreach(var d in Directory.EnumerateDirectories(path))ClearStage(d);
  Directory.Delete(path,false);
 }
 static string Activate(string stage,string dest,bool upgrade,CancellationToken token){
  RegularPath(dest);RegularPath(stage);
  string previous=null;
  token.ThrowIfCancellationRequested();
  if(Directory.Exists(dest)){
   if(!upgrade&&Directory.EnumerateFileSystemEntries(dest).Any())throw new IOException("Choose an empty directory.");
   previous=dest+".previous-"+Guid.NewGuid().ToString("N").Substring(0,10);
   Directory.Move(dest,previous);
  }
  try{Directory.Move(stage,dest);}
  catch{
   if(previous!=null){
    try{Directory.Move(previous,dest);}
    catch{throw new IOException("Restore your previous installation from "+previous);}
   }
   throw;
  }
  if(previous!=null&&!upgrade){
   try{Directory.Delete(previous,false);previous=null;}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  return previous;
 }
 static int RemoveInstalledFiles(string root){
  root=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
  var folders=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
  int retained=0;
  using(var input=typeof(SetupApp).Assembly.GetManifestResourceStream("Diskbound.files"))
  using(var reader=new StreamReader(input))
  using(var hash=System.Security.Cryptography.SHA256.Create()){
   string row;
   while((row=reader.ReadLine())!=null){
    if(row.Length<67)throw new InvalidDataException("Incomplete file list.");
    string path=Path.GetFullPath(Path.Combine(root,row.Substring(66)));
    if(!path.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid installation path.");
    if(!File.Exists(path))continue;
    try{
     if(IsLinked(path,root)){retained++;continue;}
     string digest;
     using(var stream=File.OpenRead(path))digest=BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
     if(!digest.Equals(row.Substring(0,64),StringComparison.OrdinalIgnoreCase)){retained++;continue;}
     File.Delete(path);
     for(string folder=Path.GetDirectoryName(path);folder.Length>root.Length;folder=Path.GetDirectoryName(folder))
      folders.Add(folder);
    }catch(IOException){retained++;}
     catch(UnauthorizedAccessException){retained++;}
   }
  }
  foreach(var folder in folders.OrderByDescending(f=>f.Length)){
   try{Directory.Delete(folder,false);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  return retained;
 }

 static void RunUninstallUi(){
  string installDir=Path.GetDirectoryName(typeof(SetupApp).Assembly.Location);
  string registered=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\Diskbound","InstallLocation",null) as string;
  if(!string.Equals(registered,installDir,StringComparison.OrdinalIgnoreCase) ||
     !Path.GetFileName(typeof(SetupApp).Assembly.Location).Equals("DiskboundUninstall.exe",StringComparison.OrdinalIgnoreCase)){
   MessageBox.Show("Start the installed copy from Windows Settings to uninstall Diskbound.");
   return;
  }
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
   int retained=RemoveInstalledFiles(installDir);
   string startMenu=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Diskbound Workspace.lnk");
   string desktop=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Diskbound Workspace.lnk");
   RemoveShortcut(startMenu,exe);
   RemoveShortcut(desktop,exe);
   RemoveRegistration(Registry.CurrentUser,installDir,exe);
   MessageBox.Show("Diskbound was unregistered. Modified or busy application files retained: "+retained+
    ". You may delete DiskboundUninstall.exe after this window closes. Other files in the folder were preserved.","Diskbound");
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
  readonly Color bg=Color.FromRgb(21,23,25);
  readonly Color card=Color.FromRgb(34,37,40);
  readonly Color border=Color.FromRgb(58,64,69);
  readonly Color ink=Color.FromRgb(250,247,241);
  readonly Color muted=Color.FromRgb(190,195,199);
  readonly Color accent=Color.FromRgb(255,133,77);
  readonly Color okColor=Color.FromRgb(92,214,141);
  readonly Color warnColor=Color.FromRgb(245,182,76);

  readonly Style primaryStyle=CreateButtonStyle("#FF854D","#FF9D69","#151719","#3A4045","#BEC3C7","#FF854D");
  readonly Style secondaryStyle=CreateButtonStyle("#303539","#3A4045","#FAF7F1","#222528","#A2A8AD","#474F54");

  readonly TextBox pathBox=new TextBox();
  readonly CheckBox chkStart=new CheckBox{Content="Create Start menu shortcut",IsChecked=true};
  readonly CheckBox chkDesktop=new CheckBox{Content="Create Desktop shortcut",IsChecked=true};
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

  public InstallerWindow(){
   isFullSfx=typeof(SetupApp).Assembly.GetManifestResourceInfo(PayloadName)!=null;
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
   string modeTag=isFullSfx?"Standalone full installer  •  Windows x64 v0.1.2":"Offline desktop file editor, viewer & converter  •  Windows x64 v0.1.2";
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

   foreach(var cb in new[]{chkStart,chkDesktop}){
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
   Closing+=(s,e)=>{if(cts!=null){e.Cancel=true;cts.Cancel();}};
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
    vcStatus.Text="Requires Microsoft Visual C++ x64 Redistributable 14.52.37025.0+ (detected: "+ver+")."+stamp+"\nInstall it from Microsoft, then click Check again.";
    vcStatus.Foreground=new SolidColorBrush(warnColor);
    vcBtn.Visibility=Visibility.Visible;vcRecheck.Visibility=Visibility.Visible;
    installBtn.IsEnabled=false;
    if(manual){statusText.Text="Checked at "+DateTime.Now.ToString("HH:mm:ss")+" — still "+ver+" (need 14.52.37025.0+).";statusText.Foreground=new SolidColorBrush(warnColor);}
   }
  }

  void SetInputsEnabled(bool enabled){
   installBtn.IsEnabled=enabled;pathBox.IsEnabled=enabled;chkStart.IsEnabled=enabled;chkDesktop.IsEnabled=enabled;
  }

  async Task StartInstall(){
   string selfExe=typeof(SetupApp).Assembly.Location;
   string sourceDir=Path.Combine(Path.GetDirectoryName(selfExe),"app");
   if(!isFullSfx&&(!Directory.Exists(sourceDir)||!File.Exists(Path.Combine(sourceDir,"Diskbound.exe")))){
    statusText.Text="Keep DiskboundSetup.exe inside the extracted folder right beside the \"app\" subfolder.";
    statusText.Foreground=new SolidColorBrush(warnColor);
    return;
   }
   bool upgrade=false;
   string destDir=pathBox.Text.Trim();
   if(string.IsNullOrEmpty(destDir)){statusText.Text="Choose a valid install folder.";return;}
   try{
    destDir=LocalFolder(destDir);
    if(!isFullSfx&&(destDir+"\\").StartsWith(sourceDir+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Install outside the source folder.");
    var installed=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\Diskbound","InstallLocation",null) as string;
    upgrade=string.Equals(installed,destDir,StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(destDir,"Diskbound.exe"));
    if(Directory.Exists(destDir)&&Directory.EnumerateFileSystemEntries(destDir).Any()&&!upgrade){
     statusText.Text="Choose an empty folder or the existing Diskbound installation.";
     return;
    }
   }catch(Exception error){statusText.Text=error.Message;return;}
   string targetExe=Path.Combine(destDir,"Diskbound.exe");
   foreach(var p in Process.GetProcessesByName("Diskbound")){
    try{if(string.Equals(p.MainModule.FileName,targetExe,StringComparison.OrdinalIgnoreCase)){statusText.Text="Close Diskbound Workspace before installing an update.";statusText.Foreground=new SolidColorBrush(warnColor);return;}}
    catch{}
   }

   bool doStart=chkStart.IsChecked==true,doDesk=chkDesktop.IsChecked==true;
   SetInputsEnabled(false);
   statusText.Foreground=new SolidColorBrush(muted);
   cts=new CancellationTokenSource();
   var token=cts.Token;

   string stage=Path.Combine(Path.GetDirectoryName(destDir),".db-"+Guid.NewGuid().ToString("N"));
   bool activated=false,created=false;
   try{
    if(Directory.Exists(stage))throw new IOException("Staging path unavailable.");
    Directory.CreateDirectory(stage);created=true;
    statusText.Text="Preparing and verifying files…";
    await Task.Run(()=>{
     int done=0;
     using(var payload=isFullSfx?typeof(SetupApp).Assembly.GetManifestResourceStream(PayloadName):null)
     using(var zip=isFullSfx?new ZipArchive(payload,ZipArchiveMode.Read):null)
     using(var manifest=typeof(SetupApp).Assembly.GetManifestResourceStream("Diskbound.files"))
     using(var reader=new StreamReader(manifest)){
      string row;
      var entries=zip==null?null:zip.Entries.ToDictionary(x=>x.FullName,StringComparer.Ordinal);
      while((row=reader.ReadLine())!=null){
       token.ThrowIfCancellationRequested();
       string rel=row.Substring(66);
       string dst=Path.GetFullPath(Path.Combine(stage,rel));
       if(!dst.StartsWith(stage+"\\",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid file path.");
       Directory.CreateDirectory(Path.GetDirectoryName(dst));
       using(var src=isFullSfx?entries["app/"+rel].Open():File.OpenRead(Path.Combine(sourceDir,rel)))
       using(var output=new FileStream(dst,FileMode.CreateNew,FileAccess.Write,FileShare.None))src.CopyTo(output);
       if(++done%100==0){
        int n=done;
        Dispatcher.BeginInvoke(new Action(()=>{progress.IsIndeterminate=true;statusText.Text="Preparing files… "+n;}));
       }
      }
      token.ThrowIfCancellationRequested();
      VerifyPayload(stage);
      string uninstaller=Path.Combine(stage,"DiskboundUninstall.exe");
      using(var src=isFullSfx?entries["DiskboundSetup.exe"].Open():File.OpenRead(selfExe))
      using(var output=new FileStream(uninstaller,FileMode.CreateNew,FileAccess.Write,FileShare.None))src.CopyTo(output);
      if(isFullSfx){
       using(var expected=typeof(SetupApp).Assembly.GetManifestResourceStream("Diskbound.stub.sha256"))
       using(var hash=System.Security.Cryptography.SHA256.Create())
       using(var f=File.OpenRead(uninstaller))
       using(var check=new StreamReader(expected)){
        if(!BitConverter.ToString(hash.ComputeHash(f)).Replace("-","").Equals(check.ReadToEnd().Trim(),StringComparison.OrdinalIgnoreCase))
          throw new InvalidDataException("Uninstaller verification failed.");
       }
      }
     }
    },token);
    var previous=SetupApp.Activate(stage,destDir,upgrade,token);
    activated=true;
    string iconFile=Path.Combine(destDir,"Diskbound.ico");
    RegisterApp(Registry.CurrentUser,destDir,targetExe,false);
    if(doStart)CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Diskbound Workspace.lnk"),targetExe,iconFile,destDir,"Diskbound Workspace");
    if(doDesk)CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Diskbound Workspace.lnk"),targetExe,iconFile,destDir,"Diskbound Workspace");
    RefreshShellIcons(destDir,targetExe);
    if(previous!=null)MessageBox.Show("Previous files are preserved in "+previous+". Review personal files there. Do not run the old uninstaller.","Diskbound update");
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
    statusText.Text=(activated?"Installed, but Windows integration failed. ":"Install failed. ")+ex.Message;
    statusText.Foreground=new SolidColorBrush(warnColor);
    SetInputsEnabled(true);
   }finally{
    progress.IsIndeterminate=false;
    if(created&&!activated)try{ClearStage(stage);}catch(Exception){statusText.Text+=" Check temporary files in "+stage;}
    cts.Dispose();cts=null;
   }
  }
 }
}
