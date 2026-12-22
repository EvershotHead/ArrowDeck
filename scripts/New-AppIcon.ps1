# Generates an original multi-size ArrowDeck.ico (dark tactical square with directional ticks and central arrow).
# 100% original geometry drawn with System.Drawing; no game assets or trademarks used. MIT licensed.
[CmdletBinding()]
param(
    [string]$OutputPath = (Join-Path $PSScriptRoot "..\assets\app\ArrowDeck.ico")
)

Add-Type -AssemblyName System.Drawing

function New-ArrowDeckBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [double]$size
    # Outer rounded square background
    $margin = $s * 0.06
    $side = $s - 2 * $margin
    $rect = New-Object System.Drawing.RectangleF($margin, $margin, $side, $side)
    $radius = $s * 0.18
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    $bgBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 22, 28, 35))
    $g.FillPath($bgBrush, $path)

    $penBorder = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 94, 128, 150)), ([Math]::Max(1, $s * 0.035))
    $g.DrawPath($penBorder, $path)

    # Four subtle directional tick bars (top/bottom/left/right perimeter accents in tactical amber)
    $amber = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 232, 184, 64))
    $tickW = $s * 0.18
    $tickH = $s * 0.045
    $cx = $s * 0.5
    $cy = $s * 0.5
    $g.FillRectangle($amber, $cx - $tickW / 2, $margin + $s * 0.08, $tickW, $tickH)
    $g.FillRectangle($amber, $cx - $tickW / 2, $rect.Bottom - $s * 0.08 - $tickH, $tickW, $tickH)
    $g.FillRectangle($amber, $margin + $s * 0.08, $cy - $tickW / 2, $tickH, $tickW)
    $g.FillRectangle($amber, $rect.Right - $s * 0.08 - $tickH, $cy - $tickW / 2, $tickH, $tickW)

    # Central bold arrow chevron + stem (pointing up-right / Up command feel)
    $white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 244, 247, 250))
    $pts = @(
        (New-Object System.Drawing.PointF(($s * 0.30), ($s * 0.52))),
        (New-Object System.Drawing.PointF(($s * 0.50), ($s * 0.30))),
        (New-Object System.Drawing.PointF(($s * 0.70), ($s * 0.52))),
        (New-Object System.Drawing.PointF(($s * 0.62), ($s * 0.52))),
        (New-Object System.Drawing.PointF(($s * 0.56), ($s * 0.45))),
        (New-Object System.Drawing.PointF(($s * 0.56), ($s * 0.71))),
        (New-Object System.Drawing.PointF(($s * 0.44), ($s * 0.71))),
        (New-Object System.Drawing.PointF(($s * 0.44), ($s * 0.45))),
        (New-Object System.Drawing.PointF(($s * 0.38), ($s * 0.52)))
    )
    $g.FillPolygon($white, $pts)

    $amber.Dispose(); $white.Dispose(); $penBorder.Dispose(); $bgBrush.Dispose(); $path.Dispose(); $g.Dispose()
    return $bmp
}

$sizes = @(256, 64, 48, 32, 24, 16)
$pngBlobs = @()
foreach ($sz in $sizes) {
    $b = New-ArrowDeckBitmap $sz
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBlobs += ,$ms.ToArray()
    $ms.Dispose(); $b.Dispose()
}

$outDir = Split-Path -Parent $OutputPath
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Force -Path $outDir | Out-Null }

$fs = [System.IO.File]::Open($OutputPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)
try {
    $bw.Write([UInt16]0)             # reserved
    $bw.Write([UInt16]1)             # type = icon
    $bw.Write([UInt16]$sizes.Count)  # count
    $offset = 6 + (16 * $sizes.Count)
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $sz = $sizes[$i]
        $w = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
        $bw.Write($w)                # width (0 = 256)
        $bw.Write($w)                # height
        $bw.Write([byte]0)           # palette
        $bw.Write([byte]0)           # reserved
        $bw.Write([UInt16]1)         # color planes
        $bw.Write([UInt16]32)        # bpp
        $bw.Write([UInt32]$pngBlobs[$i].Length)
        $bw.Write([UInt32]$offset)
        $offset += $pngBlobs[$i].Length
    }
    foreach ($blob in $pngBlobs) { $bw.Write($blob) }
} finally {
    $bw.Dispose(); $fs.Dispose()
}

Write-Output "Wrote $OutputPath ($((Get-Item $OutputPath).Length) bytes)"
