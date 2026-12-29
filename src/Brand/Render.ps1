$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
# Generate all Windows artwork from the simple gradient paths in Diskbound.svg.
[xml]$svg=Get-Content -LiteralPath "$PSScriptRoot/Diskbound.svg" -Raw
$paths=foreach($p in $svg.svg.path){
 if($p.fill -notmatch '^url\(#(\w+)\)$' -or $p.'fill-rule' -ne 'evenodd'){throw 'Unsupported logo path'}
 $id=$Matches[1]
 $g=$svg.svg.defs.linearGradient | Where-Object {$_.id -eq $id}
 if(!$g -or $g.x1 -ne '0%' -or $g.y1 -ne '0%' -or $g.x2 -ne '32%' -or $g.y2 -ne '100%'){throw "Unexpected gradient $id"}
 $colors=foreach($stop in $g.stop){'<GradientStop Offset="{0}" Color="{1}"/>' -f $stop.offset,$stop.'stop-color'}
 '<Path Data="{0}"><Path.Fill><LinearGradientBrush StartPoint="0,0" EndPoint="0.32,1">{1}</LinearGradientBrush></Path.Fill></Path>' -f $p.d,($colors -join '')
}
$markup='<Viewbox xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Width="28" Height="28"><Canvas Width="32" Height="32">{0}</Canvas></Viewbox>' -f ($paths -join '')
[IO.File]::WriteAllText("$PSScriptRoot/Mark.xaml",$markup)
$mark=[Windows.Markup.XamlReader]::Parse((Get-Content "$PSScriptRoot/Mark.xaml" -Raw))
$sizes=16,20,24,32,40,48,64,96,128,256
$images=@{}
foreach($n in ($sizes+1024)){
 $mark.Width=$mark.Height=$n
 $mark.Measure([Windows.Size]::new($n,$n))
 $mark.Arrange([Windows.Rect]::new(0,0,$n,$n))
 $mark.UpdateLayout()
 $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($n,$n,96,96,[Windows.Media.PixelFormats]::Pbgra32)
 $bitmap.Render($mark)
 $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
 $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
 $mem=[IO.MemoryStream]::new()
 $png.Save($mem)
 $images[$n]=$mem.ToArray()
 $mem.Dispose()
}
[IO.File]::WriteAllBytes("$PSScriptRoot/Diskbound.png",$images[1024])
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot/Diskbound.ico"))
try{
 $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count)
 $offset=6+16*$sizes.Count
 foreach($n in $sizes){
  $writer.Write([byte]($n%256));$writer.Write([byte]($n%256));$writer.Write([uint16]0)
  $writer.Write([uint16]1);$writer.Write([uint16]32)
  $writer.Write([int]$images[$n].Length);$writer.Write([int]$offset)
  $offset+=$images[$n].Length
 }
 foreach($n in $sizes){$writer.Write([byte[]]$images[$n])}
}finally{$writer.Dispose()}


# A public desktop-only checkout has no website directory.
$web=Join-Path $PSScriptRoot '../../website/assets'
if(Test-Path -LiteralPath $web -PathType Container){
 foreach($ext in 'ico','png','svg'){
  Copy-Item -LiteralPath "$PSScriptRoot/Diskbound.$ext" -Destination $web -Force
 }
}
