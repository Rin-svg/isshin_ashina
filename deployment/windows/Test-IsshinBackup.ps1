param(
    [Parameter(Mandatory = $true)]
    [string]$BackupPath,
    [string]$ServerDataDirectory = (Join-Path $env:LOCALAPPDATA "IsshinAsshina\Server"),
    [string]$MariaDbBinDirectory = "C:\wamp64\bin\mariadb\mariadb11.5.2\bin",
    [string]$ServerExecutable = (Join-Path $PSScriptRoot "..\..\src\IsshinAsshina.Server\bin\Release\net10.0\IsshinAsshina.Server.exe")
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Security

$snapshotDirectory = (Resolve-Path -LiteralPath $BackupPath).Path
$manifestPath = Join-Path $snapshotDirectory "manifest.json"
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
if ($manifest.Database -ne "isshin_asshina" -or $manifest.Files.Count -lt 4) {
    throw "Le manifeste ne decrit pas une sauvegarde Isshin complete."
}
foreach ($entry in $manifest.Files) {
    $path = Join-Path $snapshotDirectory $entry.Path
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Fichier de sauvegarde manquant : $($entry.Path)"
    }
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
    if ($hash -ne $entry.Sha256) {
        throw "Le controle SHA-256 a echoue : $($entry.Path)"
    }
}

$mysqlExecutable = Join-Path $MariaDbBinDirectory "mysql.exe"
$sqlFile = Join-Path $snapshotDirectory "database.sql"
if (-not (Test-Path -LiteralPath $mysqlExecutable) -or -not (Test-Path -LiteralPath $ServerExecutable)) {
    throw "mysql.exe ou IsshinAsshina.Server.exe est introuvable."
}

