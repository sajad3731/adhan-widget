# Draws the crescent icon in every size the app and package need.
Add-Type -AssemblyName System.Drawing
$assets = Join-Path $PSScriptRoot '..\src\Adhan.App\Assets'

function New-Icon([int]$width, [int]$height) {
    $bitmap = [System.Drawing.Bitmap]::new($width, $height)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $s = [Math]::Min($width, $height)
    $x = ($width - $s) / 2
    $y = ($height - $s) / 2
    $back = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 15, 108, 92))
    $g.FillEllipse($back, [single]$x, [single]$y, [single]$s, [single]$s)

    $moon = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $moon.AddEllipse([single]($x + 0.2 * $s), [single]($y + 0.2 * $s), [single](0.6 * $s), [single](0.6 * $s))
    $cut = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $cut.AddEllipse([single]($x + 0.38 * $s), [single]($y + 0.14 * $s), [single](0.52 * $s), [single](0.52 * $s))
    $region = [System.Drawing.Region]::new($moon)
    $region.Exclude($cut)
    $g.FillRegion([System.Drawing.Brushes]::White, $region)
    $g.Dispose()
    $bitmap
}

function Save-Png([string]$name, [int]$width, [int]$height) {
    $bitmap = New-Icon $width $height
    $bitmap.Save((Join-Path $assets $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
}

Save-Png 'StoreLogo.png' 50 50
Save-Png 'Square44x44Logo.png' 44 44
Save-Png 'Square150x150Logo.png' 150 150
Save-Png 'WidgetPreview.png' 300 304

# .ico with PNG frames.
$sizes = 16, 24, 32, 48, 64, 256
$frames = foreach ($size in $sizes) {
    $stream = [System.IO.MemoryStream]::new()
    $bitmap = New-Icon $size $size
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    , $stream.ToArray()
}
$file = [System.IO.File]::Create((Join-Path $assets 'app.ico'))
$writer = [System.IO.BinaryWriter]::new($file)
$writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $side = [byte]($sizes[$i] % 256)
    $writer.Write($side); $writer.Write($side); $writer.Write([byte]0); $writer.Write([byte]0)
    $writer.Write([uint16]1); $writer.Write([uint16]32)
    $writer.Write([uint32]$frames[$i].Length); $writer.Write([uint32]$offset)
    $offset += $frames[$i].Length
}
foreach ($frame in $frames) { $writer.Write([byte[]]$frame) }
$writer.Dispose()
