# =====================================================================================
#  Retire ArchiThèque : supprime le programme installé (%LOCALAPPDATA%\Programs\ArchiThèque)
#  et ses raccourcis (menu Démarrer, Bureau).
#  Vos DONNÉES ne sont PAS supprimées (base, réglages, vignettes dans %LOCALAPPDATA%\ArchiThèque),
#  ni bien sûr votre bibliothèque de ressources. L'add-in Revit a son propre script.
# =====================================================================================
$ErrorActionPreference = 'Stop'

if (Get-Process ArchiTheque.App -ErrorAction SilentlyContinue) {
    Write-Host "ArchiThèque est ouverte : fermez-la, puis relancez la désinstallation." -ForegroundColor Yellow
    exit 1
}

foreach ($dossier in @([Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('Desktop'))) {
    $raccourci = Join-Path $dossier 'ArchiThèque.lnk'
    if (Test-Path $raccourci) { Remove-Item $raccourci -Confirm:$false; Write-Host "Raccourci retiré : $raccourci" }
}

$programme = Join-Path $env:LOCALAPPDATA 'Programs\ArchiThèque'
if (Test-Path $programme) { Remove-Item $programme -Recurse -Confirm:$false; Write-Host "Programme retiré : $programme" }
Write-Host "Désinstallation terminée (vos données sont conservées)." -ForegroundColor Green
