param(
    [Parameter(Mandatory = $true)]
    [string]$ApiUrl,
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA "Programs\IsshinAsshina")
)

$ErrorActionPreference = "Stop"
$requiredModel = "llama3.2:1b"

$uri = $null
if (-not [Uri]::TryCreate($ApiUrl, [UriKind]::Absolute, [ref]$uri) -or $uri.Scheme -ne "https") {
    throw "L'URL de l'API doit etre une adresse HTTPS valide."
}

$ollamaModels = $null
try {
    $ollamaModels = Invoke-RestMethod `
        -Uri "http://127.0.0.1:11434/api/tags" `
        -TimeoutSec 3
}
catch {
    throw "Ollama doit etre installe et demarre sur ce poste avant Isshin. Installez Ollama, lancez-le, puis executez : ollama pull $requiredModel"
}
if (-not ($ollamaModels.models | Where-Object { $_.name -eq $requiredModel })) {
    throw "Le modele IA requis $requiredModel manque sur ce poste. Executez : ollama pull $requiredModel"
}

$certificatePath = Join-Path $PSScriptRoot "IsshinAsshina-server.cer"
$installationNotesPath = Join-Path $PSScriptRoot "Installation.txt"
$applicationPath = Join-Path $PSScriptRoot "IsshinAsshina.App.exe"
if (-not (Test-Path -LiteralPath $certificatePath -PathType Leaf) -or
    -not (Test-Path -LiteralPath $installationNotesPath -PathType Leaf) -or
    -not (Test-Path -LiteralPath $applicationPath -PathType Leaf)) {
    throw "L'installateur doit etre lance depuis le paquet complet IsshinAsshina-Client."
}

$expectedCertificateHash = $null
foreach ($line in Get-Content -LiteralPath $installationNotesPath) {
    if ($line -match "^Certificate SHA-256:\s*([A-Fa-f0-9]{64})\s*$") {
        $expectedCertificateHash = $Matches[1]
        break
    }
}
$actualCertificateHash = (Get-FileHash -LiteralPath $certificatePath -Algorithm SHA256).Hash
if ($actualCertificateHash -ne $expectedCertificateHash) {
    throw "Le certificat ne correspond pas au hash SHA-256 du manifeste d'installation."
}

New-Item -ItemType Directory -Force -Path $InstallDirectory | Out-Null
$sourceDirectory = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd([IO.Path]::DirectorySeparatorChar)
$targetDirectory = [IO.Path]::GetFullPath($InstallDirectory).TrimEnd([IO.Path]::DirectorySeparatorChar)
if (-not [string]::Equals($sourceDirectory, $targetDirectory, [StringComparison]::OrdinalIgnoreCase)) {
    Copy-Item -Path (Join-Path $PSScriptRoot "*") -Destination $InstallDirectory -Recurse -Force
}

$certificate = [Security.Cryptography.X509Certificates.X509Certificate2]::new($certificatePath)
& certutil.exe -user -addstore Root $certificatePath | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "Windows n'a pas pu ajouter le certificat au magasin de confiance de cet utilisateur."
}
$trustedCertificate = Get-ChildItem Cert:\CurrentUser\Root |
    Where-Object { $_.Thumbprint -eq $certificate.Thumbprint }
if (-not $trustedCertificate) {
    throw "Le certificat Isshin n'est pas present dans le magasin de confiance apres son installation."
}

[Environment]::SetEnvironmentVariable("ISSHIN_API_URL", $ApiUrl, [EnvironmentVariableTarget]::User)

$launcher = @'
$ErrorActionPreference = "Stop"
$apiUrl = [Environment]::GetEnvironmentVariable("ISSHIN_API_URL", [EnvironmentVariableTarget]::User)
if ([string]::IsNullOrWhiteSpace($apiUrl)) {
    throw "Configurez la variable utilisateur ISSHIN_API_URL avant de lancer Isshin."
}
$env:ISSHIN_API_URL = $apiUrl
$application = Join-Path $PSScriptRoot "IsshinAsshina.App.exe"
Start-Process -FilePath $application -WorkingDirectory $PSScriptRoot
'@
$launcherPath = Join-Path $InstallDirectory "Start-IsshinClient.ps1"
Set-Content -LiteralPath $launcherPath -Value $launcher -Encoding UTF8

$shortcutDirectory = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
$shortcutPath = Join-Path $shortcutDirectory "Isshin Asshina.lnk"
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = Join-Path $PSHOME "powershell.exe"
$shortcut.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$launcherPath`""
$shortcut.WorkingDirectory = $InstallDirectory
$shortcut.IconLocation = "$applicationPath,0"
$shortcut.Save()

Write-Output "Application installee pour cet utilisateur : $InstallDirectory"
Write-Output "API : $ApiUrl"
Write-Output "Raccourci : $shortcutPath"
