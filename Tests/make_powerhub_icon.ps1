# Generate Assets/Icons/powerhub.ico (multi-size) in PowerHUB brand blue.
Add-Type -AssemblyName System.Drawing

function Add-RoundedRect([System.Drawing.Drawing2D.GraphicsPath]$path, [float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $d = 2 * $r
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc(($x + $w - $d), $y, $d, $d, 270, 90)
    $path.AddArc(($x + $w - $d), ($y + $h - $d), $d, $d, 0, 90)
    $path.AddArc($x, ($y + $h - $d), $d, $d, 90, 90)
    $path.CloseFigure()
}

function Add-Squircle([System.Drawing.Drawing2D.GraphicsPath]$path, [float]$x, [float]$y, [float]$w, [float]$h) {
    $steps = 128
    $n = 5.0
    $p = 2.0 / $n
    $cx = $x + $w / 2.0
    $cy = $y + $h / 2.0
    $a = $w / 2.0
    $b = $h / 2.0
    $pts = New-Object 'System.Drawing.PointF[]' $steps
    for ($i = 0; $i -lt $steps; $i++) {
        $t = 2.0 * [Math]::PI * $i / $steps
        $ct = [Math]::Cos($t)
        $st = [Math]::Sin($t)
        $pts[$i] = New-Object System.Drawing.PointF (
            [float]($cx + $a * [Math]::Sign($ct) * [Math]::Pow([Math]::Abs($ct), $p)),
            [float]($cy + $b * [Math]::Sign($st) * [Math]::Pow([Math]::Abs($st), $p)))
    }
    $path.AddPolygon($pts)
}


function Add-Bolt([System.Drawing.Drawing2D.GraphicsPath]$path, [float]$cx, [float]$cy, [float]$scale) {
    $bx = @(13.2, 4.5, 10.8, 10.2, 19.5, 13.0)
    $by = @(2.5, 13.5, 13.5, 21.5, 10.5, 10.5)
    $pts = New-Object 'System.Drawing.PointF[]' 6
    for ($i = 0; $i -lt 6; $i++) {
        $pts[$i] = New-Object System.Drawing.PointF (([float]($cx + ($bx[$i] - 12.0) * $scale)), ([float]($cy + ($by[$i] - 12.0) * $scale)))
    }
    $path.AddPolygon($pts)
}

function Draw-IconBitmap([int]$size) {
    $top = [System.Drawing.Color]::FromArgb(255, 110, 170, 255)
    $mid = [System.Drawing.Color]::FromArgb(255, 52, 130, 255)
    $bottom = [System.Drawing.Color]::FromArgb(255, 37, 104, 224)
    $inner = [System.Drawing.Color]::FromArgb(255, 29, 87, 196)
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $s = $size / 256.0
    $small = $size -le 28

    $tile = New-Object System.Drawing.Drawing2D.GraphicsPath
    Add-Squircle $tile (2 * $s) (2 * $s) (252 * $s) (252 * $s)
    $gradRect = New-Object System.Drawing.Rectangle 0, 0, $size, $size
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush $gradRect, $top, $bottom, 90.0
    $blend = New-Object System.Drawing.Drawing2D.ColorBlend 3
    $blend.Colors = [System.Drawing.Color[]]@($top, $mid, $bottom)
    $blend.Positions = [float[]]@(0.0, 0.55, 1.0)
    $grad.InterpolationColors = $blend
    $g.FillPath($grad, $tile)
    $grad.Dispose()

    if (-not $small) {
        $g.SetClip($tile)
        $sheenRect = New-Object System.Drawing.RectangleF 0, 0, (256 * $s), (120 * $s)
        $sheen = New-Object System.Drawing.Drawing2D.LinearGradientBrush $sheenRect, ([System.Drawing.Color]::FromArgb(34, 255, 255, 255)), ([System.Drawing.Color]::FromArgb(0, 255, 255, 255)), 90.0
        $g.FillRectangle($sheen, $sheenRect)
        $sheen.Dispose()
        $shadeRect = New-Object System.Drawing.RectangleF 0, (160 * $s), (256 * $s), (96 * $s)
        $shade = New-Object System.Drawing.Drawing2D.LinearGradientBrush $shadeRect, ([System.Drawing.Color]::FromArgb(0, 0, 0, 0)), ([System.Drawing.Color]::FromArgb(22, 0, 0, 0)), 90.0
        $g.FillRectangle($shade, $shadeRect)
        $shade.Dispose()
        $g.ResetClip()
        $rim = New-Object System.Drawing.Drawing2D.GraphicsPath
        Add-Squircle $rim (6 * $s) (6 * $s) (244 * $s) (244 * $s)
        $rimPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(38, 255, 255, 255)), (4.8 * $s)
        $g.DrawPath($rimPen, $rim)
        $rimPen.Dispose()
        $rim.Dispose()
    }
    $tile.Dispose()

    $white = [System.Drawing.Brushes]::White
    if ($small) {
        $body = New-Object System.Drawing.Drawing2D.GraphicsPath
        Add-RoundedRect $body (44 * $s) (86 * $s) (144 * $s) (84 * $s) (22 * $s)
        $g.FillPath($white, $body)
        $body.Dispose()
        $cap = New-Object System.Drawing.Drawing2D.GraphicsPath
        Add-RoundedRect $cap (198 * $s) (108 * $s) (24 * $s) (44 * $s) (9.6 * $s)
        $g.FillPath($white, $cap)
        $cap.Dispose()
        $bolt = New-Object System.Drawing.Drawing2D.GraphicsPath
        Add-Bolt $bolt (118 * $s) (128 * $s) (3.44 * $s)
        $boltFill = New-Object System.Drawing.SolidBrush $inner
        $g.FillPath($boltFill, $bolt)
        $boltFill.Dispose()
        $rounder = New-Object System.Drawing.Pen $inner, (11.2 * $s)
        $rounder.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
        $g.DrawPath($rounder, $bolt)
        $rounder.Dispose()
        $bolt.Dispose()
    } else {
        $body = New-Object System.Drawing.Drawing2D.GraphicsPath
        Add-RoundedRect $body (46 * $s) (82 * $s) (134 * $s) (92 * $s) (28 * $s)
        $glass = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(40, 255, 255, 255))
        $g.FillPath($glass, $body)
        $glass.Dispose()
        $bodyPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), (16 * $s)
        $bodyPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $bodyPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $bodyPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
        $g.DrawPath($bodyPen, $body)
        $bodyPen.Dispose()
        $body.Dispose()
        $cap = New-Object System.Drawing.Drawing2D.GraphicsPath
        Add-RoundedRect $cap (198 * $s) (107.2 * $s) (20.8 * $s) (41.6 * $s) (10.4 * $s)
        $g.FillPath($white, $cap)
        $cap.Dispose()
        $bolt = New-Object System.Drawing.Drawing2D.GraphicsPath
        Add-Bolt $bolt (113 * $s) (128 * $s) (2.64 * $s)
        $boltPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), (16 * $s)
        $boltPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $boltPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $boltPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
        $g.DrawPath($boltPen, $bolt)
        $boltPen.Dispose()
        $bolt.Dispose()
    }
    $g.Dispose()
    return $bmp
}

