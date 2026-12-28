param([ValidateSet('Diskbound.exe','DiskboundPreview.exe')][string]$OutputName='Diskbound.exe',[switch]$Timings)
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
$items=@('<< /Type /Catalog /Pages 2 0 R >>','<< /Type /Pages /Kids [3 0 R] /Count 1 >>','<< /Type /Page /Parent 2 0 R /MediaBox [0 0 400 400] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R /Annots [6 0 R] >>','<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',"<< /Length $($txt.Length) >>${nl}stream${nl}${txt}endstream",'<< /Type /Annot /Subtype /Text /Rect [12 12 20 20] /Contents (PrivateTestNote) >>','<< /Author (PrivateTestAuthor) >>')
$pdf="%PDF-1.4$nl"
$xref="xref${nl}0 8${nl}0000000000 65535 f $nl"
$i=1
foreach($obj in $items){
 $xref+=$pdf.Length.ToString('D10')+" 00000 n $nl"
 $pdf+="$i 0 obj${nl}$obj${nl}endobj$nl"
 $i++
}
$pdf+=$xref+"trailer${nl}<< /Size 8 /Root 1 0 R /Info 7 0 R >>${nl}startxref${nl}"+$pdf.Length+"${nl}%%EOF$nl"
[IO.File]::WriteAllText("$dir/sample.pdf",$pdf,[Text.Encoding]::ASCII)
& "$PSScriptRoot/app/ffmpeg/ffmpeg.exe" -nostdin -loglevel error -f lavfi -i 'testsrc2=size=160x96:rate=12:duration=1.5' -f lavfi -i 'sine=frequency=480:duration=1.5' -c:v libx264 -pix_fmt yuv420p -c:a aac -shortest "$dir/Sound & video.mp4"
if($LASTEXITCODE){throw 'Could not prepare conversion fixture'}
& "$PSScriptRoot/app/ffmpeg/ffmpeg.exe" -nostdin -loglevel error -i "$dir/motion.mp4" -t 0.5 "$dir/anim.gif"
Copy-Item src/Brand/Diskbound.svg "$dir/mark.svg"
$mode=''
if($Timings){
 $large=[Drawing.Bitmap]::new(3200,2000)
 $g=[Drawing.Graphics]::FromImage($large)
 $brush=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,0),[Drawing.Point]::new(3200,2000),[Drawing.Color]::Salmon,[Drawing.Color]::SlateBlue)
 $g.FillRectangle($brush,0,0,3200,2000)
 $large.Save("$dir/large.jpg",[Drawing.Imaging.ImageFormat]::Jpeg)
 $brush.Dispose()
 $g.Dispose()
 $large.Dispose()
 $mode=" --timings"
}
$p=Start-Process (Resolve-Path "app/$OutputName") -ArgumentList "--test `"$dir`"$mode" -WindowStyle Hidden -PassThru
if(!$p.WaitForExit(600000)){throw 'timeout'}
$p.ExitCode
if(Test-Path "$dir/error.txt"){Get-Content "$dir/error.txt" -First 5}
if($p.ExitCode -ne 0){throw "Test failed"}
if(!$Timings){
 $metadata=& "$PSScriptRoot/app/qpdf/qpdf.exe" --json "$dir/redacted.pdf"
 if($LASTEXITCODE -or ($metadata -match 'PrivateTestNote|PrivateTestAuthor|/Annots')){throw 'Check redacted metadata and annotations'}
}
if($Timings){Get-Content "$dir/timings.txt"}else{Get-ChildItem $dir -Name}







