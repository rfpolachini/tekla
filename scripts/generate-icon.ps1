param(
    [string]$OutputPath = (Join-Path (Split-Path -Parent $PSScriptRoot) "assets\icon.ico")
)

$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing

function New-RoundedRectPath {
    param([float]$x, [float]$y, [float]$w, [float]$h, [float]$r)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    if ($d -gt $w) { $d = $w }
    if ($d -gt $h) { $d = $h }
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Render-TeklaIconPng {
    param([int]$size)

    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$size
    $pad = $s * 0.04
    $tileSize = $s - ($pad * 2)
    $radius = $tileSize * 0.23

    # Matte graphite rounded square tile (#1C1B18)
    $tilePath = New-RoundedRectPath -x $pad -y $pad -w $tileSize -h $tileSize -r $radius
    $bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 28, 27, 24))
    $g.FillPath($bgBrush, $tilePath)

    # Subtle outer hairline rim (#2F2D28)
    $rimPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 62, 59, 53), [Math]::Max(1.0, $s * 0.015))
    $g.DrawPath($rimPen, $tilePath)

    # Warm ivory paper sheet emerging from carriage (#F6F3EC)
    $paperW = $s * 0.48
    $paperH = $s * 0.34
    $paperX = ($s - $paperW) / 2.0
    $paperY = $s * 0.19
    $paperR = [Math]::Max(1.0, $s * 0.025)
    $paperPath = New-RoundedRectPath -x $paperX -y $paperY -w $paperW -h $paperH -r $paperR
    $paperBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 246, 243, 236))
    $g.FillPath($paperBrush, $paperPath)

    # Subtle typed lines on paper (visible for >= 24px)
    if ($size -ge 24) {
        $lineH = [Math]::Max(1.0, $s * 0.022)
        $lineBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(170, 198, 191, 178))
        $g.FillRectangle($lineBrush, $paperX + $paperW * 0.14, $paperY + $paperH * 0.22, $paperW * 0.36, $lineH)
        $g.FillRectangle($lineBrush, $paperX + $paperW * 0.14, $paperY + $paperH * 0.44, $paperW * 0.70, $lineH)
        $g.FillRectangle($lineBrush, $paperX + $paperW * 0.14, $paperY + $paperH * 0.66, $paperW * 0.56, $lineH)
        $lineBrush.Dispose()
    }

    # Modern matte typewriter chassis (#2B2A26)
    $bodyW = $s * 0.66
    $bodyH = $s * 0.33
    $bodyX = ($s - $bodyW) / 2.0
    $bodyY = $s * 0.48
    $bodyR = [Math]::Max(1.5, $s * 0.06)
    $bodyPath = New-RoundedRectPath -x $bodyX -y $bodyY -w $bodyW -h $bodyH -r $bodyR
    $bodyBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 48, 46, 42))
    $g.FillPath($bodyBrush, $bodyPath)

    # Carriage slot line (#151412)
    $slotH = [Math]::Max(1.5, $s * 0.04)
    $slotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 18, 17, 15))
    $g.FillRectangle($slotBrush, $paperX - $s * 0.03, $bodyY + $s * 0.025, $paperW + $s * 0.06, $slotH)

    # Tactile keycap row at bottom of chassis (#F6F3EC soft warm keycaps)
    if ($size -ge 24) {
        $keyY = $bodyY + $bodyH * 0.56
        $keyH = [Math]::Max(2.0, $s * 0.075)
        $keyBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(220, 232, 226, 215))
        $kGap = $s * 0.028
        $kStart = $bodyX + $s * 0.06
        $kSmall = $s * 0.095
        $kSpace = $bodyW - ($s * 0.12) - ($kSmall * 2) - ($kGap * 2)

        $k1 = New-RoundedRectPath -x $kStart -y $keyY -w $kSmall -h $keyH -r ([Math]::Max(1.0, $s * 0.02))
        $k2 = New-RoundedRectPath -x ($kStart + $kSmall + $kGap) -y $keyY -w $kSpace -h $keyH -r ([Math]::Max(1.0, $s * 0.02))
        $k3 = New-RoundedRectPath -x ($kStart + $kSmall + $kGap + $kSpace + $kGap) -y $keyY -w $kSmall -h $keyH -r ([Math]::Max(1.0, $s * 0.02))

        $g.FillPath($keyBrush, $k1)
        $g.FillPath($keyBrush, $k2)
        $g.FillPath($keyBrush, $k3)

        $k1.Dispose(); $k2.Dispose(); $k3.Dispose(); $keyBrush.Dispose()
    }

    # Signature ribbon terracotta indicator dot (#C8553D)
    $dotD = [Math]::Max(2.5, $s * 0.095)
    $dotX = $s * 0.77
    $dotY = $s * 0.16
    $dotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 200, 85, 61))
    $g.FillEllipse($dotBrush, $dotX, $dotY, $dotD, $dotD)

    $dotBrush.Dispose()
    $slotBrush.Dispose()
    $bodyBrush.Dispose()
    $bodyPath.Dispose()
    $paperBrush.Dispose()
    $paperPath.Dispose()
    $rimPen.Dispose()
    $bgBrush.Dispose()
    $tilePath.Dispose()
    $g.Dispose()

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    [byte[]]$raw = $ms.ToArray()
    $ms.Dispose()
    return ,$raw
}

$sizes = @(16, 24, 32, 48, 64, 256)
$pngList = New-Object System.Collections.ArrayList
foreach ($sz in $sizes) {
    [byte[]]$pngBytes = Render-TeklaIconPng -size $sz
    [void]$pngList.Add(@{ Size = $sz; Bytes = $pngBytes })
}

$outDir = Split-Path -Parent $OutputPath
if (-not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}

# Write standard multi-resolution ICO with PNG-encoded entries
$fs = [System.IO.File]::Create($OutputPath)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR header
$bw.Write([uint16]0)             # Reserved
$bw.Write([uint16]1)             # Type = ICO
$bw.Write([uint16]$pngList.Count)

$offset = 6 + (16 * $pngList.Count)
foreach ($entry in $pngList) {
    [byte[]]$bytes = $entry.Bytes
    $dim = if ($entry.Size -ge 256) { [byte]0 } else { [byte]$entry.Size }
    $bw.Write($dim)                          # Width
    $bw.Write($dim)                          # Height
    $bw.Write([byte]0)                       # Color count
    $bw.Write([byte]0)                       # Reserved
    $bw.Write([uint16]1)                     # Color planes
    $bw.Write([uint16]32)                    # Bits per pixel
    $bw.Write([uint32]$bytes.Length)         # Image data size
    $bw.Write([uint32]$offset)               # Offset
    $offset += $bytes.Length
}

$bw.Flush()
foreach ($entry in $pngList) {
    [byte[]]$bytes = $entry.Bytes
    $fs.Write($bytes, 0, $bytes.Length)
}

$fs.Flush()
$bw.Close()
$fs.Close()

Write-Host "Icone gerado com sucesso em: $OutputPath"
