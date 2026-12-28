param([switch]$TestCopy)
$ErrorActionPreference='Stop'
# The x64 qpdf package was built with the 14.52 runtime.
$registry = [Microsoft.Win32.RegistryKey]::OpenBaseKey('LocalMachine','Registry64')
$runtime = $registry.OpenSubKey('SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64')
if (-not $runtime -or $runtime.GetValue('Installed') -ne 1 -or [version]($runtime.GetValue('Version').TrimStart('v')) -lt [version]'14.52.37025.0') {
    throw 'Install or update the Microsoft Visual C++ x64 Redistributable from https://aka.ms/vc14/vc_redist.x64.exe and then run Install.cmd again.'
}
if(!$TestCopy){
    Start-Process -FilePath (Join-Path $PSScriptRoot "DiskboundSetup.exe") -WorkingDirectory $PSScriptRoot -Wait
    return
}
$folder=Join-Path $env:TEMP ([guid]::NewGuid().ToString())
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
return $folder
