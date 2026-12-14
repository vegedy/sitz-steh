@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Entfernen.ps1"
if errorlevel 1 (
  echo.
  echo Entfernen fehlgeschlagen. Die Meldung oben zeigt den Grund.
  pause
  exit /b 1
)
