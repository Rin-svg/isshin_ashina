param(
    [string]$OutputDirectory = (Join-Path $env:LOCALAPPDATA (
        "Programs\IsshinAsshina\Server-" + (Get-Date -Format "yyyyMMdd-HHmmss")
    ))
)

$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$project = Join-Path $repositoryRoot "src\IsshinAsshina.Server\IsshinAsshina.Server.csproj"
$resolvedOutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$serverDataDirectory = [IO.Path]::GetFullPath(
    (Join-Path $env:LOCALAPPDATA "IsshinAsshina\Server"))
$serverDataPrefix = $serverDataDirectory.TrimEnd([IO.Path]::DirectorySeparatorChar) `
    + [IO.Path]::DirectorySeparatorChar
$publishesIntoServerData = $resolvedOutputDirectory.StartsWith(
    $serverDataPrefix,
    [StringComparison]::OrdinalIgnoreCase)
$publishesOverServerData = $resolvedOutputDirectory.Equals(
    $serverDataDirectory,
    [StringComparison]::OrdinalIgnoreCase)
if ($publishesIntoServerData -or $publishesOverServerData) {
    throw "Le dossier de publication ne doit pas contenir les clés DPAPI ou la configuration du serveur."
}

New-Item -ItemType Directory -Force -Path $resolvedOutputDirectory | Out-Null
dotnet publish $project -c Release --no-self-contained -o $resolvedOutputDirectory
if ($LASTEXITCODE -ne 0) {
    throw "La publication du serveur Isshin a échoué."
}

$serverExecutable = Join-Path $resolvedOutputDirectory "IsshinAsshina.Server.exe"
if (-not (Test-Path -LiteralPath $serverExecutable -PathType Leaf)) {
    throw "L'exécutable publié du serveur est introuvable : $serverExecutable"
}

Write-Output "Serveur publié : $serverExecutable"
Write-Output "Données DPAPI conservées séparément : $serverDataDirectory"
