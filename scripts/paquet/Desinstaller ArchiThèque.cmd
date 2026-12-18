@echo off
rem Double-cliquez sur ce fichier pour retirer ArchiThèque (vos données sont conservées).
if not exist "%~dp0scripts\desinstaller-architheque.ps1" (
  echo Extrayez d'abord TOUT le .zip : clic droit, puis Extraire tout.
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\desinstaller-architheque.ps1"
pause
