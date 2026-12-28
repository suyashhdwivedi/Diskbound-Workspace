param([switch]$BuildFull,[string]$SigningThumbprint)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:windir/Microsoft.NET/Framework64/v4.0.30319"
$refs=@('WindowsBase','PresentationCore','PresentationFramework')|ForEach-Object {"/r:$fx/WPF/$_.dll"}
$manifest="installer/installed-files.sha256"
$resources=@("/resource:src/Brand/Diskbound.ico,Diskbound.ico","/resource:$manifest,Diskbound.files")
if($BuildFull){
    $output="Diskbound-Setup.exe"
    (Get-FileHash -LiteralPath DiskboundSetup.exe).Hash | Set-Content -LiteralPath installer/stub.sha256 -Encoding ascii
    $resources+="/resource:installer/stub.sha256,Diskbound.stub.sha256"
    $resources+="/resource:Diskbound-Windows-preview.zip,Diskbound.payload.zip"
}else{
    $output="DiskboundSetup.exe"
    python Redistribution/rebuild-windows-zip.py --manifest
    if($LASTEXITCODE){throw 'Could not build the uninstall file list'}
}
$temp=$output.Replace('.exe','.building.exe')
& "$fx/csc.exe" /nologo /optimize+ /platform:x64 /target:winexe /win32icon:src/Brand/Diskbound.ico /out:$temp /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:Microsoft.CSharp.dll $resources $refs installer\Setup.cs
if($LASTEXITCODE){throw 'Setup compilation failed'}
if($SigningThumbprint){
    $cert=Get-Item -LiteralPath "Cert:\CurrentUser\My\$SigningThumbprint"
    if(!$cert.HasPrivateKey){throw 'The signing key is unavailable'}
    $result=Set-AuthenticodeSignature -FilePath $temp -Certificate $cert -HashAlgorithm SHA256 -TimestampServer 'http://timestamp.digicert.com'
    if($result.Status -ne 'Valid' -or !$result.TimeStamperCertificate){throw 'Installer signing or timestamp verification failed'}
}
Move-Item -LiteralPath $temp -Destination $output -Force
Write-Host "Built $output"
