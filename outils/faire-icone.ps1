# Fabrique ressources\icone.ico (16, 24, 32, 48, 64, 256 px, en PNG) et ressources\logo.png (petit logo de la fenêtre)
# à partir du logo KingFight. À relancer seulement si le logo change.
param([Parameter(Mandatory = $true)][string]$Source)  # le logo KingFight en grand (PNG)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$dest = Join-Path $PSScriptRoot "..\ressources"
New-Item -ItemType Directory -Force $dest | Out-Null
$img = [System.Drawing.Image]::FromFile((Resolve-Path $Source))

function Redimensionner($image, [int]$l, [int]$h) {
    $b = New-Object System.Drawing.Bitmap $l, $h, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($b)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    # carré : logo centré, proportions gardées
    $echelle = [Math]::Min($l / $image.Width, $h / $image.Height)
    $w = [int]($image.Width * $echelle); $hh = [int]($image.Height * $echelle)
    $g.DrawImage($image, [int](($l - $w) / 2), [int](($h - $hh) / 2), $w, $hh)
    $g.Dispose()
    return $b
}

# petit logo de la fenêtre (140 px de large)
$petit = Redimensionner $img 140 110
$petit.Save((Join-Path $dest "logo.png"), [System.Drawing.Imaging.ImageFormat]::Png)
$petit.Dispose()

# icône multi-tailles (entrées PNG, acceptées par Windows Vista et plus)
$tailles = 16, 24, 32, 48, 64, 256
$pngs = @()
foreach ($t in $tailles) {
    $b = Redimensionner $img $t $t
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += , $ms.ToArray()
    $b.Dispose()
}
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$tailles.Count)
$decalage = 6 + 16 * $tailles.Count
for ($i = 0; $i -lt $tailles.Count; $i++) {
    $t = $tailles[$i]; $octets = $pngs[$i]
    $w.Write([byte]($(if ($t -ge 256) { 0 } else { $t }))); $w.Write([byte]($(if ($t -ge 256) { 0 } else { $t })))
    $w.Write([byte]0); $w.Write([byte]0); $w.Write([UInt16]1); $w.Write([UInt16]32)
    $w.Write([UInt32]$octets.Length); $w.Write([UInt32]$decalage)
    $decalage += $octets.Length
}
foreach ($o in $pngs) { $w.Write($o) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $dest "icone.ico"), $out.ToArray())
$img.Dispose()
"icone.ico et logo.png faits dans $dest"
