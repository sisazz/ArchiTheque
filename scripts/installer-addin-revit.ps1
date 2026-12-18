# =====================================================================================
#  Installe l'add-in ArchiThèque dans Revit (2025 et versions suivantes).
#  À lancer de préférence avec « Installer l'add-in Revit.cmd » (double-clic).
#
#  Ce que fait ce script :
#   1. compile l'add-in et le copie dans  %LOCALAPPDATA%\ArchiThèque\AddinRevit ;
#   2. écrit le fichier « ArchiTheque.addin » dans le dossier des add-ins de chaque version
#      de Revit installée (2025 et +) : %APPDATA%\Autodesk\Revit\Addins\<année>.
#  Rien d'autre n'est modifié. Pour tout retirer : « Désinstaller l'add-in Revit.cmd ».
# =====================================================================================
$ErrorActionPreference = 'Stop'
$racineProjet = Split-Path -Parent $PSScriptRoot
$cible = Join-Path $env:LOCALAPPDATA 'ArchiThèque\AddinRevit'

if (Get-Process Revit -ErrorAction SilentlyContinue) {
    Write-Host "Revit est ouvert : fermez-le, puis relancez l'installation." -ForegroundColor Yellow
    exit 1
}

# Versions de Revit installées (2025 et +), d'après les dossiers de Program Files.
$versions = Get-ChildItem 'C:\Program Files\Autodesk' -Directory -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match '^Revit (\d{4})$' -and [int]$Matches[1] -ge 2025 } |
    ForEach-Object { $_.Name.Substring(6) }
if (-not $versions) {
    Write-Host "Aucune version de Revit 2025 ou plus récente n'a été trouvée." -ForegroundColor Yellow
    exit 1
}

Write-Host "1/2  Compilation de l'add-in..."
$revitLePlusRecent = "C:\Program Files\Autodesk\Revit $($versions | Sort-Object | Select-Object -Last 1)"
dotnet build "$racineProjet\src\Revit\ArchiTheque.Revit.csproj" -c Release -o $cible --nologo -v q "-p:DossierRevit=$revitLePlusRecent"
if ($LASTEXITCODE -ne 0) { Write-Host "La compilation a échoué." -ForegroundColor Red; exit 1 }

Write-Host "2/2  Déclaration de l'add-in auprès de Revit..."
$manifeste = @"
<?xml version="1.0" encoding="utf-8"?>
<!-- Déclare l'add-in ArchiThèque à Revit (installé par ArchiThèque). -->
<RevitAddIns>
  <AddIn Type="Application">
    <Name>ArchiThèque</Name>
    <Assembly>$cible\ArchiTheque.Revit.dll</Assembly>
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

Write-Host ""
Write-Host "Installation terminée. Au prochain démarrage, Revit demandera s'il faut charger" -ForegroundColor Green
Write-Host "l'add-in « ArchiThèque » (non signé) : choisissez « Toujours charger »." -ForegroundColor Green
