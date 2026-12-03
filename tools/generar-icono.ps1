<#
.SYNOPSIS
    Dibuja el icono de sOC Window Mover: appicon.ico con 16, 20, 24, 32, 40, 48, 64, 128 y 256 px y
    Assets/logo.png (256). Fondo indigo redondeado, dos pantallas en blanco y una flecha que va de la
    pequeña a la grande.
.EXAMPLE
    pwsh -File tools\generar-icono.ps1
#>
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$app = Join-Path (Split-Path -Parent $PSScriptRoot) 'src\WindowMover.App'

function RoundRect($x, $y, $w, $h, $r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x, $y, 2*$r, 2*$r, 180, 90); $p.AddArc($x+$w-2*$r, $y, 2*$r, 2*$r, 270, 90)
    $p.AddArc($x+$w-2*$r, $y+$h-2*$r, 2*$r, 2*$r, 0, 90); $p.AddArc($x, $y+$h-2*$r, 2*$r, 2*$r, 90, 90); $p.CloseFigure()
    return $p
}

function Draw([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = $size / 256.0
    $bg = RoundRect 0 0 ($size - 1) ($size - 1) (56 * $s)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush ([System.Drawing.PointF]::new(0,0)), ([System.Drawing.PointF]::new($size,$size)), ([System.Drawing.Color]::FromArgb(0x63,0x5B,0xF2)), ([System.Drawing.Color]::FromArgb(0x2A,0x1C,0xB8))
    $g.FillPath($brush, $bg)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([Math]::Max(1.5, 13*$s))
    $pen.LineJoin = 'Round'; $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    # Pantalla pequeña (izquierda) y grande (derecha), con su pie.
    $g.DrawPath($pen, (RoundRect (30*$s) (92*$s) (78*$s) (58*$s) (8*$s)))
    $g.DrawPath($pen, (RoundRect (124*$s) (62*$s) (104*$s) (78*$s) (10*$s)))
    $g.DrawLine($pen, [float](69*$s), [float](150*$s), [float](69*$s), [float](168*$s))
    $g.DrawLine($pen, [float](176*$s), [float](140*$s), [float](176*$s), [float](168*$s))
    if ($size -ge 32) {
        $g.DrawLine($pen, [float](52*$s), [float](170*$s), [float](86*$s), [float](170*$s))
        $g.DrawLine($pen, [float](150*$s), [float](170*$s), [float](202*$s), [float](170*$s))
    }
    # La flecha de una a otra, en verde claro.
    $arrow = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(0x7D,0xF0,0xC8)), ([Math]::Max(2, 14*$s))
    $arrow.StartCap = 'Round'; $arrow.EndCap = 'Round'; $arrow.LineJoin = 'Round'
    $g.DrawLine($arrow, [float](60*$s), [float](208*$s), [float](190*$s), [float](208*$s))
    $g.DrawLines($arrow, [System.Drawing.PointF[]]@([System.Drawing.PointF]::new(166*$s, 186*$s), [System.Drawing.PointF]::new(192*$s, 208*$s), [System.Drawing.PointF]::new(166*$s, 230*$s)))
    $g.Dispose()
    return $bmp
}

function Png($bmp) { $ms = New-Object System.IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); return ,$ms.ToArray() }

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = @(); foreach ($z in $sizes) { $pngs += ,(Png (Draw $z)) }
New-Item -ItemType Directory -Force (Join-Path $app 'Assets') | Out-Null
[IO.File]::WriteAllBytes((Join-Path $app 'Assets\logo.png'), (Png (Draw 256)))

$fs = [IO.File]::Create((Join-Path $app 'appicon.ico')); $bw = New-Object IO.BinaryWriter $fs
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $z = $sizes[$i]; $b = if ($z -ge 256) { 0 } else { $z }
    $bw.Write([byte]$b); $bw.Write([byte]$b); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]$pngs[$i].Length); $bw.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw.Write($p) }
$bw.Close()
"appicon.ico y Assets\logo.png generados en $app"

