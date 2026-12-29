# Fabrique l'installateur de RedTime dans Releases\ : RedTimeApp-win-Setup.exe et les fichiers de mise à jour.
# Rien n'est publié : voir .github\workflows\release.yml.
#   -Version 0.2.0   une autre version que celle de Directory.Build.props, pour essayer une mise à jour
#   -Output Essais   un autre dossier que Releases
param([ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version, [string]$Output = 'Releases')

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (-not $Version) {
    $Version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
}

# La fenêtre embarque .NET : l'installer à part demanderait les droits administrateur.
& (Join-Path $PSScriptRoot 'publish.ps1') -Name Paquet -EmbedDotnet -Version $Version
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Push-Location $root
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    # Ne jamais donner « RedTime » comme identifiant : Velopack s'installe dans %LOCALAPPDATA%\<identifiant> et
    # efface tout ce dossier à la désinstallation. Les données de l'utilisateur sont dans %LOCALAPPDATA%\RedTime.
    # L'agent répond lui-même aux appels de l'installateur (Installation.cs), d'où skipVeloAppCheck.
    dotnet vpk --skip-updates pack `
        --packId RedTimeApp `
        --packTitle RedTime `
        --packAuthors RedTime `
        --packVersion $Version `
        --runtime win-x64 `
        --packDir (Join-Path $root 'artifacts\Paquet') `
        --mainExe RedTime.exe `
        --icon (Join-Path $root 'assets\redtime.ico') `
        --shortcuts StartMenuRoot `
        --splashProgressColor '#801616' `
        --noPortable `
        --skipVeloAppCheck `
        --outputDir $Output
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally {
    Pop-Location
}
