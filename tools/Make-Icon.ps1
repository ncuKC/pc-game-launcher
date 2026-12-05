param([string]$Root = (Resolve-Path "$PSScriptRoot/..").Path)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
function New-IconImage([int]$size){
 $bitmap=New-Object System.Drawing.Bitmap($size,$size,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
 $graphics=[System.Drawing.Graphics]::FromImage($bitmap)
 $graphics.SmoothingMode=[System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
 $graphics.Clear([System.Drawing.Color]::Transparent)
 $rect=New-Object System.Drawing.RectangleF([single]($size*0.04),[single]($size*0.04),[single]($size*0.92),[single]($size*0.92))
 $back=New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect,[System.Drawing.Color]::FromArgb(255,32,52,78),[System.Drawing.Color]::FromArgb(255,8,13,21),[single]90)
 $graphics.FillEllipse($back,$rect)
 $pen=New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255,102,192,244),[single][Math]::Max(1,$size*0.045))
 $graphics.DrawEllipse($pen,$rect)
 $points=[System.Drawing.PointF[]]@(
  (New-Object System.Drawing.PointF([single]($size*0.41),[single]($size*0.29))),
  (New-Object System.Drawing.PointF([single]($size*0.41),[single]($size*0.71))),
  (New-Object System.Drawing.PointF([single]($size*0.74),[single]($size*0.50)))
 )
 $graphics.FillPolygon([System.Drawing.Brushes]::White,$points)
 $stream=New-Object System.IO.MemoryStream
 $bitmap.Save($stream,[System.Drawing.Imaging.ImageFormat]::Png)
 $bytes=$stream.ToArray()
 $stream.Dispose();$pen.Dispose();$back.Dispose();$graphics.Dispose();$bitmap.Dispose()
 return ,$bytes
}
$sizes=@(16,24,32,48,64,128,256)
$images=@()
foreach($size in $sizes){$images+=,(New-IconImage $size)}
$path=Join-Path $Root 'src/launcher.ico'
$file=[System.IO.File]::Create($path)
$writer=New-Object System.IO.BinaryWriter($file)
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count
for($i=0;$i -lt $sizes.Count;$i++){
 $size=$sizes[$i]
 $dimension=if($size -ge 256){[byte]0}else{[byte]$size}
 $writer.Write($dimension)
 $writer.Write($dimension)
 $writer.Write([byte]0)
 $writer.Write([byte]0)
 $writer.Write([uint16]1)
 $writer.Write([uint16]32)
 $writer.Write([uint32]$images[$i].Length)
 $writer.Write([uint32]$offset)
 $offset+=$images[$i].Length
}
foreach($image in $images){$writer.Write([byte[]]$image)}
$writer.Dispose()
$file.Dispose()