$databaseName = "isshin_restore_test_" + [Guid]::NewGuid().ToString("N").Substring(0, 12)
$userName = "isshin_restore_" + [Guid]::NewGuid().ToString("N").Substring(0, 12)
$randomBytes = New-Object byte[] 24
$randomGenerator = [Security.Cryptography.RandomNumberGenerator]::Create()
$randomGenerator.GetBytes($randomBytes)
$randomPassword = [BitConverter]::ToString($randomBytes).Replace("-", "")
[Array]::Clear($randomBytes, 0, $randomBytes.Length)
$randomGenerator.Dispose()
$testDirectory = Join-Path $env:TEMP ("IsshinRestore-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $testDirectory | Out-Null
foreach ($keyName in @("passenger-data-key.bin", "audit-integrity-key.bin", "ticket-signing-key.bin")) {
    Copy-Item -LiteralPath (Join-Path $snapshotDirectory "keys\$keyName") `
        -Destination (Join-Path $testDirectory $keyName)
}

function Invoke-MySqlRootSql([string]$Sql) {
    $startInfo = New-Object Diagnostics.ProcessStartInfo
    $startInfo.FileName = $mysqlExecutable
    $startInfo.Arguments = "--no-defaults --host=127.0.0.1 --port=3307 --user=root --batch --skip-column-names"
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardInput = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $process = New-Object Diagnostics.Process
    $process.StartInfo = $startInfo
    if (-not $process.Start()) {
        throw "mysql.exe n'a pas démarré."
    }
    $stdoutTask = $process.StandardOutput.ReadToEndAsync()
    $stderrTask = $process.StandardError.ReadToEndAsync()
    $process.StandardInput.WriteLine($Sql)
    $process.StandardInput.Close()
    $process.WaitForExit()
    $stdout = $stdoutTask.GetAwaiter().GetResult()
    $stderr = $stderrTask.GetAwaiter().GetResult()
    if ($process.ExitCode -ne 0) {
        throw "La commande de preparation MySQL a echoue : $stderr"
    }
    return $stdout
}

function Invoke-MySqlFile([string]$Database, [string]$InputFile) {
    $startInfo = New-Object Diagnostics.ProcessStartInfo
    $startInfo.FileName = $mysqlExecutable
    $startInfo.Arguments = "--no-defaults --host=127.0.0.1 --port=3307 --user=$userName --default-character-set=utf8mb4 --database=$Database"
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardInput = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.EnvironmentVariables["MYSQL_PWD"] = $randomPassword
    $process = New-Object Diagnostics.Process
    $process.StartInfo = $startInfo
    if (-not $process.Start()) {
        throw "mysql.exe n'a pas démarré."
    }
    $stdoutTask = $process.StandardOutput.ReadToEndAsync()
    $stderrTask = $process.StandardError.ReadToEndAsync()
    $fileStream = [IO.File]::OpenRead($InputFile)
    $inputError = $null
    try {
        $fileStream.CopyTo($process.StandardInput.BaseStream)
    }
    catch {
        $inputError = $_.Exception.Message
    }
    finally {
        $fileStream.Dispose()
        $process.StandardInput.Close()
    }
    $process.WaitForExit()
    $stderr = $stderrTask.GetAwaiter().GetResult()
    $stdoutTask.GetAwaiter().GetResult() | Out-Null
    if ($process.ExitCode -ne 0) {
        throw "La restauration du dump SQL a echoue : $stderr"
    }
    if ($inputError) {
        throw "L'envoi du dump SQL au processus mysql a echoue : $inputError"
    }
}

$databaseCreated = $false
$userCreated = $false
$serverProcess = $null
$serverErrorLog = Join-Path $testDirectory "restore-server-error.log"
try {
    Invoke-MySqlRootSql "CREATE DATABASE ``$databaseName`` CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci;"
    $databaseCreated = $true
    Invoke-MySqlRootSql "CREATE USER '$userName'@'localhost' IDENTIFIED BY '$randomPassword';" | Out-Null
    $userCreated = $true
    Invoke-MySqlRootSql "GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, DROP, INDEX, REFERENCES, LOCK TABLES ON ``$databaseName``.* TO '$userName'@'localhost';" | Out-Null
    Invoke-MySqlFile $databaseName $sqlFile

    $tableCount = [int](Invoke-MySqlRootSql "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema='$databaseName';").Trim()
    if ($tableCount -lt 7) {
        throw "La restauration ne contient que $tableCount tables."
    }

    $connectionFile = Join-Path $ServerDataDirectory "database-connection.bin"
    $protectedConnection = [IO.File]::ReadAllBytes($connectionFile)
    $entropy = [Text.Encoding]::UTF8.GetBytes("IsshinAsshina.Server.DatabaseConnection.v1")
    try {
        $originalConnection = [Text.Encoding]::UTF8.GetString(
            [Security.Cryptography.ProtectedData]::Unprotect(
                $protectedConnection,
                $entropy,
                [Security.Cryptography.DataProtectionScope]::CurrentUser))
    }
    finally {
        [Array]::Clear($protectedConnection, 0, $protectedConnection.Length)
    }
    $testConnection = [regex]::Replace($originalConnection, "Database=isshin_asshina", "Database=$databaseName")
    $testConnection = [regex]::Replace($testConnection, "User ID=isshin_api", "User ID=$userName")
    $testConnection = [regex]::Replace($testConnection, "Password=[^;]*", "Password=$randomPassword")
    if ($testConnection -eq $originalConnection) {
        throw "Impossible de preparer la connexion au schema restaure."
    }

    $startInfo = New-Object Diagnostics.ProcessStartInfo
    $startInfo.FileName = $ServerExecutable
    $startInfo.WorkingDirectory = Split-Path -Parent $ServerExecutable
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.EnvironmentVariables["ISSHIN_DB_CONNECTION"] = $testConnection
    $startInfo.EnvironmentVariables["ISSHIN_DATA_DIRECTORY"] = $testDirectory
    $startInfo.EnvironmentVariables["ISSHIN_API_LISTEN_URL"] = "https://127.0.0.1:5081"
    $startInfo.EnvironmentVariables["ASPNETCORE_Kestrel__Certificates__Default__Subject"] = "IsshinAsshinaLAN"
    $startInfo.EnvironmentVariables["ASPNETCORE_Kestrel__Certificates__Default__Store"] = "My"
    $startInfo.EnvironmentVariables["ASPNETCORE_Kestrel__Certificates__Default__Location"] = "CurrentUser"
    $startInfo.EnvironmentVariables["ASPNETCORE_Kestrel__Certificates__Default__AllowInvalid"] = "true"
    $serverProcess = New-Object Diagnostics.Process
    $serverProcess.StartInfo = $startInfo
    $serverProcess.Start() | Out-Null

    $health = $null
    for ($attempt = 0; $attempt -lt 45; $attempt++) {
        if ($serverProcess.HasExited) {
            throw "Le serveur de test restaure s'est arrete prematurement."
        }
        $curl = Start-Process -FilePath "curl.exe" `
            -ArgumentList @("-sS", "--max-time", "2", "https://localhost:5081/api/health") `
            -NoNewWindow -Wait -PassThru `
            -RedirectStandardOutput (Join-Path $testDirectory "health.json") `
            -RedirectStandardError $serverErrorLog
        if ($curl.ExitCode -eq 0) {
            $health = Get-Content -LiteralPath (Join-Path $testDirectory "health.json") -Raw
            break
        }
        Start-Sleep -Seconds 2
    }
    if ($health -notmatch '"status"\s*:\s*"ok"') {
        throw "Le serveur n'a pas passe le test HTTPS sur la base restauree."
    }

    $setupInfo = Start-Process -FilePath "curl.exe" `
        -ArgumentList @("-sS", "--max-time", "5", "https://localhost:5081/api/setup/required") `
        -NoNewWindow -Wait -PassThru `
        -RedirectStandardOutput (Join-Path $testDirectory "setup.json") `
        -RedirectStandardError $serverErrorLog
    if ($setupInfo.ExitCode -ne 0) {
        throw "Le serveur restaure n'a pas pu interroger la base."
    }
}
finally {
    if ($serverProcess -and -not $serverProcess.HasExited) {
        $serverPid = $serverProcess.Id
        $serverProcess.Kill()
        $serverProcess.WaitForExit()
    }
    if ($serverProcess) {
        $serverProcess.Dispose()
    }
    if ($userCreated) {
        Invoke-MySqlRootSql "DROP USER IF EXISTS '$userName'@'localhost';" | Out-Null
    }
    if ($databaseCreated) {
        Invoke-MySqlRootSql "DROP DATABASE IF EXISTS ``$databaseName``;" | Out-Null
    }
    Remove-Item -LiteralPath $testDirectory -Recurse -Force -ErrorAction SilentlyContinue
    $randomPassword = $null
    $testConnection = $null
    $originalConnection = $null
}

Write-Output "Restauration verifiee : $tableCount tables, cles DPAPI chargees et API HTTPS operationnelle."
