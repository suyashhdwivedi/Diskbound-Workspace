param([switch]$BuildFull)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:windir/Microsoft.NET/Framework64/v4.0.30319"
$refs=@('WindowsBase','PresentationCore','PresentationFramework')|ForEach-Object {"/r:$fx/WPF/$_.dll"}
& "$fx/csc.exe" /nologo /optimize+ /platform:x64 /target:winexe /win32icon:src/Brand/Diskbound.ico /resource:src/Brand/Diskbound.ico,Diskbound.ico /out:DiskboundSetup.exe /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:Microsoft.CSharp.dll $refs installer\Setup.cs
if($LASTEXITCODE){throw 'Setup compilation failed'}
Write-Host "Built DiskboundSetup.exe ($((Get-Item 'DiskboundSetup.exe').Length) bytes)"

if($BuildFull){
 $payload = Join-Path $PSScriptRoot 'Diskbound-Windows-preview.zip'
 if(-not (Test-Path $payload)){ throw "Missing $payload — rebuild preview ZIP first." }
 $outExe = Join-Path $PSScriptRoot 'Diskbound-Setup.exe'
 $tmpExe = "$outExe.tmp"
 $stub = [IO.File]::OpenRead((Join-Path $PSScriptRoot 'DiskboundSetup.exe'))
 $zip  = [IO.File]::OpenRead($payload)
 $out  = [IO.File]::Create($tmpExe)
 try {
  $stub.CopyTo($out)
  $offset = $out.Position
  $zip.CopyTo($out)
  $offBytes = [BitConverter]::GetBytes([long]$offset)
  $magic = [Text.Encoding]::ASCII.GetBytes('DBPKG001')
  $out.Write($offBytes, 0, 8)
  $out.Write($magic, 0, 8)
 } finally {
  $out.Dispose(); $zip.Dispose(); $stub.Dispose()
 }
 Move-Item -LiteralPath $tmpExe -Destination $outExe -Force
 Write-Host "Built standalone Diskbound-Setup.exe ($([math]::Round((Get-Item $outExe).Length/1MB,1)) MB)"
}
