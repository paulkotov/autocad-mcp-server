# Regenerates the ribbon icons (16 and 32 px PNG) in this folder.
# Every icon is drawn once on a 32x32 grid and scaled for the 16 px variant.
# Run with Windows PowerShell:  powershell -STA -File Generate-Icons.ps1

Add-Type -AssemblyName PresentationCore, WindowsBase

$ErrorActionPreference = 'Stop'
$outDir = $PSScriptRoot

function Get-Color([string]$hex) {
    return [System.Windows.Media.ColorConverter]::ConvertFromString($hex)
}

function New-Brush([string]$hex) {
    $brush = New-Object System.Windows.Media.SolidColorBrush (Get-Color $hex)
    $brush.Freeze()
    return $brush
}

# Top-to-bottom gradient relative to the shape's bounds: a light top gives a little volume.
function New-Gradient([string]$top, [string]$bottom) {
    $brush = New-Object System.Windows.Media.LinearGradientBrush (Get-Color $top), (Get-Color $bottom), 90
    $brush.Freeze()
    return $brush
}

function New-Pen($brush, [double]$thickness) {
    if ($brush -is [string]) {
        $brush = New-Brush $brush
    }

    $pen = New-Object System.Windows.Media.Pen $brush, $thickness
    $pen.StartLineCap = 'Round'
    $pen.EndLineCap = 'Round'
    $pen.LineJoin = 'Round'
    $pen.Freeze()
    return $pen
}

function Get-Geometry([string]$data) {
    return [System.Windows.Media.Geometry]::Parse($data)
}

function New-Circle([double]$x, [double]$y, [double]$radius) {
    return New-Object System.Windows.Media.EllipseGeometry (New-Object System.Windows.Point $x, $y), $radius, $radius
}

# Palette: each color is a light top, a dark bottom and an edge. Mid tones read on
# both the light and the dark AutoCAD ribbon.
$palette = @{
    Blue  = @('#60A5FA', '#2563EB', '#1D4ED8')
    Sky   = @('#93C5FD', '#3B82F6', '#2563EB')
    Green = @('#4ADE80', '#16A34A', '#15803D')
    Red   = @('#F87171', '#DC2626', '#B91C1C')
    Amber = @('#FCD34D', '#F59E0B', '#D97706')
    Slate = @('#CBD5E1', '#94A3B8', '#64748B')
}

function Get-Fill([string]$name) {
    return New-Gradient $palette[$name][0] $palette[$name][1]
}

function Get-Edge([string]$name, [double]$thickness) {
    $color = Get-Color $palette[$name][2]
    $color.A = 150
    $brush = New-Object System.Windows.Media.SolidColorBrush $color
    $brush.Freeze()
    return New-Pen $brush $thickness
}

function Save-Icon([string]$name, [scriptblock]$draw) {
    foreach ($size in 32, 16) {
        $visual = New-Object System.Windows.Media.DrawingVisual
        $context = $visual.RenderOpen()
        $context.PushTransform((New-Object System.Windows.Media.ScaleTransform ($size / 32), ($size / 32)))
        & $draw $context
        $context.Pop()
        $context.Close()

        $bitmap = New-Object System.Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32)
        $bitmap.Render($visual)
        $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
        $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
        $path = Join-Path $outDir "$name-$size.png"
        $stream = [System.IO.File]::Create($path)
        try { $encoder.Save($stream) } finally { $stream.Dispose() }
        Write-Host "Wrote $path"
    }
}

# The badge sits in the lower-right corner. Shapes under it get a transparent cutout
# instead of a white ring, so the badge stays clean on any ribbon background.
$badgeX = 24.5
$badgeY = 24.5
$badgeRadius = 6.5
$badgeCutout = New-Circle $badgeX $badgeY ($badgeRadius + 1.8)

# One chain link as a filled outline, rotated onto the diagonal, minus the badge cutout.
function Get-Link([System.Windows.Rect]$rect, [bool]$cut) {
    $shape = New-Object System.Windows.Media.RectangleGeometry $rect, 4, 4
    $shape.Transform = New-Object System.Windows.Media.RotateTransform -45, 16, 16
    $outline = $shape.GetWidenedPathGeometry((New-Pen '#000000' 3.4))
    if ($cut) {
        return [System.Windows.Media.Geometry]::Combine($outline, $badgeCutout, 'Exclude', $null)
    }

    return $outline
}

