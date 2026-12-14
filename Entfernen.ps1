param([switch]$KeepSettings)
$ErrorActionPreference = 'Stop'
$target = [System.IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'SitzSteh'))
$expected = [System.IO.Path]::GetFullPath((Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'SitzSteh'))
if (-not [string]::Equals($target, $expected, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw 'Unerwartetes Installationsverzeichnis. Abbruch.'
}
$exe = Join-Path $target 'SitzSteh.exe'
$runPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$entry = Get-ItemPropertyValue -Path $runPath -Name 'SitzSteh' -ErrorAction SilentlyContinue
if ($entry -and $entry -like ('"' + $exe + '"*')) {
    Remove-ItemProperty -Path $runPath -Name 'SitzSteh'
}
Get-Process -Name SitzSteh -ErrorAction SilentlyContinue | ForEach-Object {
    if ($_.Path -and [string]::Equals($_.Path, $exe, [System.StringComparison]::OrdinalIgnoreCase)) {
        Stop-Process -Id $_.Id -Force
    }
}
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) 'Sitz & Steh.lnk'
if (Test-Path -LiteralPath $shortcutPath) {
    $shell = New-Object -ComObject WScript.Shell
    if ([string]::Equals($shell.CreateShortcut($shortcutPath).TargetPath, $exe, [System.StringComparison]::OrdinalIgnoreCase)) {
        Remove-Item -LiteralPath $shortcutPath
    }
}
# Remove only the app's known files, with no recursive directory deletion.
$files = @('SitzSteh.exe', 'ANLEITUNG.txt', 'Entfernen.cmd', 'Entfernen.ps1')
if (-not $KeepSettings) { $files += @('Einstellungen.json', 'Einstellungen.json.tmp', 'Fehler.log') }
foreach ($file in $files) {
    $path = Join-Path $target $file
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force }
}
if ((Test-Path -LiteralPath $target) -and @(Get-ChildItem -LiteralPath $target -Force).Count -eq 0) {
    Remove-Item -LiteralPath $target
}
Write-Output 'Sitz & Steh wurde entfernt. Autostart ist ausgeschaltet.'
