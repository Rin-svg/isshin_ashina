$ErrorActionPreference = 'Stop'

function Get-CryptographicRandomBytes([int]$Length) {
    $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
    $bytes = New-Object byte[] $Length
    try {
        $generator.GetBytes($bytes)
        return ,$bytes
    } finally {
        $generator.Dispose()
    }
}

function Get-Sha256Hash([byte[]]$Bytes) {
    $algorithm = [Security.Cryptography.SHA256]::Create()
    try {
        return ,$algorithm.ComputeHash($Bytes)
    } finally {
        $algorithm.Dispose()
    }
}

if (-not [Environment]::UserInteractive) {
    throw 'Lancez ce script dans une session PowerShell interactive du compte Windows qui exécute IsshinAsshina.Server.'
}

$serverDirectory = Join-Path $env:LOCALAPPDATA 'IsshinAsshina\Server'
if (-not (Test-Path -LiteralPath $serverDirectory -PathType Container)) {
    throw "Le dossier du serveur est introuvable : $serverDirectory"
}

Write-Host 'Fournisseur SMTP :'
Write-Host '  1. Gmail avec OAuth2 (smtp.gmail.com:587)'
Write-Host '  2. Outlook / Microsoft 365 (smtp-mail.outlook.com:587)'
Write-Host '  3. Autre fournisseur'
$provider = Read-Host 'Choisissez 1, 2 ou 3'

switch ($provider) {
    '1' {
        $hostName = 'smtp.gmail.com'
        $port = 587
    }
    '2' {
        $hostName = 'smtp-mail.outlook.com'
        $port = 587
    }
    '3' {
        $hostName = Read-Host 'Hôte SMTP'
        $portText = Read-Host 'Port SMTP (587 par défaut, 465 pour TLS implicite)'
        if ([string]::IsNullOrWhiteSpace($portText)) {
            $port = 587
        } elseif (-not [int]::TryParse($portText, [ref]$port) -or $port -lt 1 -or $port -gt 65535) {
            throw 'Le port SMTP doit être compris entre 1 et 65535.'
        }
    }
    default {
        throw 'Choix de fournisseur invalide.'
    }
}

$senderAddress = (Read-Host 'Adresse expéditeur').Trim()
if ([string]::IsNullOrWhiteSpace($senderAddress) -or $senderAddress -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$') {
    throw 'Saisissez une adresse expéditeur valide.'
}

