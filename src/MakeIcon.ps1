# Render the website's Lucide anchor geometry at each Windows shell icon size.
Add-Type -AssemblyName PresentationCore,WindowsBase
$ErrorActionPreference='Stop'
$sizes=16,20,24,32,40,48,64,96,128,256
$buffers=foreach($size in $sizes){
  $v=[Windows.Media.DrawingVisual]::new()
  $dc=$v.RenderOpen()
  $dc.PushTransform([Windows.Media.ScaleTransform]::new($size/28,$size/28))
  $navy=[Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString('#0C2033'))
  $gold=[Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString('#FFC367'))
  $dc.DrawRoundedRectangle($navy,$null,[Windows.Rect]::new(0,0,28,28),6,6)
  $dc.PushTransform([Windows.Media.TranslateTransform]::new(2,2))
  $pen=[Windows.Media.Pen]::new($gold,2.1)
  $pen.StartLineCap=$pen.EndLineCap=$pen.LineJoin='Round'
  $dc.DrawGeometry($null,$pen,[Windows.Media.Geometry]::Parse('M12 6v16 M19 13l2-1a9 9 0 0 1-18 0l2 1 M9 11h6'))
  $dc.DrawEllipse($null,$pen,[Windows.Point]::new(12,4),2,2)
  $dc.Pop()
  $dc.Pop()
  $dc.Close()
  $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
  $bitmap.Render($v)
  $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
  $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
  $ms=[IO.MemoryStream]::new()
  $png.Save($ms)
  ,$ms.ToArray()
  $ms.Dispose()
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'anchor.ico')))
try {
  $writer.Write([uint16]0)
  $writer.Write([uint16]1)
  $writer.Write([uint16]$sizes.Count)
  $offset=6+16*$sizes.Count
  for($i=0;$i -lt $sizes.Count;$i++){
    $dim=[byte]($sizes[$i]%256)
    $writer.Write($dim)
    $writer.Write($dim)
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([int]$buffers[$i].Length)
    $writer.Write([int]$offset)
    $offset+=$buffers[$i].Length
  }
  foreach($bytes in $buffers){$writer.Write([byte[]]$bytes)}
} finally { $writer.Dispose() }
