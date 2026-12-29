$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$stub=[Reflection.Assembly]::LoadFile((Resolve-Path DiskboundSetup.exe).Path)
function Get-EmbeddedDigest($assembly,$resource) {
 $stream=$assembly.GetManifestResourceStream($resource)
 if(!$stream){throw "Missing $resource"}
 try{(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash}finally{$stream.Dispose()}
}
$expected=(Get-FileHash installer/installed-files.sha256).Hash
if((Get-EmbeddedDigest $stub 'Diskbound.files') -ne $expected){throw 'Uninstaller manifest mismatch'}
$dir=(New-Item -ItemType Directory -Path ("vendor/uninstall-check-"+[guid]::NewGuid())).FullName
try {
Copy-Item app/Diskbound.ico $dir
Set-Content "$dir/LICENSE" 'modified'
Set-Content "$dir/personal.txt" 'mine'
$method=$stub.GetType('SetupApp').GetMethod('RemoveInstalledFiles',[Reflection.BindingFlags]'NonPublic,Static')
$retained=$method.Invoke($null,@($dir))
if($retained -ne 1 -or (Test-Path "$dir/Diskbound.ico") -or (Get-Content "$dir/LICENSE") -ne 'modified' -or (Get-Content "$dir/personal.txt") -ne 'mine'){throw 'Uninstaller fixture failed'}
Write-Host 'Verified uninstall preserved both modified and unrelated files and removed the original icon.'
$full=[Reflection.Assembly]::LoadFile((Resolve-Path Diskbound-Setup.exe).Path)
if((Get-EmbeddedDigest $full 'Diskbound.files') -ne $expected){throw 'Installer manifest mismatch'}
if((Get-EmbeddedDigest $full 'Diskbound.payload.zip') -ne (Get-FileHash Diskbound-Windows-preview.zip).Hash){throw 'Installer payload mismatch'}
Write-Host 'Verified both embedded inventories and the entire installer payload.'

if((Get-EmbeddedDigest $full 'Diskbound.stub.sha256') -ne (Get-FileHash installer/stub.sha256).Hash){throw 'Installer stub digest mismatch'}
if((Get-Content installer/stub.sha256 -Raw).Trim() -ne (Get-FileHash DiskboundSetup.exe).Hash){throw 'Stale stub digest'}
$type=$stub.GetType('SetupApp')
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$runtime=$type.GetMethod('RuntimeReady',$flags)
if(!$runtime.Invoke($null,@(1,'14.52.37025.0')) -or $runtime.Invoke($null,@(0,'14.52.37025.0')) -or $runtime.Invoke($null,@(1,'14.52.37024.0')) -or $runtime.Invoke($null,@(1,'unknown'))){throw 'Runtime prerequisite check failed'}
Write-Host 'Verified missing, malformed, outdated and matching runtime conditions.'
$activate=$type.GetMethod('Activate',$flags)
$verify=$type.GetMethod('VerifyPayload',$flags)
$local=$type.GetMethod('LocalFolder',$flags)
$dest="$dir\existing"
$stage="$dir\stage"
$token=[Threading.CancellationToken]::None
try{$null=$local.Invoke($null,@([IO.Path]::GetPathRoot($dir)));throw 'Root accepted'}catch [IO.IOException]{}
$null=New-Item -ItemType Directory -Path $dest,$stage
Set-Content "$dest/user.txt" "keep"
Set-Content "$stage/new.txt" "new"
try{$null=$activate.Invoke($null,@($stage,$dest,$false,$token));throw 'Nonempty path accepted'}catch [IO.IOException]{}
try{$null=$activate.Invoke($null,@($stage,$dest,$true,[Threading.CancellationToken]::new($true)));throw 'Ignored cancellation'}catch [System.OperationCanceledException]{}
try{$null=$activate.Invoke($null,@("$dir\absent",$dest,$true,$token));throw 'Expected missing stage'}catch [IO.IOException]{}
if((Get-Content "$dest/user.txt") -ne 'keep'){throw 'Rollback failed'}
$old=$activate.Invoke($null,@($stage,$dest,$true,$token))
if((Get-Content "$old/user.txt") -ne 'keep' -or (Get-Content "$dest/new.txt") -ne 'new'){throw 'Upgrade preservation failed'}
Write-Host 'Verified root and nonempty destination checks, cancel, rollback and upgrade.'
$package=Join-Path $dir 'package'
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path 'Diskbound-Windows-preview.zip').Path,$package)
$null=$verify.Invoke($null,@("$package\app"))
if((Get-FileHash "$package\DiskboundSetup.exe").Hash -ne (Get-FileHash DiskboundSetup.exe).Hash){throw 'Packaged stub mismatch'}
Set-Content "$package\app\Diskbound.ico" 'changed'
try{$null=$verify.Invoke($null,@("$package\app"));throw 'Changed payload accepted'}catch [IO.InvalidDataException]{}
Write-Host 'Verified clean payload and rejection of a changed file.'
Copy-Item app/Diskbound.ico "$package\app\Diskbound.ico" -Force
$install="$dir\clean"
$null=$activate.Invoke($null,@("$package\app",$install,$false,$token))
$exe="$install\Diskbound.exe"
if((Get-FileHash $exe).Hash -ne (Get-FileHash app/Diskbound.exe).Hash){throw 'Installed binary mismatch'}
$profileName="Software\DiskboundSetupTest-"+[guid]::NewGuid().ToString()
$fixture=[Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($profileName)
try{
 $register=$type.GetMethod('RegisterApp',$flags)
 $unregister=$type.GetMethod('RemoveRegistration',$flags)
 $appKey='Software\Classes\Applications\Diskbound.exe'
 $cmd="$appKey\shell\open\command"
 $uninstall='Software\Microsoft\Windows\CurrentVersion\Uninstall\Diskbound'
 $null=$register.Invoke($null,@($fixture,$install,$exe,$false))
 if($fixture.OpenSubKey($appKey)){throw 'Unexpected file association'}
 $null=$register.Invoke($null,@($fixture,$install,$exe,$true))
 function Get-TestRegistration($path,$name){
   $k=$fixture.OpenSubKey($path)
   if($k){try{return $k.GetValue($name)}finally{$k.Dispose()}}
 }
 if((Get-TestRegistration $cmd '') -ne ('"'+$exe+'" "%1"') -or (Get-TestRegistration $uninstall 'DisplayVersion') -ne '0.1.2'){throw 'Wrong registration'}
 $key=$fixture.OpenSubKey("$appKey\SupportedTypes",$true)
 try{$key.SetValue('.personal','retain')}finally{$key.Dispose()}
 $null=$unregister.Invoke($null,@($fixture,$old,$exe))
 if(!(Get-TestRegistration $cmd '')){throw 'Incorrect path removed association'}
 $null=$unregister.Invoke($null,@($fixture,$install,$exe))
 if((Get-TestRegistration $cmd '') -or (Get-TestRegistration $uninstall 'DisplayVersion') -or (Get-TestRegistration "$appKey\SupportedTypes" '.personal') -ne 'retain'){throw 'Association cleanup failed'}
}finally{
 $fixture.Dispose()
 if($profileName -match '^Software\\DiskboundSetupTest-[0-9a-f-]{36}$'){[Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($profileName,$false)}
}
Set-Content "$install\personal.txt" 'keep'
Set-Content "$install\Diskbound.ico" 'modified'
$null=$method.Invoke($null,@($install))
if((Test-Path $exe) -or (Get-Content "$install\personal.txt") -ne 'keep' -or (Get-Content "$install\Diskbound.ico") -ne 'modified' -or @(Get-ChildItem -LiteralPath $install -File -Recurse).Count -ne 2){throw 'Full inventory removal failed'}
Write-Host 'Verified clean staged activation, temporary registration, associations and full inventory removal.'
} finally {
 $real=(Resolve-Path -LiteralPath $dir).Path
 if((Split-Path $real -Parent) -eq (Resolve-Path 'vendor').Path -and (Split-Path $real -Leaf) -match '^uninstall-check-[0-9a-f-]{36}$' -and !((Get-Item -LiteralPath $real).Attributes -band [IO.FileAttributes]::ReparsePoint)){
  Remove-Item -LiteralPath $real -Recurse -Force
 }
}
