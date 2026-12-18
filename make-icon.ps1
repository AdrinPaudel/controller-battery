# Draws icon.ico from the same gamepad picture the app uses. Run after build.cmd.
Add-Type -AssemblyName System.Drawing
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'ControllerBattery.exe')))
$draw = $asm.GetType('Icons').GetMethod('DrawGamepad')
$pictures = foreach ($size in 16, 24, 32, 48, 64, 256) {
    $image = New-Object Drawing.Bitmap $size, $size
    $g = [Drawing.Graphics]::FromImage($image)
    $g.SmoothingMode = 'AntiAlias'
    $area = New-Object Drawing.RectangleF 0, ($size * 0.16), $size, ($size * 0.68)
    $null = $draw.Invoke($null, [object[]]@($g.psobject.BaseObject, $area.psobject.BaseObject,
        [Drawing.Color]::FromArgb(0, 112, 209), [Drawing.Color]::White))
    $png = New-Object IO.MemoryStream
    $image.Save($png, [Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $image.Dispose()
    [pscustomobject]@{ Size = $size; Bytes = $png.ToArray() }
}
$out = New-Object IO.BinaryWriter ([IO.File]::Create((Join-Path $PSScriptRoot 'icon.ico')))
$out.Write([uint16]0); $out.Write([uint16]1); $out.Write([uint16]$pictures.Count)
$offset = 6 + 16 * $pictures.Count
foreach ($p in $pictures) {
    $side = [byte]($p.Size % 256)   # 0 means 256
    $out.Write($side); $out.Write($side); $out.Write([byte]0); $out.Write([byte]0)
    $out.Write([uint16]1); $out.Write([uint16]32)
    $out.Write([uint32]$p.Bytes.Length); $out.Write([uint32]$offset)
    $offset += $p.Bytes.Length
}
foreach ($p in $pictures) { $out.Write([byte[]]$p.Bytes) }
$out.Close()
"icon.ico written"
