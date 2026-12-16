# Builds src\yoink.ico (16-256 px) and chrome-extension\icon128.png: purple disc, white "grab" arrow into a tray.
Add-Type -AssemblyName System.Drawing

function New-YoinkBitmap([int]$S) {
	$k = $S / 32.0
	$bmp = New-Object System.Drawing.Bitmap $S, $S
	$g = [System.Drawing.Graphics]::FromImage($bmp)
	$g.SmoothingMode = "AntiAlias"
	$g.Clear([System.Drawing.Color]::Transparent)
	$fill = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(138, 92, 246))
	$g.FillEllipse($fill, 1 * $k, 1 * $k, 30 * $k, 30 * $k)
	$w = [System.Drawing.Brushes]::White
	# arrow shaft + head
	$g.FillRectangle($w, 13.5 * $k, 6 * $k, 5 * $k, 10 * $k)
	$pts = [System.Drawing.PointF[]]@(
		(New-Object System.Drawing.PointF (8 * $k), (14.5 * $k)),
		(New-Object System.Drawing.PointF (24 * $k), (14.5 * $k)),
		(New-Object System.Drawing.PointF (16 * $k), (22.5 * $k)))
	$g.FillPolygon($w, $pts)
	# tray
	$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([Math]::Max(1.5, 2.6 * $k))
	$pen.StartCap = "Round"; $pen.EndCap = "Round"; $pen.LineJoin = "Round"
	$g.DrawLines($pen, [System.Drawing.PointF[]]@(
		(New-Object System.Drawing.PointF (8 * $k), (21 * $k)),
		(New-Object System.Drawing.PointF (8 * $k), (25.5 * $k)),
		(New-Object System.Drawing.PointF (24 * $k), (25.5 * $k)),
		(New-Object System.Drawing.PointF (24 * $k), (21 * $k))))
	$g.Dispose()
	return $bmp
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = @()
foreach ($S in $sizes) {
	$bmp = New-YoinkBitmap $S
	$ms = New-Object System.IO.MemoryStream
	$bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
	if ($S -eq 128) { $bmp.Save((Join-Path $PSScriptRoot "..\chrome-extension\icon128.png"), [System.Drawing.Imaging.ImageFormat]::Png) }
	$bmp.Dispose()
	$pngs += , $ms.ToArray()
}

$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $out
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
	$d = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
	$bw.Write([byte]$d); $bw.Write([byte]$d); $bw.Write([byte]0); $bw.Write([byte]0)
	$bw.Write([UInt16]1); $bw.Write([UInt16]32)
	$bw.Write([UInt32]$pngs[$i].Length); $bw.Write([UInt32]$offset)
	$offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw.Write($p) }
$bw.Flush()
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot "yoink.ico"), $out.ToArray())
"ok"
