param([switch]$Tests)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
$root = Split-Path -Parent $PSScriptRoot
$wavePath = Join-Path $PSScriptRoot 'Chime.wav'

# A soft, short two-note chime. No network resources or external packages.
$sampleRate = 22050
$duration = 0.65
$samples = [int]($sampleRate * $duration)
$stream = [System.IO.File]::Create($wavePath)
$writer = [System.IO.BinaryWriter]::new($stream)
try {
    $ascii = [System.Text.Encoding]::ASCII
    $writer.Write($ascii.GetBytes('RIFF'))
    $writer.Write([int](36 + $samples * 2))
    $writer.Write($ascii.GetBytes('WAVEfmt '))
    $writer.Write([int]16)
    $writer.Write([int16]1)
    $writer.Write([int16]1)
    $writer.Write([int]$sampleRate)
    $writer.Write([int]($sampleRate * 2))
    $writer.Write([int16]2)
    $writer.Write([int16]16)
    $writer.Write($ascii.GetBytes('data'))
    $writer.Write([int]($samples * 2))
    for ($i = 0; $i -lt $samples; $i++) {
        $time = $i / $sampleRate
        $value = 0.0
        if ($time -lt 0.25) {
            $envelope = [Math]::Min(1.0, $time / 0.018) * [Math]::Exp(-11 * $time)
            $value += 0.22 * $envelope * [Math]::Sin(2 * [Math]::PI * 659.25 * $time)
        }
        if ($time -ge 0.18) {
            $localTime = $time - 0.18
            $envelope = [Math]::Min(1.0, $localTime / 0.018) * [Math]::Exp(-9 * $localTime)
            $value += 0.19 * $envelope * [Math]::Sin(2 * [Math]::PI * 880 * $localTime)
        }
        $writer.Write([int16]($value * 32767))
    }
} finally { $writer.Dispose(); $stream.Dispose() }

Add-Type -AssemblyName System.Drawing
$bitmap = [System.Drawing.Bitmap]::new(64, 64)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.Clear([System.Drawing.Color]::FromArgb(27, 47, 45))
$pen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(211, 241, 161), 4)
$brush = [System.Drawing.SolidBrush]::new($pen.Color)
try {
    $graphics.FillEllipse($brush, 12, 8, 10, 10)
    $graphics.DrawLine($pen, 17, 22, 17, 40)
    $graphics.DrawLine($pen, 17, 40, 12, 59)
    $graphics.DrawLine($pen, 17, 40, 24, 59)
    $graphics.DrawLine($pen, 18, 26, 28, 33)
    $graphics.DrawLine($pen, 28, 33, 37, 33)
    $graphics.DrawLine($pen, 32, 33, 58, 33)
    $graphics.DrawLine($pen, 52, 33, 52, 59)
    $graphics.DrawLine($pen, 40, 33, 40, 59)
    $png = [System.IO.MemoryStream]::new()
    try {
        $bitmap.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
        $iconWriter = [System.IO.BinaryWriter]::new([System.IO.File]::Create((Join-Path $PSScriptRoot 'App.ico')))
        try {
            $iconWriter.Write([int16]0); $iconWriter.Write([int16]1); $iconWriter.Write([int16]1)
            $iconWriter.Write([byte]64); $iconWriter.Write([byte]64); $iconWriter.Write([byte]0); $iconWriter.Write([byte]0)
            $iconWriter.Write([int16]1); $iconWriter.Write([int16]32)
            $iconWriter.Write([int]$png.Length); $iconWriter.Write([int]22)
            $iconWriter.Write($png.ToArray())
        } finally { $iconWriter.Dispose() }
    } finally { $png.Dispose() }
} finally { $pen.Dispose(); $brush.Dispose(); $graphics.Dispose(); $bitmap.Dispose() }

$compilerArgs = @('/nologo', '/target:winexe', '/optimize+', '/platform:anycpu', '/codepage:65001',
    '/reference:System.Windows.Forms.dll', '/reference:System.Drawing.dll', '/reference:System.Runtime.Serialization.dll',
    ('/win32manifest:' + (Join-Path $PSScriptRoot 'app.manifest')),
    ('/win32icon:' + (Join-Path $PSScriptRoot 'App.ico')),
    ('/resource:' + $wavePath + ',SitzSteh.Chime.wav'),
    ('/out:' + (Join-Path $root 'SitzSteh.exe')),
    (Join-Path $PSScriptRoot 'Rhythm.cs'), (Join-Path $PSScriptRoot 'App.cs'))
& $compiler @compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'Kompilierung fehlgeschlagen.' }
Write-Output ('Erstellt: ' + (Join-Path $root 'SitzSteh.exe'))
if ($Tests) {
    $testExe = Join-Path ([System.IO.Path]::GetTempPath()) ('SitzSteh-Tests-' + [Guid]::NewGuid().ToString('N') + '.exe')
    try {
        & $compiler /nologo /target:exe /codepage:65001 ('/out:' + $testExe) (Join-Path $PSScriptRoot 'Rhythm.cs') (Join-Path $PSScriptRoot 'Tests.cs')
        if ($LASTEXITCODE -ne 0) { throw 'Test-Kompilierung fehlgeschlagen.' }
        & $testExe
        if ($LASTEXITCODE -ne 0) { throw 'Tests fehlgeschlagen.' }
    } finally { if (Test-Path -LiteralPath $testExe) { Remove-Item -LiteralPath $testExe } }
    $uiTestExe = Join-Path ([System.IO.Path]::GetTempPath()) ('SitzSteh-UiTests-' + [Guid]::NewGuid().ToString('N') + '.exe')
    try {
        & $compiler /nologo /target:exe /main:UiTests /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Runtime.Serialization.dll ('/resource:' + $wavePath + ',SitzSteh.Chime.wav') ('/out:' + $uiTestExe) (Join-Path $PSScriptRoot 'Rhythm.cs') (Join-Path $PSScriptRoot 'App.cs') (Join-Path $PSScriptRoot 'UiTests.cs')
        if ($LASTEXITCODE -ne 0) { throw 'UI-Test-Kompilierung fehlgeschlagen.' }
        & $uiTestExe
        if ($LASTEXITCODE -ne 0) { throw 'UI-Tests fehlgeschlagen.' }
    } finally { if (Test-Path -LiteralPath $uiTestExe) { Remove-Item -LiteralPath $uiTestExe } }
}
