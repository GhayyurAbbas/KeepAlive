# Draws the KeepAlive icon (the same design as logo.svg) at every size Windows uses and writes
# src/KeepAlive/KeepAlive.ico and assets/logo-256.png. Run from the repository root: pwsh assets/make-icon.ps1
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'

function Draw([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $k = $size / 32.0
    $pad = if ($size -le 16) { 0.5 } else { 2 * $k }
    $rect = New-Object System.Drawing.RectangleF $pad, $pad, ($size - 2 * $pad), ($size - 2 * $pad)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF (4 * $k), (2 * $k)),
        (New-Object System.Drawing.PointF (28 * $k), (30 * $k)),
        ([System.Drawing.Color]::FromArgb(0x3C, 0xC2, 0x3A)), ([System.Drawing.Color]::FromArgb(0x0B, 0x7A, 0x08))
    $g.FillEllipse($brush, $rect)
    # Small sizes get a slightly bolder tick so it stays readable.
    $width = if ($size -le 24) { 4.2 * $k } else { 3.4 * $k }
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), $width
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $pts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF (9.5 * $k), (16.5 * $k)),
        (New-Object System.Drawing.PointF (14 * $k), (21 * $k)),
        (New-Object System.Drawing.PointF (22.5 * $k), (11.5 * $k)))
    $g.DrawLines($pen, $pts)
    $g.Dispose()
    return $bmp
}

function PngBytes($bmp) {
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    return ,$ms.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$images = foreach ($s in $sizes) { $b = Draw $s; ,(PngBytes $b); $b.Dispose() }

# ICO: header, one directory entry per image, then the PNG images.
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $images[$i].Length
    $w.Write([byte]($s % 256)); $w.Write([byte]($s % 256)) # 0 means 256
    $w.Write([byte]0); $w.Write([byte]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$len); $w.Write([uint32]$offset)
    $offset += $len
}
foreach ($img in $images) { $w.Write($img) }
$w.Flush()
[IO.File]::WriteAllBytes((Join-Path $PWD 'src/KeepAlive/KeepAlive.ico'), $out.ToArray())
[IO.File]::WriteAllBytes((Join-Path $PWD 'assets/logo-256.png'), $images[-1])
"Wrote src/KeepAlive/KeepAlive.ico ($($sizes -join ', ') px) and assets/logo-256.png"