# Two links on the diagonal in two tones. $gap pulls them apart for the disconnected state.
function Draw-Links($context, [double]$gap) {
    if ($gap -gt 0) {
        $left = New-Object System.Windows.Rect (2.5 - $gap / 2), 12, 13, 8
        $right = New-Object System.Windows.Rect (16.5 + $gap / 2), 12, 13, 8
    }
    else {
        $left = New-Object System.Windows.Rect 3, 12, 16, 8
        $right = New-Object System.Windows.Rect 13, 12, 16, 8
    }

    $context.DrawGeometry((Get-Fill 'Blue'), $null, (Get-Link $left $true))
    $context.DrawGeometry((Get-Fill 'Sky'), $null, (Get-Link $right $true))
}

function Draw-Badge($context, [string]$color, [string]$glyph) {
    $context.DrawGeometry((Get-Fill $color), (Get-Edge $color 0.8), (New-Circle $badgeX $badgeY $badgeRadius))
    $context.DrawGeometry($null, (New-Pen '#FFFFFF' 2), (Get-Geometry $glyph))
}

# Status indicator: soft gradient disc with a thin edge and a white glyph.
function Draw-Status($context, [string]$color) {
    $context.DrawGeometry((Get-Fill $color), (Get-Edge $color 1), (New-Circle 16 16 12.5))
}

$white = '#FFFFFF'

Save-Icon 'connect' {
    param($context)
    Draw-Links $context 0
    Draw-Badge $context 'Green' 'M 21.6 24.7 L 23.7 26.8 L 27.4 22.6'
}

Save-Icon 'disconnect' {
    param($context)
    Draw-Links $context 5
    Draw-Badge $context 'Red' 'M 22.3 22.3 L 26.7 26.7 M 26.7 22.3 L 22.3 26.7'
}

Save-Icon 'offline' {
    param($context)
    Draw-Status $context 'Red'
    $context.DrawGeometry($null, (New-Pen $white 2.8), (Get-Geometry 'M 11.8 11.8 L 20.2 20.2 M 20.2 11.8 L 11.8 20.2'))
}

Save-Icon 'connecting' {
    param($context)
    Draw-Status $context 'Amber'
    $dot = New-Brush $white
    foreach ($x in 10.5, 16, 21.5) {
        $context.DrawGeometry($dot, $null, (New-Circle $x 16 2.1))
    }
}

# Socket is open but commands are not accepted until Connect is pressed.
Save-Icon 'connected' {
    param($context)
    Draw-Status $context 'Blue'
    $bar = New-Brush $white
    $context.DrawRoundedRectangle($bar, $null, (New-Object System.Windows.Rect 11.6, 10.5, 3.2, 11), 1.4, 1.4)
    $context.DrawRoundedRectangle($bar, $null, (New-Object System.Windows.Rect 17.2, 10.5, 3.2, 11), 1.4, 1.4)
}

# Socket is open and AutoCAD executes incoming commands.
Save-Icon 'listening' {
    param($context)
    Draw-Status $context 'Green'
    $context.DrawGeometry($null, (New-Pen $white 3), (Get-Geometry 'M 10.5 16.5 L 14.3 20.3 L 21.5 12.3'))
}

# Object replacement: outlined old object, filled new object, one arrow from old to new.
Save-Icon 'replace' {
    param($context)
    $old = New-Object System.Windows.Rect 3.5, 3.5, 11, 11
    $context.DrawRoundedRectangle($null, (New-Pen (Get-Fill 'Slate') 2), $old, 2.5, 2.5)

    $new = New-Object System.Windows.Rect 16.5, 16.5, 12, 12
    $context.DrawRoundedRectangle((Get-Fill 'Blue'), (Get-Edge 'Blue' 0.8), $new, 2.5, 2.5)

    $arrow = New-Pen (Get-Fill 'Amber') 2.2
    $context.DrawGeometry($null, $arrow, (Get-Geometry 'M 17.5 6.5 Q 24.5 6.5 24.5 13'))
    $context.DrawGeometry($null, $arrow, (Get-Geometry 'M 21.6 10.6 L 24.5 13.5 L 27.4 10.6'))
}
