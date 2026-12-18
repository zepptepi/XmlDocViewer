param([string]$OutFile = (Join-Path (Split-Path -Parent $PSScriptRoot) 'src\XmlDocViewer.App\app.ico'))
Add-Type -AssemblyName System.Drawing
# Рисуем значок: лист документа с синей шапкой и строками текста.
$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = @()
foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap($s, $s, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)
    $k = $s / 256.0
    # Лист
    $x = [single](28 * $k); $y = [single](12 * $k); $w = [single](200 * $k); $h = [single](232 * $k)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $r = [single](18 * $k)
    $path.AddArc($x, $y, 2 * $r, 2 * $r, 180, 90)
    $path.AddArc($x + $w - 2 * $r, $y, 2 * $r, 2 * $r, 270, 90)
    $path.AddArc($x + $w - 2 * $r, $y + $h - 2 * $r, 2 * $r, 2 * $r, 0, 90)
    $path.AddArc($x, $y + $h - 2 * $r, 2 * $r, 2 * $r, 90, 90)
    $path.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 250, 251, 253))), $path)
    $g.DrawPath((New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 120, 140, 170), [single]([Math]::Max(1.0, 7 * $k)))), $path)
    # Шапка
    $g.FillRectangle((New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 28, 92, 168))), [single](28 * $k), [single](12 * $k), [single](200 * $k), [single](46 * $k))
    $g.FillRectangle((New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 250, 251, 253))), [single](28 * $k), [single](44 * $k), [single](200 * $k), [single](14 * $k))
    # Строки
    $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 70, 90, 120), [single]([Math]::Max(1.0, 10 * $k)))
    foreach ($i in 0..5) {
        $ly = [single]((84 + $i * 26) * $k)
        $lx2 = if ($i -eq 5) { 150 } else { 200 }
        $g.DrawLine($pen, [single](52 * $k), $ly, [single]($lx2 * $k), $ly)
    }
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += ,($s, $ms.ToArray())
    $bmp.Dispose()
}
$fs = [System.IO.File]::Create($OutFile)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$pngs.Count)
$offset = 6 + 16 * $pngs.Count
foreach ($p in $pngs) {
    $sz = $p[0]; $data = $p[1]
    $bw.Write([byte]($(if ($sz -ge 256) { 0 } else { $sz })))
    $bw.Write([byte]($(if ($sz -ge 256) { 0 } else { $sz })))
    $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$data.Length); $bw.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($p in $pngs) { $bw.Write([byte[]]$p[1]) }
$bw.Close(); $fs.Close()
Write-Output ("ICO written: " + (Get-Item $OutFile).Length + " bytes")
