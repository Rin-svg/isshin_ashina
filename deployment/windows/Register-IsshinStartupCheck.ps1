$ErrorActionPreference = "Stop"
$sourceScript = Join-Path $PSScriptRoot "Test-IsshinStartup.ps1"
$serverDirectory = Join-Path $env:LOCALAPPDATA "IsshinAsshina\Server"
$installedScript = Join-Path $serverDirectory "Test-IsshinStartup.ps1"
if (-not (Test-Path -LiteralPath $sourceScript -PathType Leaf)) {
    throw "Startup verification script is missing."
}
New-Item -ItemType Directory -Force -Path $serverDirectory | Out-Null
Copy-Item -LiteralPath $sourceScript -Destination $installedScript -Force

$powershell = Join-Path $PSHOME "powershell.exe"
$arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$installedScript`""
$action = New-ScheduledTaskAction -Execute $powershell -Argument $arguments
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME
$principal = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable `
    -MultipleInstances IgnoreNew `
    -ExecutionTimeLimit ([TimeSpan]::FromMinutes(10))

Register-ScheduledTask -TaskName "IsshinAsshina Startup Check" `
    -Action $action `
    -Trigger $trigger `
    -Principal $principal `
    -Settings $settings `
    -Description "Verifie l'API Isshin et sa connexion MariaDB a chaque ouverture de session." `
    -Force | Out-Null
Write-Output "Startup verification registered for the current Windows user."
