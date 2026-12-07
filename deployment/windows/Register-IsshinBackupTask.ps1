param(
    [string]$ServerDataDirectory = (Join-Path $env:LOCALAPPDATA "IsshinAsshina\Server"),
    [string]$MariaDbBinDirectory = "C:\wamp64\bin\mariadb\mariadb11.5.2\bin",
    [ValidateRange(1, 3650)]
    [int]$RetentionDays = 30
)

$ErrorActionPreference = "Stop"
$sourceScript = Join-Path $PSScriptRoot "Backup-IsshinServer.ps1"
$installedScript = Join-Path $ServerDataDirectory "Backup-IsshinServer.ps1"
if (-not (Test-Path -LiteralPath $sourceScript -PathType Leaf)) {
    throw "Script de sauvegarde introuvable : $sourceScript"
}
New-Item -ItemType Directory -Force -Path $ServerDataDirectory | Out-Null
Copy-Item -LiteralPath $sourceScript -Destination $installedScript -Force

$powershell = Join-Path $PSHOME "powershell.exe"
$arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$installedScript`" " +
    "-ServerDataDirectory `"$ServerDataDirectory`" " +
    "-MariaDbBinDirectory `"$MariaDbBinDirectory`" " +
    "-RetentionDays $RetentionDays"
$action = New-ScheduledTaskAction -Execute $powershell -Argument $arguments
$logonTrigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME
$dailyTrigger = New-ScheduledTaskTrigger -Daily -At 3:00AM
$principal = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable `
    -MultipleInstances IgnoreNew `
    -RestartCount 3 `
    -RestartInterval (New-TimeSpan -Minutes 10) `
    -ExecutionTimeLimit ([TimeSpan]::FromHours(2))

Register-ScheduledTask -TaskName "IsshinAsshina Database Backup" `
    -Action $action `
    -Trigger @($logonTrigger, $dailyTrigger) `
    -Principal $principal `
    -Settings $settings `
    -Description "Sauvegarde MariaDB et des clés DPAPI Isshin, conservée $RetentionDays jours." `
    -Force | Out-Null

$task = Get-ScheduledTask -TaskName "IsshinAsshina Database Backup"
if ($task.Triggers.Count -lt 2 -or $task.Principal.UserId -ne $env:USERNAME) {
    throw "La tâche de sauvegarde n'est pas configurée sous le compte DPAPI attendu."
}
Write-Output "Sauvegarde planifiee au logon et chaque jour a 03:00 : $installedScript"
