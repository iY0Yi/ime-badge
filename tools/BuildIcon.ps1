$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$sizes = 16,20,24,32,40,48,64,96,128,256
$source = [Drawing.Bitmap]::new('assets/icon512px.png')
$small = [Drawing.Bitmap]::new('assets/icon16px.png')
if ($source.Size -ne [Drawing.Size]::new(512,512) -or $small.Height -ne 16 -or $small.Width -notin 16,17) {
    throw 'Expected 512px and 16px square PNGs.'
}

$frames = foreach ($size in $sizes) {
    if ($size -eq 16) {
        # The 17x16 export has a nearly transparent extra column on the left.
        $crop = $small.Clone([Drawing.Rectangle]::new(($small.Width-16),0,16,16),[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $buffer = [IO.MemoryStream]::new()
        $crop.Save($buffer,[Drawing.Imaging.ImageFormat]::Png)
        ,$buffer.ToArray()
        $crop.Dispose()
        $buffer.Dispose()
        $small.Dispose()
        continue
    }
    $frame = [Drawing.Bitmap]::new($size,$size)
    $graphics = [Drawing.Graphics]::FromImage($frame)
    $edges = [Drawing.Imaging.ImageAttributes]::new()
    $buffer = [IO.MemoryStream]::new()
    try {
        $edges.SetWrapMode('TileFlipXY')
        $graphics.InterpolationMode = 'HighQualityBicubic'
        $graphics.PixelOffsetMode = 'Half'
        $graphics.DrawImage($source,[Drawing.Rectangle]::new(0,0,$size,$size),0,0,512,512,[Drawing.GraphicsUnit]::Pixel,$edges)
        $frame.Save($buffer,[Drawing.Imaging.ImageFormat]::Png)
        ,$buffer.ToArray()
    } finally {
        $buffer.Dispose()
        $edges.Dispose()
        $graphics.Dispose()
        $frame.Dispose()
    }
}
$source.Dispose()
$writer = [IO.BinaryWriter]::new([IO.File]::Create('assets/IMEBadge.ico'))
try {
    $writer.Write([short]0)
    $writer.Write([short]1)
    $writer.Write([short]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i=0; $i -lt $sizes.Count; $i++) {
        # Width and height use zero for 256px.
        $writer.Write([byte]($sizes[$i] % 256))
        $writer.Write([byte]($sizes[$i] % 256))
        $writer.Write([short]0)
        $writer.Write([short]1)
        $writer.Write([short]32)
        $writer.Write([int]$frames[$i].Length)
        $writer.Write([int]$offset)
        $offset += $frames[$i].Length
    }
    foreach ($frame in $frames) { $writer.Write([byte[]]$frame) }
} finally { $writer.Dispose() }
