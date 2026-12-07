param(
    [Parameter(Mandatory = $true)]
    [string]$ApiUrl,
    [string]$OutputDirectory = (Join-Path $env:USERPROFILE "Downloads")
)

$ErrorActionPreference = "Stop"
$apiUri = $null
if (-not [Uri]::TryCreate($ApiUrl, [UriKind]::Absolute, [ref]$apiUri) -or $apiUri.Scheme -ne "https") {
    throw "L'URL de l'API doit etre une adresse HTTPS valide."
}
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$project = Join-Path $repositoryRoot "src\IsshinAsshina.App\IsshinAsshina.App.csproj"
$certificate = Join-Path $env:LOCALAPPDATA "IsshinAsshina\Server\IsshinAsshina-server.cer"
$installer = Join-Path $PSScriptRoot "Install-IsshinClient.ps1"
if (-not (Test-Path -LiteralPath $certificate)) {
    throw "Certificat serveur introuvable : $certificate"
}

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$packageName = "IsshinAsshina-Client-" + (Get-Date -Format "yyyyMMdd-HHmmss")
$packageDirectory = Join-Path $OutputDirectory $packageName
$publishDirectory = Join-Path $packageDirectory "publish"
New-Item -ItemType Directory -Path $publishDirectory | Out-Null

dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false -o $publishDirectory
if ($LASTEXITCODE -ne 0) {
    throw "La publication du client a échoué."
}

$resolvedInstaller = (Resolve-Path -LiteralPath $installer).Path
Copy-Item -LiteralPath $resolvedInstaller -Destination $packageDirectory
Copy-Item -LiteralPath $certificate -Destination (Join-Path $packageDirectory "IsshinAsshina-server.cer")
Get-ChildItem -LiteralPath $publishDirectory -File |
    Copy-Item -Destination $packageDirectory -Force
Remove-Item -LiteralPath $publishDirectory -Recurse -Force
@"
URL de l'API : $ApiUrl
Commande d'installation : .\Install-IsshinClient.ps1 -ApiUrl "$ApiUrl"
Prerequis IA sur chaque poste : installer Ollama, executer "ollama pull llama3.2:1b" et laisser son service local demarre avant l'installation.
Certificate SHA-256: $((Get-FileHash -LiteralPath $certificate -Algorithm SHA256).Hash)
"@ | Set-Content -LiteralPath (Join-Path $packageDirectory "Installation.txt") -Encoding UTF8

$zipPath = Join-Path $OutputDirectory "$packageName.zip"
Compress-Archive -Path (Join-Path $packageDirectory "*") -DestinationPath $zipPath -CompressionLevel Optimal
Write-Output "Paquet client : $zipPath"
Write-Output "SHA-256 : $((Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash)"
Write-Output "Sur chaque poste : decompresser, puis executer Install-IsshinClient.ps1."
