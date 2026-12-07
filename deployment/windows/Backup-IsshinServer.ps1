param(
    [string]$ServerDataDirectory = (Join-Path $env:LOCALAPPDATA "IsshinAsshina\Server"),
    [string]$BackupDirectory = (Join-Path $env:LOCALAPPDATA "IsshinAsshina\Backups"),
    [string]$MariaDbBinDirectory = "C:\wamp64\bin\mariadb\mariadb11.5.2\bin",
    [ValidateRange(1, 3650)]
    [int]$RetentionDays = 30
)

$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Security

$connectionFile = Join-Path $ServerDataDirectory "database-connection.bin"
$dumpExecutable = Join-Path $MariaDbBinDirectory "mariadb-dump.exe"
$secretEntropy = [Text.Encoding]::UTF8.GetBytes("IsshinAsshina.Server.DatabaseConnection.v1")
$protectedConnection = [IO.File]::ReadAllBytes($connectionFile)

try {
    $connectionString = [Text.Encoding]::UTF8.GetString(
        [Security.Cryptography.ProtectedData]::Unprotect(
            $protectedConnection,
            $secretEntropy,
            [Security.Cryptography.DataProtectionScope]::CurrentUser))
}
finally {
    [Array]::Clear($protectedConnection, 0, $protectedConnection.Length)
}

$properties = @{}
foreach ($part in $connectionString.Split(";")) {
    $separator = $part.IndexOf("=")
    if ($separator -gt 0) {
        $properties[$part.Substring(0, $separator).Trim()] = $part.Substring($separator + 1)
    }
}

$database = $properties["Database"]
$user = $properties["User ID"]
$password = $properties["Password"]
$hostName = $properties["Server"]
$port = $properties["Port"]
if ($database -ne "isshin_asshina" -or $hostName -notin @("127.0.0.1", "localhost") -or
    [string]::IsNullOrWhiteSpace($user) -or [string]::IsNullOrWhiteSpace($password) -or
    [string]::IsNullOrWhiteSpace($port)) {
    throw "La configuration DPAPI ne designe pas la base Isshin locale attendue."
}
if (-not (Test-Path -LiteralPath $dumpExecutable)) {
    throw "mariadb-dump.exe introuvable : $dumpExecutable"
}

New-Item -ItemType Directory -Force -Path $BackupDirectory | Out-Null
$backupRoot = (Resolve-Path -LiteralPath $BackupDirectory).Path
$snapshotName = Get-Date -Format "yyyyMMdd_HHmmss"
$snapshotDirectory = Join-Path $backupRoot $snapshotName
New-Item -ItemType Directory -Path $snapshotDirectory | Out-Null
$keyDirectory = Join-Path $snapshotDirectory "keys"
New-Item -ItemType Directory -Path $keyDirectory | Out-Null

$requiredKeys = @(
    "passenger-data-key.bin",
    "audit-integrity-key.bin",
    "ticket-signing-key.bin"
)
foreach ($keyName in $requiredKeys) {
    $sourceKey = Join-Path $ServerDataDirectory $keyName
    if (-not (Test-Path -LiteralPath $sourceKey -PathType Leaf)) {
        if ($keyName -ne "ticket-signing-key.bin") {
            throw "Cle DPAPI manquante : $keyName"
        }

        $keyBytes = New-Object byte[] 32
        $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
        $generator.GetBytes($keyBytes)
        $generator.Dispose()
        $ticketEntropy = [Text.Encoding]::UTF8.GetBytes("IsshinAsshina.TicketSigningKey.v1")
        $protectedKey = [Security.Cryptography.ProtectedData]::Protect(
            $keyBytes,
            $ticketEntropy,
            [Security.Cryptography.DataProtectionScope]::CurrentUser)
        try {
            [IO.File]::WriteAllBytes($sourceKey, $protectedKey)
        }
        finally {
            [Array]::Clear($keyBytes, 0, $keyBytes.Length)
            [Array]::Clear($protectedKey, 0, $protectedKey.Length)
        }
    }
    Copy-Item -LiteralPath $sourceKey -Destination (Join-Path $keyDirectory $keyName)
}

