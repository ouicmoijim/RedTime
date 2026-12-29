# Publie RedTime dans artifacts\RedTime : l'agent natif, et la fenêtre dans le sous-dossier « ui ».
# Exige les outils C++ de Visual Studio, utilisés par la compilation native.
# « -Name Essai » publie dans artifacts\Essai, pour essayer une version pendant qu'une autre tourne.
# « -EmbedDotnet » met .NET dans le dossier de la fenêtre, pour un ordinateur qui ne l'a pas (voir package.ps1).
param([ValidatePattern('^\w+$')][string]$Name = 'RedTime', [switch]$EmbedDotnet, [string]$Version)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$output = Join-Path $root 'artifacts' | Join-Path -ChildPath $Name

# Les scripts de Visual Studio cherchent vswhere.exe dans le PATH et échouent sans lui.
$env:PATH += ";${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"

if (Test-Path $output) { Remove-Item $output -Recurse -Force }
$options = @("-p:EmbedDotnet=$($EmbedDotnet.IsPresent.ToString().ToLowerInvariant())")
if ($Version) { $options += "-p:Version=$Version" }
dotnet publish (Join-Path $root 'src\RedTime.Agent') -c Release -o $output --nologo -v quiet @options
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$size = (Get-ChildItem $output -Recurse -File -Exclude *.pdb | Measure-Object Length -Sum).Sum / 1MB
'Publié dans {0} ({1:N1} Mo)' -f $output, $size
