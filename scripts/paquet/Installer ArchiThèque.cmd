@echo off
rem Double-cliquez sur ce fichier pour installer ArchiThèque.
if not exist "%~dp0scripts\installer-paquet.ps1" (
  echo Extrayez d'abord TOUT le .zip : clic droit, puis Extraire tout.
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\installer-paquet.ps1"
pause
