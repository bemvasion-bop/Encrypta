param(
    [string]$VideoPath,
    [string]$OutputDirectory,
    [double[]]$Times
)

Add-Type -AssemblyName PresentationCore,WindowsBase

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

$player = New-Object System.Windows.Media.MediaPlayer
$player.Open([Uri]$VideoPath)
Start-Sleep -Milliseconds 1500

$index = 0
foreach ($time in $Times) {
    $player.Position = [TimeSpan]::FromSeconds($time)
    Start-Sleep -Milliseconds 900

    $drawing = New-Object System.Windows.Media.DrawingVisual
    $context = $drawing.RenderOpen()
    $context.DrawVideo($player, (New-Object System.Windows.Rect(0, 0, 1920, 1080)))
    $context.Close()

    $bitmap = New-Object System.Windows.Media.Imaging.RenderTargetBitmap(
        1920,
        1080,
        96,
        96,
        [System.Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($drawing)

    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))

    $outputPath = Join-Path $OutputDirectory ("frame-{0:D2}-{1}.png" -f $index, [int]$time)
    $stream = [System.IO.File]::Create($outputPath)
    $encoder.Save($stream)
    $stream.Close()
    Write-Output $outputPath

    $index++
}

$player.Close()