$username = $senderAddress
$authenticationMode = 'password'
$password = ''
$oauthClientId = ''
$oauthClientSecret = ''
$oauthRefreshToken = ''
$settingsJson = $null
$settingsBytes = $null
$protectedBytes = $null
$temporaryPath = Join-Path $serverDirectory ("smtp-settings.{0}.tmp" -f [Guid]::NewGuid().ToString('N'))
$settingsPath = Join-Path $serverDirectory 'smtp-settings.bin'
$clientSecret = $null
$clientSecretPointer = [IntPtr]::Zero
$clientSecretText = $null
$pkceVerifier = $null
$listener = $null
try {
    if ($provider -eq '1') {
        $authenticationMode = 'google-oauth2'
        Write-Host 'Avant de continuer, créez un ID client OAuth dans Google Cloud Console :'
        Write-Host 'API et services > Identifiants > Créer des identifiants > ID client OAuth > Application de bureau.'
        Write-Host 'Le navigateur Google ne s’ouvrira qu’après la saisie de l’ID client et de son secret ci-dessous.'
        $oauthClientId = (Read-Host 'ID client OAuth Google se terminant par .apps.googleusercontent.com').Trim()
        if ($oauthClientId -notmatch '\.apps\.googleusercontent\.com$') {
            throw 'Saisissez l’ID client OAuth Google de type Application de bureau.'
        }
        $clientSecret = Read-Host 'Secret client OAuth Google' -AsSecureString
        if ($clientSecret.Length -eq 0) {
            throw 'Le secret client OAuth ne peut pas être vide.'
        }
        $clientSecretPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($clientSecret)
        $clientSecretText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($clientSecretPointer)

        $redirectUri = 'http://127.0.0.1:53682/'
        $listener = [Net.HttpListener]::new()
        $listener.Prefixes.Add($redirectUri)
        $listener.Start()

        $verifierBytes = Get-CryptographicRandomBytes 64
        $pkceVerifier = [Convert]::ToBase64String($verifierBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
        [Array]::Clear($verifierBytes, 0, $verifierBytes.Length)
        $challengeInput = [Text.Encoding]::ASCII.GetBytes($pkceVerifier)
        $challengeBytes = Get-Sha256Hash $challengeInput
        [Array]::Clear($challengeInput, 0, $challengeInput.Length)
        $pkceChallenge = [Convert]::ToBase64String($challengeBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
        [Array]::Clear($challengeBytes, 0, $challengeBytes.Length)
        $stateBytes = Get-CryptographicRandomBytes 32
        $state = [Convert]::ToBase64String($stateBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
        [Array]::Clear($stateBytes, 0, $stateBytes.Length)
        $query = @{
            client_id = $oauthClientId
            redirect_uri = $redirectUri
            response_type = 'code'
            scope = 'https://mail.google.com/'
            access_type = 'offline'
            prompt = 'consent'
            login_hint = $senderAddress
            state = $state
            code_challenge = $pkceChallenge
            code_challenge_method = 'S256'
        }.GetEnumerator() | ForEach-Object {
            '{0}={1}' -f [Uri]::EscapeDataString($_.Key), [Uri]::EscapeDataString([string]$_.Value)
        }
        $authorizationUri = 'https://accounts.google.com/o/oauth2/v2/auth?' + ($query -join '&')
        Write-Host 'Ouverture de la page de consentement Google...'
        try {
            Start-Process -FilePath $authorizationUri -ErrorAction Stop
        } catch {
            Write-Warning 'Windows n’a pas pu ouvrir le navigateur automatiquement. Copiez cette URL dans votre navigateur :'
            Write-Host $authorizationUri
            [void](Read-Host 'Après avoir ouvert Google et terminé l’autorisation, revenez ici')
        }
        $contextTask = $listener.GetContextAsync()
        if (-not $contextTask.Wait([TimeSpan]::FromMinutes(5))) {
            throw 'Autorisation Google expirée après cinq minutes.'
        }
        $callback = $contextTask.GetAwaiter().GetResult()
        try {
            if ($callback.Request.QueryString['state'] -ne $state) {
                throw 'État OAuth invalide; autorisation refusée.'
            }
            if (-not [string]::IsNullOrWhiteSpace($callback.Request.QueryString['error'])) {
                throw "Google a refusé l’autorisation OAuth : $($callback.Request.QueryString['error'])."
            }
            $authorizationCode = $callback.Request.QueryString['code']
            if ([string]::IsNullOrWhiteSpace($authorizationCode)) {
                throw 'Google n’a pas retourné de code d’autorisation.'
            }

            $responseHtml = '<!doctype html><meta charset="utf-8"><title>Isshin Asshina</title><p>Autorisation reçue. Vous pouvez fermer cette fenêtre et revenir au terminal.</p>'
            $responseBytes = [Text.Encoding]::UTF8.GetBytes($responseHtml)
            $callback.Response.ContentType = 'text/html; charset=utf-8'
            $callback.Response.ContentLength64 = $responseBytes.Length
            $callback.Response.OutputStream.Write($responseBytes, 0, $responseBytes.Length)

            $tokenResponse = Invoke-RestMethod -Method Post `
                -Uri 'https://oauth2.googleapis.com/token' `
                -ContentType 'application/x-www-form-urlencoded' `
                -Body @{
                    client_id = $oauthClientId
                    client_secret = $clientSecretText
                    code = $authorizationCode
                    code_verifier = $pkceVerifier
                    grant_type = 'authorization_code'
                    redirect_uri = $redirectUri
                }
            if ([string]::IsNullOrWhiteSpace([string]$tokenResponse.refresh_token)) {
                throw 'Google n’a pas fourni de jeton de renouvellement. Relancez le consentement OAuth.'
            }
            $oauthRefreshToken = [string]$tokenResponse.refresh_token
        } finally {
            if ($null -ne $callback) {
                $callback.Response.Close()
            }
        }
    } else {
        $username = (Read-Host "Identifiant SMTP (Entrée pour utiliser $senderAddress)").Trim()
        if ([string]::IsNullOrWhiteSpace($username)) {
            $username = $senderAddress
        }

        $securePassword = Read-Host 'Mot de passe SMTP' -AsSecureString
        if ($securePassword.Length -eq 0) {
            throw 'Le mot de passe SMTP ne peut pas être vide.'
        }
        $passwordPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
        try {
            $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($passwordPointer)
        } finally {
            [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($passwordPointer)
            $securePassword.Dispose()
        }
    }

    $settingsJson = [ordered]@{
        Host = $hostName
        Port = $port
        Sender = $senderAddress
        SenderName = 'Isshin Asshina'
        Username = $username
        Password = $password
        AuthenticationMode = $authenticationMode
        OAuthClientId = $oauthClientId
        OAuthClientSecret = $clientSecretText
        OAuthRefreshToken = $oauthRefreshToken
    } | ConvertTo-Json -Compress

    Add-Type -AssemblyName System.Security
    $entropy = [Text.Encoding]::UTF8.GetBytes('IsshinAsshina.SmtpSettings.v1')
    $settingsBytes = [Text.Encoding]::UTF8.GetBytes($settingsJson)
    $protectedBytes = [Security.Cryptography.ProtectedData]::Protect(
        $settingsBytes,
        $entropy,
        [Security.Cryptography.DataProtectionScope]::CurrentUser)
    [IO.File]::WriteAllBytes($temporaryPath, $protectedBytes)
    Move-Item -LiteralPath $temporaryPath -Destination $settingsPath -Force
    Write-Host "Configuration SMTP chiffrée enregistrée pour ce compte Windows : $settingsPath"
    if ($authenticationMode -eq 'google-oauth2') {
        Write-Host 'OAuth2 Google est configuré. Le serveur échangera un jeton temporaire à chaque envoi.'
    }
    Write-Host 'Aucun courriel de test n’a été envoyé.'
} finally {
    if ($null -ne $listener) {
        if ($listener.IsListening) {
            $listener.Stop()
        }
        $listener.Close()
    }
    if ($clientSecretPointer -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($clientSecretPointer)
    }
    if ($null -ne $clientSecret) {
        $clientSecret.Dispose()
    }
    if ($null -ne $settingsBytes) {
        [Array]::Clear($settingsBytes, 0, $settingsBytes.Length)
    }
    if ($null -ne $protectedBytes) {
        [Array]::Clear($protectedBytes, 0, $protectedBytes.Length)
    }
    $password = $null
    $clientSecretText = $null
    $oauthClientSecret = $null
    $oauthRefreshToken = $null
    $pkceVerifier = $null
    $settingsJson = $null
    if (Test-Path -LiteralPath $temporaryPath) {
        Remove-Item -LiteralPath $temporaryPath -Force
    }
}
