param([switch]$NoLaunch)
$ErrorActionPreference = 'Stop'
$target = Join-Path $env:LOCALAPPDATA 'SitzSteh'
$exe = Join-Path $target 'SitzSteh.exe'
$source = Join-Path $PSScriptRoot 'SitzSteh.exe'
if (-not (Test-Path -LiteralPath $source)) { throw 'SitzSteh.exe fehlt neben dem Installationsskript.' }

# Only stop this user's installed copy, never another program with a similar name.
Get-Process -Name SitzSteh -ErrorAction SilentlyContinue | ForEach-Object {
    if ($_.Path -and [string]::Equals($_.Path, $exe, [System.StringComparison]::OrdinalIgnoreCase)) {
        Stop-Process -Id $_.Id -Force
    }
}
New-Item -ItemType Directory -Path $target -Force | Out-Null
if (-not [string]::Equals($source, $exe, [System.StringComparison]::OrdinalIgnoreCase)) {
    Copy-Item -LiteralPath $source -Destination $exe -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Entfernen.ps1') -Destination (Join-Path $target 'Entfernen.ps1') -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Entfernen.cmd') -Destination (Join-Path $target 'Entfernen.cmd') -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ANLEITUNG.txt') -Destination (Join-Path $target 'ANLEITUNG.txt') -Force
}
$runPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
New-Item -Path $runPath -Force | Out-Null
$command = '"' + $exe + '" --background'
New-ItemProperty -Path $runPath -Name 'SitzSteh' -Value $command -PropertyType String -Force | Out-Null

$shell = New-Object -ComObject WScript.Shell
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) 'Sitz & Steh.lnk'
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = $target
$shortcut.IconLocation = $exe + ',0'
$shortcut.Description = 'Stündlich zwischen Sitzen und Stehen wechseln'
$shortcut.Save()
Write-Output ('Installiert: ' + $exe)
Write-Output ('Autostart: ' + $command)
Write-Output ('Startmenü: ' + $shortcutPath)
if (-not $NoLaunch) { Start-Process -FilePath $exe -ArgumentList '--background' -WindowStyle Hidden }
