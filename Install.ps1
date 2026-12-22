param([switch]$TestCopy)
$ErrorActionPreference='Stop'
# The x64 qpdf package was built with the 14.52 runtime.
$registry = [Microsoft.Win32.RegistryKey]::OpenBaseKey('LocalMachine','Registry64')
$runtime = $registry.OpenSubKey('SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64')
if (-not $runtime -or $runtime.GetValue('Installed') -ne 1 -or [version]($runtime.GetValue('Version').TrimStart('v')) -lt [version]'14.52.37029.0') {
    throw 'Install or update the Microsoft Visual C++ x64 Redistributable from https://aka.ms/vc14/vc_redist.x64.exe and then run Install.cmd again.'
}
$folder=Join-Path $env:LOCALAPPDATA 'Programs/Diskbound'
if($TestCopy){$folder=Join-Path $env:TEMP ([guid]::NewGuid().ToString())}
New-Item -ItemType Directory -Path $folder -Force|Out-Null
$exe=Join-Path $folder 'Diskbound.exe'
if(Get-Process Diskbound -ErrorAction SilentlyContinue|Where-Object Path -eq $exe){throw 'Close Diskbound before installing the update.'}
foreach($file in 'office','resvg.exe','Magick.Native-Q8-x64.dll','Magick.NET.Core.dll','Magick.NET-Q8-x64.dll','Diskbound.ico','ffmpeg','plugins','qpdf','libvlc.dll','libvlccore.dll','pdfium.dll','LICENSE','licenses','PDFium-LICENSE.txt','Diskbound.exe'){
 $src=Join-Path $PSScriptRoot "app/$file"
 if($file -eq 'office' -or $file -eq 'qpdf'){
  $target=Join-Path $folder $file
  New-Item -ItemType Directory -Path $target -Force|Out-Null
  Get-ChildItem -LiteralPath $src -Recurse -File | Where-Object {
   $_.Extension -notin '.dmp','.log','.tmp' -and $_.Name -notmatch '^(vcruntime|msvcp|vccorlib|concrt)140.*\.dll$'
  } | ForEach-Object {
   $rel=$_.FullName.Substring($src.Length).TrimStart('\','/')
   $dst=Join-Path $target $rel
   New-Item -ItemType Directory -Path (Split-Path $dst) -Force|Out-Null
   Copy-Item -LiteralPath $_.FullName -Destination $dst -Force
  }
 } else {
  Copy-Item -LiteralPath $src -Destination $folder -Recurse -Force
 }
}
if($TestCopy){return $folder}
$shortcut=(New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'Diskbound Workspace.lnk'))
$shortcut.TargetPath=$exe
$shortcut.IconLocation=(Join-Path $folder 'Diskbound.ico')+',0'
$shortcut.WorkingDirectory=$folder
$shortcut.Save()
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
$base='HKCU:/Software/Classes/Applications/Diskbound.exe'
New-Item "$base/shell/open/command" -Force |Out-Null
Set-Item "$base/shell/open/command" -Value ('"'+$exe+'" "%1"')
New-Item "$base/SupportedTypes" -Force|Out-Null
foreach($ext in '.zip','.cbz','.epub','.srt','.vtt','.ass','.sub','.psd','.ico','.dng','.cr2','.nef','.arw','.orf','.rw2','.jp2','.qoi','.tga','.txt','.md','.markdown','.csv','.tsv','.json','.xml','.log','.odt','.ods','.odp','.odg','.doc','.ppt','.xls','.rtf','.pps','.ppsx','.heif','.heic','.avif','.svg','.webp','.pdf','.png','.jpeg','.jpg','.bmp','.gif','.tif','.tiff','.docx','.xlsx','.pptx','.mp4','.mov','.mkv','.webm','.avi','.m4v','.wmv','.flv','.mpeg','.mpg','.ts','.mp3','.wav','.flac','.ogg','.aac','.m4a','.opus'){
 New-ItemProperty "$base/SupportedTypes" -Name $ext -Value '' -Force|Out-Null
}
Write-Host 'Installed Diskbound Workspace. Open it from the Start menu.'







