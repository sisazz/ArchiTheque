@echo off
rem Double-cliquez sur ce fichier pour retirer l'add-in de Revit.
if not exist "%~dp0scripts\desinstaller-addin-revit.ps1" (
  echo Extrayez d'abord TOUT le .zip : clic droit, puis Extraire tout.
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\desinstaller-addin-revit.ps1"
pause
