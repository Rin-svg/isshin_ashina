param(
    [string]$OutputDirectory = (Join-Path $env:USERPROFILE "Downloads"),
    [string]$Version = "1.0.1",
    [string]$InnoCompiler
)

$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$project = Join-Path $repositoryRoot "src\IsshinAsshina.App\IsshinAsshina.App.csproj"
$setupScript = Join-Path $PSScriptRoot "IsshinAsshina.iss"
$licenseFile = Join-Path $PSScriptRoot "License.txt"
$certificate = Join-Path $env:LOCALAPPDATA "IsshinAsshina\Server\IsshinAsshina-server.cer"
$publishDirectory = Join-Path $repositoryRoot "artifacts\inno-client"
$packageDirectory = Join-Path $repositoryRoot "artifacts\inno-package"
$resolvedOutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)

if (-not (Test-Path -LiteralPath $licenseFile -PathType Leaf)) {
    throw "Le fichier de licence Inno Setup est introuvable : $licenseFile"
}
if (-not (Test-Path -LiteralPath $certificate -PathType Leaf)) {
    throw "Le certificat public du serveur est introuvable : $certificate"
}
if (-not (Test-Path -LiteralPath $setupScript -PathType Leaf)) {
    throw "Le script Inno Setup est introuvable : $setupScript"
}

if ([string]::IsNullOrWhiteSpace($InnoCompiler)) {
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe")
    )
    $InnoCompiler = ($candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
        Select-Object -First 1)
}
if ([string]::IsNullOrWhiteSpace($InnoCompiler) -or
    -not (Test-Path -LiteralPath $InnoCompiler -PathType Leaf)) {
    throw "ISCC.exe est introuvable. Installez Inno Setup 6 ou indiquez son chemin avec -InnoCompiler."
}

New-Item -ItemType Directory -Force -Path $publishDirectory, $packageDirectory, $resolvedOutputDirectory |
    Out-Null
Get-ChildItem -LiteralPath $publishDirectory -Force -ErrorAction SilentlyContinue |
    Remove-Item -Recurse -Force
Get-ChildItem -LiteralPath $packageDirectory -Force -ErrorAction SilentlyContinue |
    Remove-Item -Recurse -Force

dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false -o $publishDirectory
if ($LASTEXITCODE -ne 0) {
    throw "La publication autonome du client a échoué."
}

$application = Join-Path $publishDirectory "IsshinAsshina.App.exe"
if (-not (Test-Path -LiteralPath $application -PathType Leaf)) {
    throw "L'exécutable client publié est introuvable : $application"
}

Copy-Item -LiteralPath (Join-Path $PSScriptRoot "Install-IsshinClient.ps1") `
    -Destination $packageDirectory
Copy-Item -LiteralPath $certificate -Destination (Join-Path $packageDirectory "IsshinAsshina-server.cer")
$certificateHash = (Get-FileHash -LiteralPath $certificate -Algorithm SHA256).Hash
@"
Installation Isshin Asshina

1. Installez Ollama sur ce poste.
2. Executez : ollama pull llama3.2:1b
3. Gardez Ollama demarre avant de lancer Isshin.

Certificate SHA-256: $certificateHash
"@ | Set-Content -LiteralPath (Join-Path $packageDirectory "Installation.txt") -Encoding UTF8

$compilerArguments = @(
    "/DMyAppVersion=$Version",
    "/DPublishDir=$publishDirectory",
    "/DPackageDir=$packageDirectory",
    "/DOutputDir=$resolvedOutputDirectory",
    $setupScript
)
& $InnoCompiler @compilerArguments
if ($LASTEXITCODE -ne 0) {
    throw "La compilation Inno Setup a échoué."
}

$setupFile = Join-Path $resolvedOutputDirectory "IsshinAsshina-Setup-v$Version.exe"
if (-not (Test-Path -LiteralPath $setupFile -PathType Leaf)) {
    throw "L'installateur Inno Setup attendu n'a pas été créé : $setupFile"
}

$hash = (Get-FileHash -LiteralPath $setupFile -Algorithm SHA256).Hash
"SHA256  $([IO.Path]::GetFileName($setupFile))  $hash" |
    Set-Content -LiteralPath "$setupFile.sha256" -Encoding ASCII
Write-Output "Installateur : $setupFile"
Write-Output "SHA-256 : $hash"
