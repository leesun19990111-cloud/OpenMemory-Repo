$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$assetRoot=Join-Path $PSScriptRoot 'assets'
$source=[Drawing.Image]::FromFile((Join-Path $assetRoot 'OpenMemory.png'))
$sizes=@(16,24,32,48,64,128,256)
$images=New-Object 'Collections.Generic.List[byte[]]'
try {
 foreach($size in $sizes){
  $bitmap=New-Object Drawing.Bitmap($size,$size,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $graphics=[Drawing.Graphics]::FromImage($bitmap)
  $memory=New-Object IO.MemoryStream
  try{$graphics.Clear([Drawing.Color]::Transparent);$graphics.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic;$graphics.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality;$graphics.DrawImage($source,0,0,$size,$size);$bitmap.Save($memory,[Drawing.Imaging.ImageFormat]::Png);$images.Add($memory.ToArray())}finally{$memory.Dispose();$graphics.Dispose();$bitmap.Dispose()}
 }
 $file=[IO.File]::Create((Join-Path $assetRoot 'OpenMemory.ico'));$writer=New-Object IO.BinaryWriter($file)
 try{$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count);$offset=6+16*$sizes.Count
  for($i=0;$i -lt $sizes.Count;$i++){$dimension=if($sizes[$i] -eq 256){0}else{$sizes[$i]};$writer.Write([byte]$dimension);$writer.Write([byte]$dimension);$writer.Write([byte]0);$writer.Write([byte]0);$writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([uint32]$images[$i].Length);$writer.Write([uint32]$offset);$offset+=$images[$i].Length}
  foreach($bytes in $images){$writer.Write($bytes)}
 }finally{$writer.Dispose();$file.Dispose()}
}finally{$source.Dispose()}
Write-Output 'Packaged Windows icon sizes: 16, 24, 32, 48, 64, 128, 256'
