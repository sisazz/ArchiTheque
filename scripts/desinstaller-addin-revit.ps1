# =====================================================================================
#  Retire l'add-in ArchiThèque de Revit : supprime les fichiers « ArchiTheque.addin »
#  des dossiers d'add-ins de Revit et le dossier %LOCALAPPDATA%\ArchiThèque\AddinRevit.
#  Aucun autre fichier n'est touché (ni la bibliothèque, ni la base d'ArchiThèque).
# =====================================================================================
$ErrorActionPreference = 'Stop'

if (Get-Process Revit -ErrorAction SilentlyContinue) {
    Write-Host "Revit est ouvert : fermez-le, puis relancez la désinstallation." -ForegroundColor Yellow
    exit 1
}

Get-ChildItem (Join-Path $env:APPDATA 'Autodesk\Revit\Addins') -Directory -ErrorAction SilentlyContinue | ForEach-Object {
    $manifeste = Join-Path $_.FullName 'ArchiTheque.addin'
    if (Test-Path $manifeste) {
        Remove-Item $manifeste -Confirm:$false
        Write-Host "Revit $($_.Name) : add-in retiré"
    }
}

$dossier = Join-Path $env:LOCALAPPDATA 'ArchiThèque\AddinRevit'
if (Test-Path $dossier) { Remove-Item $dossier -Recurse -Confirm:$false }
Write-Host "Désinstallation terminée." -ForegroundColor Green