function Get-BmpEntry([System.Drawing.Bitmap]$bmp) {
    $w = $bmp.Width; $h = $bmp.Height
    $rect = New-Object System.Drawing.Rectangle 0, 0, $w, $h
    $data = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $stride = $data.Stride
    $row = New-Object byte[] ($w * 4)
    $maskRow = [int][Math]::Ceiling(([Math]::Ceiling($w / 8.0)) / 4.0) * 4
    $mask = New-Object byte[] ($maskRow * $h)
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter $ms
    $bw.Write([uint32]40); $bw.Write([int32]$w); $bw.Write([int32]($h * 2))
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]0); $bw.Write([uint32](($w * $h * 4) + $mask.Length))
    $bw.Write([int32]0); $bw.Write([int32]0); $bw.Write([uint32]0); $bw.Write([uint32]0)
    for ($y = $h - 1; $y -ge 0; $y--) {
        [System.Runtime.InteropServices.Marshal]::Copy([IntPtr]($data.Scan0.ToInt64() + $y * $stride), $row, 0, $w * 4)
        $bw.Write($row)
    }
    $bw.Write($mask)
    $bw.Flush()
    $bmp.UnlockBits($data)
    return ,$ms.ToArray()
}

$projectDir = Split-Path -Parent $PSScriptRoot
if (-not $projectDir) { $projectDir = (Get-Location).Path }
$iconDir = Join-Path $projectDir 'Assets\Icons'
New-Item -ItemType Directory -Force -Path $iconDir | Out-Null
$icoPath = Join-Path $iconDir 'powerhub.ico'

$entries = @()
foreach ($sz in @(16, 24, 32, 48, 64, 128, 256)) {
    $bmp = Draw-IconBitmap $sz
    if ($sz -le 128) { $dataBytes = Get-BmpEntry $bmp }
    else {
        $msPNG = New-Object System.IO.MemoryStream
        $bmp.Save($msPNG, [System.Drawing.Imaging.ImageFormat]::Png)
        $dataBytes = $msPNG.ToArray()
        $msPNG.Dispose()
    }
    $bmp.Dispose()
    $entries += ,@($sz, $dataBytes)
}

$ms = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $ms
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$entries.Count)
$offset = 6 + 16 * $entries.Count
foreach ($e in $entries) {
    $dim = $(if ($e[0] -ge 256) { 0 } else { $e[0] })
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$e[1].Length); $bw.Write([uint32]$offset)
    $offset += $e[1].Length
}
foreach ($e in $entries) { $bw.Write($e[1]) }
$bw.Flush()
[System.IO.File]::WriteAllBytes($icoPath, $ms.ToArray())
$bw.Dispose()

$preview = Join-Path $iconDir 'powerhub-preview.png'
$previewBmp = Draw-IconBitmap 256
$previewBmp.Save($preview, [System.Drawing.Imaging.ImageFormat]::Png)
$previewBmp.Dispose()

Write-Host "PowerHUB icon generated: $icoPath"
