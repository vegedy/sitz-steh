@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Installieren.ps1"
if errorlevel 1 (
  echo.
  echo Installation fehlgeschlagen. Die Meldung oben zeigt den Grund.
  pause
  exit /b 1
)
