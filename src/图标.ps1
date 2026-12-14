# 为启动器和托盘分别绘制各像素尺寸的金边绿宝石。
Add-Type -AssemblyName System.Drawing
$parts = @()
foreach ($px in 16,24,32,48,64,128,256) {
    $map = [System.Drawing.Bitmap]::new($px,$px)
    $g=[System.Drawing.Graphics]::FromImage($map)
    $g.SmoothingMode='AntiAlias'
    $g.ScaleTransform(($px/128.0),($px/128.0))
    $navy=[System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml('#14223B'))
    $gold=[System.Drawing.Pen]::new([System.Drawing.ColorTranslator]::FromHtml('#F9D69E'),5)
    $emerald=[System.Drawing.Drawing2D.LinearGradientBrush]::new([System.Drawing.Rectangle]::new(36,18,56,92),[System.Drawing.ColorTranslator]::FromHtml('#052C38'),[System.Drawing.ColorTranslator]::FromHtml('#2BE4AC'),66)
    $g.FillEllipse($navy,4,4,120,120)
    $g.DrawEllipse($gold,7,7,114,114)
    $g.FillEllipse($emerald,36,20,56,88)
    $g.DrawEllipse($gold,36,20,56,88)
    $g.FillEllipse([System.Drawing.Brushes]::Ivory,49,36,9,15)
    $g.DrawBezier($gold,64,116,34,100,26,77,19,52)
    $g.DrawBezier($gold,64,116,94,100,102,77,109,52)
    $s=[System.IO.MemoryStream]::new()
    $map.Save($s,[System.Drawing.Imaging.ImageFormat]::Png)
    $parts+=@([pscustomobject]@{Width=$px%256;Data=$s.ToArray()})
    foreach($o in $s,$emerald,$gold,$navy,$g,$map){$o.Dispose()}
}
$ico=[System.IO.BinaryWriter]::new([System.IO.File]::Create((Join-Path (Split-Path -Parent $PSScriptRoot) 'assets/1214_翡翠邮徽_v1.ico')))
try{
    $ico.Write([uint16]0);$ico.Write([uint16]1);$ico.Write([uint16]$parts.Count)
    $offset=6+16*$parts.Count
    foreach ($part in $parts) {
        $ico.Write([byte]$part.Width);$ico.Write([byte]$part.Width);$ico.Write([uint16]0)
        $ico.Write([uint16]1);$ico.Write([uint16]32);$ico.Write([int]$part.Data.Length)
        $ico.Write([int]$offset);$offset+=$part.Data.Length
    }
    foreach ($part in $parts) { $ico.Write([byte[]]$part.Data) }
} finally { $ico.Dispose() }
