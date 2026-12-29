param([ValidateSet('Diskbound.exe','DiskboundPreview.exe')][string]$OutputName='Diskbound.exe',[string]$SigningThumbprint)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if((Get-FileHash src/Brand/Diskbound.ico).Hash -ne (Get-FileHash Diskbound.ico -ErrorAction SilentlyContinue).Hash){
 Copy-Item -LiteralPath src/Brand/Diskbound.ico -Destination Diskbound.ico -Force
}
if((Get-FileHash src/Brand/Diskbound.ico).Hash -ne (Get-FileHash app/Diskbound.ico -ErrorAction SilentlyContinue).Hash){
 Copy-Item -LiteralPath src/Brand/Diskbound.ico -Destination app/Diskbound.ico -Force
}
$fx="$env:windir/Microsoft.NET/Framework64/v4.0.30319"
$refs=@('WindowsBase','PresentationCore','PresentationFramework')|ForEach-Object {"/r:$fx/WPF/$_.dll"}
$refs+=@("Foundation","Graphics","Media","Storage")|ForEach-Object {"/r:$env:windir/System32/WinMetadata/Windows.$_.winmd"}
& "$fx/csc.exe" /r:System.Runtime.WindowsRuntime.dll /r:System.Runtime.InteropServices.WindowsRuntime.dll /nologo /optimize+ /platform:x64 /target:winexe /win32icon:src/Brand/Diskbound.ico /resource:src/Brand/Diskbound.ico,Diskbound.ico /out:app/$OutputName /resource:src/Studio.xaml,Studio.xaml /resource:src/Brand/Mark.xaml,Mark.xaml /resource:src/Converter.xaml,Converter.xaml "/r:$fx/netstandard.dll" /r:app/Magick.NET.Core.dll /r:app/Magick.NET-Q8-x64.dll /r:System.Xaml.dll /r:System.Data.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.Linq.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/r:$fx/WPF/WindowsFormsIntegration.dll" "/r:$fx/WPF/ReachFramework.dll" "/r:$fx/WPF/System.Printing.dll" /r:System.Web.Extensions.dll /r:System.Runtime.dll $refs *.cs
if($LASTEXITCODE){throw 'Compilation failed'}
$exe=Join-Path $PSScriptRoot "app/$OutputName"
try{
 if(!('DiskboundShellUpdate' -as [type])){
  Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class DiskboundShellUpdate { [DllImport("shell32.dll",CharSet=CharSet.Unicode)] public static extern void SHChangeNotify(int evt,uint flags,string path,IntPtr unused); }'
 }
 $dir=Split-Path $exe
 foreach($iconPath in $exe,(Join-Path $dir 'Diskbound.ico')){
  [DiskboundShellUpdate]::SHChangeNotify(0x2000,0x1005,$iconPath,[IntPtr]::Zero)
 }
 [DiskboundShellUpdate]::SHChangeNotify(0x1000,0x1005,$dir,[IntPtr]::Zero)
}catch{Write-Warning "Explorer icon refresh failed: $_"}

if($SigningThumbprint){
    $cert=Get-Item -LiteralPath "Cert:\CurrentUser\My\$SigningThumbprint"
    if(!$cert.HasPrivateKey){throw 'The signing key is unavailable'}
    $result=Set-AuthenticodeSignature -FilePath $exe -Certificate $cert -HashAlgorithm SHA256 -TimestampServer 'http://timestamp.digicert.com'
    if($result.Status -ne 'Valid' -or !$result.TimeStamperCertificate){throw 'App signing or timestamp verification failed'}
}
