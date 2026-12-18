# =====================================================================================
#  Fabrique le paquet à partager (pour le développeur) :  publication\ArchiTheque-<version>-win-x64.zip
#  Il contient ArchiThèque en un seul fichier (rien d'autre à installer), l'add-in Revit déjà compilé,
#  les scripts d'installation et les licences. Ce script ne publie rien sur Internet.
# =====================================================================================
param([string]$DossierRevit = 'C:\Program Files\Autodesk\Revit 2026')
$ErrorActionPreference = 'Stop'
$racine = Split-Path -Parent $PSScriptRoot
$version = ([xml](Get-Content "$racine\src\App\ArchiTheque.App.csproj" -Raw)).SelectSingleNode('//Version').InnerText
$nom = "ArchiTheque-$version-win-x64"
$travail = Join-Path $env:TEMP ('ArchiTheque-paquet-' + [guid]::NewGuid().ToString('N'))
$paquet = Join-Path $travail $nom
$sortie = Join-Path $racine 'publication'
# Les chemins de ce PC (donc le nom du compte Windows) ne doivent pas se retrouver dans les programmes.
$options = @('-c', 'Release', '--nologo', '-v', 'q', '-p:DebugType=none', '-p:ContinuousIntegrationBuild=true', "-p:PathMap=$racine=/ArchiTheque")

try {
    New-Item -ItemType Directory -Force "$paquet\programme\AddinRevit", "$paquet\scripts", "$paquet\licences", $sortie | Out-Null

    Write-Host "1/4  Compilation d'ArchiThèque (un seul fichier)..."
    dotnet publish "$racine\src\App\ArchiTheque.App.csproj" @options -r win-x64 --self-contained true -o "$travail\app" `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
    if ($LASTEXITCODE -ne 0) { throw "La compilation d'ArchiThèque a échoué." }
    Copy-Item "$travail\app\ArchiTheque.App.exe" "$paquet\programme"

    Write-Host "2/4  Compilation de l'add-in Revit..."
    # Sortie intermédiaire à part, pour ne pas réutiliser une compilation de travail.
    dotnet build "$racine\src\Revit\ArchiTheque.Revit.csproj" @options --no-incremental -o "$travail\addin" "-p:DossierRevit=$DossierRevit"
    if ($LASTEXITCODE -ne 0) { throw "La compilation de l'add-in a échoué." }
    Copy-Item "$travail\addin\ArchiTheque.Revit.dll", "$travail\addin\ArchiTheque.Revit.deps.json" "$paquet\programme\AddinRevit"

    Write-Host "3/4  Scripts et licences..."
    Copy-Item "$PSScriptRoot\paquet\*.cmd", "$PSScriptRoot\paquet\LISEZ-MOI.txt", "$racine\LICENSE" $paquet
    Copy-Item "$PSScriptRoot\paquet\installer-paquet.ps1", "$PSScriptRoot\desinstaller-architheque.ps1", "$PSScriptRoot\desinstaller-addin-revit.ps1" "$paquet\scripts"
    Copy-Item "$racine\licences\*" "$paquet\licences"

    # Contrôle : aucun chemin personnel dans ce qui va être partagé.
    foreach ($fichier in Get-ChildItem $paquet -Recurse -File) {
        $octets = [IO.File]::ReadAllBytes($fichier.FullName)
        foreach ($codage in [Text.Encoding]::UTF8, [Text.Encoding]::Unicode) {
            if ([Text.Encoding]::GetEncoding(28591).GetString($octets).Contains([Text.Encoding]::GetEncoding(28591).GetString($codage.GetBytes($env:USERPROFILE)))) {
                throw "Chemin personnel trouvé dans $($fichier.Name) : paquet non créé."
            }
        }
    }

    Write-Host "4/4  Création du .zip..."
    $zip = Join-Path $sortie "$nom.zip"
    if (Test-Path $zip) { Remove-Item $zip -Confirm:$false }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($paquet, $zip, 'Optimal', $true, [Text.Encoding]::UTF8)
    $empreinte = (Get-FileHash $zip -Algorithm SHA256).Hash
    Write-Host ("Paquet prêt : {0} ({1:N0} Mo)" -f $zip, ((Get-Item $zip).Length / 1MB)) -ForegroundColor Green
    Write-Host "Empreinte SHA-256 : $empreinte"
}
finally {
    if (Test-Path $travail) { Remove-Item $travail -Recurse -Force -Confirm:$false }
}
