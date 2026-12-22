$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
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
