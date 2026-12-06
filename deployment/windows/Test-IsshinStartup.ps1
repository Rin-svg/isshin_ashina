param(
    [string]$ApiUrl = "https://localhost:5080/",
    [string]$LogPath = (Join-Path $env:LOCALAPPDATA "IsshinAsshina\Server\startup-verification.log"),
    [ValidateRange(1, 120)]
    [int]$Attempts = 60,
    [ValidateRange(1, 60)]
    [int]$DelaySeconds = 5
)

$ErrorActionPreference = "Stop"
$logDirectory = Split-Path -Parent $LogPath
New-Item -ItemType Directory -Force -Path $logDirectory | Out-Null
$lastError = $null

for ($attempt = 1; $attempt -le $Attempts; $attempt++) {
    try {
        $health = Invoke-RestMethod -Uri ($ApiUrl.TrimEnd("/") + "/api/health") -TimeoutSec 5
        $setup = Invoke-RestMethod -Uri ($ApiUrl.TrimEnd("/") + "/api/setup/required") -TimeoutSec 5
        if ($health.status -ne "ok" -or $null -eq $setup) {
            throw "L'API ou la base n'a pas renvoye un etat valide."
        }

        $message = "{0:o} OK API HTTPS et connexion MariaDB verifiees au logon." -f [DateTime]::Now
        Add-Content -LiteralPath $LogPath -Value $message -Encoding UTF8
        Write-Output $message
        exit 0
    }
    catch {
        $lastError = $_.Exception.Message
        if ($attempt -lt $Attempts) {
            Start-Sleep -Seconds $DelaySeconds
        }
    }
}

$failure = "{0:o} ECHEC apres {1} tentatives : {2}" -f [DateTime]::Now, $Attempts, $lastError
Add-Content -LiteralPath $LogPath -Value $failure -Encoding UTF8
Write-Error $failure
exit 1
