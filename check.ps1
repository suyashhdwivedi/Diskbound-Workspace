param([ValidateSet('Diskbound.exe','DiskboundPreview.exe')][string]$OutputName='Diskbound.exe')
$ErrorActionPreference='Stop'
$dir=New-Item -ItemType Directory (Join-Path $env:TEMP ("Diskbound-test"+[guid]::NewGuid().ToString().Substring(0,6)))
$dir.FullName
Copy-Item tests/* $dir
if(Test-Path vendor/example.heic){Copy-Item vendor/example.heic "$dir/still.heic"}
Add-Type -AssemblyName System.Drawing
$photo=[Drawing.Bitmap]::new(600,300)
$g=[Drawing.Graphics]::FromImage($photo)
$g.Clear([Drawing.Color]::DarkSlateBlue)
$g.FillEllipse([Drawing.Brushes]::Coral,100,45,200,200)
$photo.Save("$dir/test.png",[Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$photo.Dispose()
$nl=[char]10
$txt="BT /F1 24 Tf 50 320 Td (Diskbound - Review) Tj ET$nl"
$items=@('<< /Type /Catalog /Pages 2 0 R >>','<< /Type /Pages /Kids [3 0 R] /Count 1 >>','<< /Type /Page /Parent 2 0 R /MediaBox [0 0 400 400] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>','<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',"<< /Length $($txt.Length) >>${nl}stream${nl}${txt}endstream")
$pdf="%PDF-1.4$nl"
$xref="xref${nl}0 6${nl}0000000000 65535 f $nl"
$i=1
foreach($obj in $items){
 $xref+=$pdf.Length.ToString('D10')+" 00000 n $nl"
 $pdf+="$i 0 obj${nl}$obj${nl}endobj$nl"
 $i++
}
$pdf+=$xref+"trailer${nl}<< /Size 6 /Root 1 0 R >>${nl}startxref${nl}"+$pdf.Length+"${nl}%%EOF$nl"
[IO.File]::WriteAllText("$dir/sample.pdf",$pdf,[Text.Encoding]::ASCII)
& "$PSScriptRoot/app/ffmpeg/ffmpeg.exe" -nostdin -loglevel error -f lavfi -i 'testsrc2=size=160x96:rate=12:duration=1.5' -f lavfi -i 'sine=frequency=480:duration=1.5' -c:v libx264 -pix_fmt yuv420p -c:a aac -shortest "$dir/Sound & video.mp4"
if($LASTEXITCODE){throw 'Could not prepare conversion fixture'}
& "$PSScriptRoot/app/ffmpeg/ffmpeg.exe" -nostdin -loglevel error -i "$dir/motion.mp4" -t 0.5 "$dir/anim.gif"
Copy-Item src/Brand/Diskbound.svg "$dir/mark.svg"
$p=Start-Process (Resolve-Path "app/$OutputName") -ArgumentList "--test `"$dir`"" -WindowStyle Hidden -PassThru
if(!$p.WaitForExit(240000)){throw 'timeout'}
$p.ExitCode
if(Test-Path "$dir/error.txt"){Get-Content "$dir/error.txt" -First 5}
if($p.ExitCode -ne 0){throw "Test failed"}
Get-ChildItem $dir -Name