$sqlFile = Join-Path $snapshotDirectory "database.sql"
$previousPassword = $env:MYSQL_PWD
$env:MYSQL_PWD = $password
try {
    $arguments = @(
        "--no-defaults",
        "--host=127.0.0.1",
        "--port=$port",
        "--user=$user",
        "--single-transaction",
        "--skip-lock-tables",
        "--no-tablespaces",
        "--hex-blob",
        "--result-file=$sqlFile",
        $database
    )
    $process = Start-Process -FilePath $dumpExecutable -ArgumentList $arguments `
        -NoNewWindow -Wait -PassThru `
        -RedirectStandardOutput (Join-Path $snapshotDirectory "dump.stdout.log") `
        -RedirectStandardError (Join-Path $snapshotDirectory "dump.stderr.log")
    if ($process.ExitCode -ne 0) {
        $errorLog = Get-Content -LiteralPath (Join-Path $snapshotDirectory "dump.stderr.log") -Raw
        throw "mariadb-dump a echoue (code $($process.ExitCode)) : $errorLog"
    }
}
finally {
    if ($null -eq $previousPassword) {
        Remove-Item Env:\MYSQL_PWD -ErrorAction SilentlyContinue
    }
    else {
        $env:MYSQL_PWD = $previousPassword
    }
    $password = $null
    $connectionString = $null
    $properties.Clear()
}

if (-not (Test-Path -LiteralPath $sqlFile -PathType Leaf) -or (Get-Item $sqlFile).Length -eq 0) {
    throw "La sauvegarde SQL est vide."
}

Remove-Item -LiteralPath (Join-Path $snapshotDirectory "dump.stdout.log") -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $snapshotDirectory "dump.stderr.log") -ErrorAction SilentlyContinue
$manifestFiles = @(
    Get-ChildItem -LiteralPath $snapshotDirectory -File
    Get-ChildItem -LiteralPath $keyDirectory -File
)
$manifest = [ordered]@{
    CreatedUtc = [DateTime]::UtcNow.ToString("o")
    Database = $database
    Files = @(
        foreach ($file in $manifestFiles) {
            [ordered]@{
                Path = $file.FullName.Substring($snapshotDirectory.Length).TrimStart("\")
                Sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
            }
        }
    )
}
$manifest | ConvertTo-Json -Depth 4 |
    Set-Content -LiteralPath (Join-Path $snapshotDirectory "manifest.json") -Encoding UTF8

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$acl = Get-Acl -LiteralPath $snapshotDirectory
$acl.SetAccessRuleProtection($true, $false)
$rules = @(
    New-Object Security.AccessControl.FileSystemAccessRule(
        $identity.User,
        [Security.AccessControl.FileSystemRights]::FullControl,
        [Security.AccessControl.InheritanceFlags]"ContainerInherit, ObjectInherit",
        [Security.AccessControl.PropagationFlags]::None,
        [Security.AccessControl.AccessControlType]::Allow)
    New-Object Security.AccessControl.FileSystemAccessRule(
        [Security.Principal.SecurityIdentifier]::new("S-1-5-18"),
        [Security.AccessControl.FileSystemRights]::FullControl,
        [Security.AccessControl.InheritanceFlags]"ContainerInherit, ObjectInherit",
        [Security.AccessControl.PropagationFlags]::None,
        [Security.AccessControl.AccessControlType]::Allow)
    New-Object Security.AccessControl.FileSystemAccessRule(
        [Security.Principal.SecurityIdentifier]::new("S-1-5-32-544"),
        [Security.AccessControl.FileSystemRights]::FullControl,
        [Security.AccessControl.InheritanceFlags]"ContainerInherit, ObjectInherit",
        [Security.AccessControl.PropagationFlags]::None,
        [Security.AccessControl.AccessControlType]::Allow)
)
foreach ($rule in $rules) {
    $acl.AddAccessRule($rule)
}
Set-Acl -LiteralPath $snapshotDirectory -AclObject $acl

$cutoff = (Get-Date).AddDays(-$RetentionDays)
Get-ChildItem -LiteralPath $backupRoot -Directory |
    Where-Object { $_.Name -match "^\d{8}_\d{6}$" -and $_.LastWriteTime -lt $cutoff } |
    ForEach-Object {
        $candidate = (Resolve-Path -LiteralPath $_.FullName).Path
        if ($candidate.StartsWith($backupRoot, [StringComparison]::OrdinalIgnoreCase)) {
            Remove-Item -LiteralPath $candidate -Recurse -Force
        }
    }

Write-Output "Sauvegarde creee : $snapshotDirectory"
