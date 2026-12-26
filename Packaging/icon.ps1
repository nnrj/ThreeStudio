# Render the three stacked panes into a multi-resolution Windows application icon.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
function New-IconLayer([int]$Size) {
    $bitmap = [System.Drawing.Bitmap]::new($Size,$Size)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $stream = [IO.MemoryStream]::new()
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $brush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(49,83,208))
    try {
        $graphics.SmoothingMode = 'AntiAlias'
        $graphics.ScaleTransform(($Size/64.0),($Size/64.0))
        $path.AddArc(2,2,24,24,180,90)
        $path.AddArc(38,2,24,24,270,90)
        $path.AddArc(38,38,24,24,0,90)
        $path.AddArc(2,38,24,24,90,90)
        $path.CloseFigure()
        $graphics.FillPath($brush,$path)
        foreach ($i in 2,1,0) {
            $dy = $i*10
            $brush.Color = @([Drawing.Color]::White,[Drawing.Color]::FromArgb(172,217,255),[Drawing.Color]::FromArgb(94,224,218))[$i]
            $points = [Drawing.Point[]]@([Drawing.Point]::new(11,(21+$dy)),[Drawing.Point]::new(32,(11+$dy)),
                [Drawing.Point]::new(53,(21+$dy)),[Drawing.Point]::new(32,(32+$dy)))
            $graphics.FillPolygon($brush,$points)
            if ($i -gt 0) {
                $brush.Color = [Drawing.Color]::FromArgb(49,83,208)
                $graphics.TranslateTransform(0,-6)
                $graphics.FillPolygon($brush,$points)
                $graphics.TranslateTransform(0,6)
            }
        }
        $bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
        return ,$stream.ToArray()
    } finally {
        $brush.Dispose()
        $path.Dispose()
        $stream.Dispose()
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}
$sizes = 16,24,32,48,64,128,256
$dest = Join-Path (Split-Path $PSScriptRoot -Parent) 'build\studio.ico'
$writer = [IO.BinaryWriter]::new([IO.File]::Create($dest))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Length)
    $offset = 6 + 16*$sizes.Length
    $layers = @()
    foreach ($size in $sizes) {
        $layer = New-IconLayer $size
        $layers += ,$layer
        $writer.Write([byte]($size % 256))
        $writer.Write([byte]($size % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$layer.Length)
        $writer.Write([uint32]$offset)
        $offset += $layer.Length
    }
    foreach ($layer in $layers) { $writer.Write([byte[]]$layer) }
} finally { $writer.Dispose() }
