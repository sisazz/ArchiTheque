# =====================================================================================
#  Installe (ou met à jour) ArchiThèque à partir du paquet téléchargé. Aucun autre outil n'est nécessaire.
#  À lancer avec « Installer ArchiThèque.cmd » (double-clic), après avoir extrait tout le .zip.
#
#  Ce que fait ce script, pour votre compte Windows seulement (pas de droits administrateur) :
#   1. copie le programme dans  %LOCALAPPDATA%\Programs\ArchiThèque ;
#   2. crée un raccourci dans le menu Démarrer et sur le Bureau ;
#   3. si Revit 2026 ou plus récent est installé, propose d'ajouter l'add-in « Charger dans Revit ».
#  Vos données (%LOCALAPPDATA%\ArchiThèque) et vos bibliothèques ne sont pas touchées.
# =====================================================================================
$ErrorActionPreference = 'Stop'
$paquet = Split-Path -Parent $PSScriptRoot
$source = Join-Path $paquet 'programme\ArchiTheque.App.exe'
$sourceAddin = Join-Path $paquet 'programme\AddinRevit'
$cible = Join-Path $env:LOCALAPPDATA 'Programs\ArchiThèque'
$exe = Join-Path $cible 'ArchiTheque.App.exe'

if (-not (Test-Path $source)) {
    Write-Host "Fichiers introuvables : extrayez d'abord TOUT le .zip (clic droit > Extraire tout)." -ForegroundColor Yellow
    exit 1
}
if (Get-Process ArchiTheque.App -ErrorAction SilentlyContinue) {
    Write-Host "ArchiThèque est ouverte : fermez-la, puis relancez l'installation." -ForegroundColor Yellow
    exit 1
}

Write-Host "1/3  Copie du programme..."
New-Item -ItemType Directory -Force $cible | Out-Null
Copy-Item $source $exe -Force
# Ménage : fichiers d'une version précédente en plusieurs morceaux, remplacés par le programme en un seul fichier.
foreach ($nom in 'ArchiTheque.App.dll', 'ArchiTheque.App.deps.json', 'ArchiTheque.App.runtimeconfig.json',
                 'ArchiTheque.Core.dll', 'CommunityToolkit.Mvvm.dll', 'e_sqlite3.dll', 'Microsoft.Data.Sqlite.dll',
                 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll', 'Microsoft.Web.WebView2.Wpf.dll',
                 'SQLitePCLRaw.batteries_v2.dll', 'SQLitePCLRaw.core.dll', 'SQLitePCLRaw.provider.e_sqlite3.dll',
                 'WebView2Loader.dll', 'Wpf.Ui.dll', 'runtimes') {
    $ancien = Join-Path $cible $nom
    if (Test-Path $ancien) { Remove-Item $ancien -Recurse -Force -Confirm:$false }
}

Write-Host "2/3  Création des raccourcis..."
$shell = New-Object -ComObject WScript.Shell
foreach ($dossier in @([Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('Desktop'))) {
    $raccourci = $shell.CreateShortcut((Join-Path $dossier 'ArchiThèque.lnk'))
    $raccourci.TargetPath = $exe
    $raccourci.WorkingDirectory = $cible
    $raccourci.Description = 'ArchiThèque – gestion de ressources d''architecture'
    $raccourci.Save()
}

Write-Host "3/3  Add-in Revit (facultatif)..."
$versions = @(Get-ChildItem (Join-Path $env:ProgramFiles 'Autodesk') -Directory -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match '^Revit (\d{4})$' -and [int]$Matches[1] -ge 2026 } |
    ForEach-Object { $_.Name.Substring(6) })
if (-not $versions) {
    Write-Host "     Revit 2026 ou plus récent non trouvé : étape ignorée."
}
elseif ((Read-Host "     Revit $($versions -join ', ') trouvé. Ajouter le bouton « Charger dans Revit » ? (O/N)") -notmatch '^[oOyY]') {
    Write-Host "     Étape ignorée. Pour l'ajouter plus tard, relancez cette installation."
}
elseif (Get-Process Revit -ErrorAction SilentlyContinue) {
    Write-Host "     Revit est ouvert : fermez-le, puis relancez cette installation pour ajouter l'add-in." -ForegroundColor Yellow
}
else {
    $cibleAddin = Join-Path $env:LOCALAPPDATA 'ArchiThèque\AddinRevit'
    New-Item -ItemType Directory -Force $cibleAddin | Out-Null
    Copy-Item (Join-Path $sourceAddin '*') $cibleAddin -Force
    $dll = [Security.SecurityElement]::Escape((Join-Path $cibleAddin 'ArchiTheque.Revit.dll'))
    $manifeste = @"
<?xml version="1.0" encoding="utf-8"?>
<!-- Déclare l'add-in ArchiThèque à Revit (installé par ArchiThèque). -->
<RevitAddIns>
  <AddIn Type="Application">
    <Name>ArchiThèque</Name>
    <Assembly>$dll</Assembly>
    <AddInId>a0375626-9d5e-4ea5-9445-813cbb2382b7</AddInId>
    <FullClassName>ArchiTheque.Revit.Application</FullClassName>
    <VendorId>ARCHITHEQUE</VendorId>
    <VendorDescription>ArchiThèque – gestion de ressources</VendorDescription>
  </AddIn>
</RevitAddIns>
"@
    foreach ($annee in $versions) {
        $dossier = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$annee"
        New-Item -ItemType Directory -Force $dossier | Out-Null
        Set-Content -Path (Join-Path $dossier 'ArchiTheque.addin') -Value $manifeste -Encoding UTF8
        Write-Host "     Revit $annee : OK"
    }
    Write-Host "     Au prochain démarrage de Revit, choisissez « Toujours charger » pour ArchiThèque."
}

Write-Host ""
Write-Host "Installation terminée : lancez ArchiThèque depuis le menu Démarrer ou le Bureau." -ForegroundColor Green
