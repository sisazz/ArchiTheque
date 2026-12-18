# =====================================================================================
#  Installe (ou met à jour) ArchiThèque sur ce poste.
#  À lancer de préférence avec « Installer ArchiThèque.cmd » (double-clic).
#
#  Ce que fait ce script :
#   1. compile une version finale d'ArchiThèque dans  %LOCALAPPDATA%\Programs\ArchiThèque ;
#   2. crée un raccourci « ArchiThèque » dans le menu Démarrer et sur le Bureau.
#  Vos données (base, réglages, vignettes) ne sont pas touchées : elles restent dans
#  %LOCALAPPDATA%\ArchiThèque. Pour tout retirer : « Desinstaller ArchiThèque.cmd ».
# =====================================================================================
$ErrorActionPreference = 'Stop'
$racineProjet = Split-Path -Parent $PSScriptRoot
$cible = Join-Path $env:LOCALAPPDATA 'Programs\ArchiThèque'
$exe = Join-Path $cible 'ArchiTheque.App.exe'

if (Get-Process ArchiTheque.App -ErrorAction SilentlyContinue) {
    Write-Host "ArchiThèque est ouverte : fermez-la, puis relancez l'installation." -ForegroundColor Yellow
    exit 1
}

Write-Host "1/2  Compilation de la version finale..."
# Compilation dans un dossier provisoire : si elle échoue, la version installée reste en place.
$provisoire = Join-Path $env:TEMP ('ArchiTheque-installation-' + [guid]::NewGuid().ToString('N'))
try {
    dotnet publish "$racineProjet\src\App\ArchiTheque.App.csproj" -c Release -o $provisoire --nologo -v q
    if ($LASTEXITCODE -ne 0) { Write-Host "La compilation a échoué." -ForegroundColor Red; exit 1 }

    # Ménage : seuls les restes connus des versions précédentes sont retirés (composants pour d'autres
    # systèmes, fichiers de débogage, documentation). Tout autre fichier du dossier est laissé.
    New-Item -ItemType Directory -Force $cible | Out-Null
    foreach ($nom in 'runtimes', 'ArchiTheque.App.pdb', 'ArchiTheque.Core.pdb', 'Microsoft.Web.WebView2.Core.xml',
                     'Microsoft.Web.WebView2.WinForms.xml', 'Microsoft.Web.WebView2.Wpf.xml') {
        $ancien = Join-Path $cible $nom
        if (Test-Path $ancien) { Remove-Item $ancien -Recurse -Force -Confirm:$false }
    }
    Copy-Item (Join-Path $provisoire '*') $cible -Recurse -Force
}
finally {
    if (Test-Path $provisoire) { Remove-Item $provisoire -Recurse -Force -Confirm:$false }
}

Write-Host "2/2  Création des raccourcis..."
$shell = New-Object -ComObject WScript.Shell
foreach ($dossier in @([Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('Desktop'))) {
    $raccourci = $shell.CreateShortcut((Join-Path $dossier 'ArchiThèque.lnk'))
    $raccourci.TargetPath = $exe
    $raccourci.WorkingDirectory = $cible
    $raccourci.Description = 'ArchiThèque – gestion de ressources d''architecture'
    $raccourci.Save()
    Write-Host "     $dossier : OK"
}

Write-Host ""
Write-Host "Installation terminée : lancez ArchiThèque depuis le menu Démarrer ou le Bureau." -ForegroundColor Green
