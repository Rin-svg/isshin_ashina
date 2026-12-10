# Installation et sauvegarde

## Prérequis

- Windows 10 ou 11 en x64.
- SDK .NET 10 pour compiler depuis les sources.
- Git pour récupérer le dépôt.
- WampServer avec le service MariaDB démarré sur le poste qui héberge le serveur Isshin.
- Ollama installé et le modèle `llama3.2:1b` présent sur chaque poste client, ainsi que sur le poste serveur pour produire les rapports quotidiens.

## Préparer le serveur central

L'interface WPF ne se connecte jamais directement à MariaDB. Le projet `IsshinAsshina.Server` héberge l'API, les règles métier et les clés DPAPI ; seuls les postes du réseau local communiquent avec cette API. Ne partagez pas le port MariaDB avec les postes clients.

Dans phpMyAdmin, créer une base `isshin_asshina` en `utf8mb4_general_ci` et un compte dédié limité à `localhost` avec les droits nécessaires sur cette base. Ne pas utiliser `root` dans l'application. Au premier démarrage, le serveur crée les tables et les données de démonstration ; aucun compte administrateur n'est précréé.

Exemple SQL à adapter dans phpMyAdmin ; utiliser un mot de passe unique généré pour ce compte :

```sql
CREATE DATABASE isshin_asshina CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci;
CREATE USER 'isshin_api'@'localhost' IDENTIFIED BY '<mot-de-passe-unique>';
GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, INDEX, REFERENCES
  ON isshin_asshina.* TO 'isshin_api'@'localhost';
```

Le port MariaDB de WAMP dépend de la configuration locale (souvent 3306 ou 3307) : le renseigner dans la chaîne ci-dessous. Dans une console PowerShell du compte Windows qui exécutera le serveur, configurer la connexion MariaDB, le certificat TLS et l'adresse réseau :

```powershell
$env:ISSHIN_DB_CONNECTION = "Server=127.0.0.1;Port=3306;Database=isshin_asshina;User ID=isshin_api;Password=<mot-de-passe>"
$env:ISSHIN_API_LISTEN_URL = "https://0.0.0.0:5080"
$env:ASPNETCORE_Kestrel__Certificates__Default__Path = "C:\ProgramData\IsshinAsshina\server.pfx"
$env:ASPNETCORE_Kestrel__Certificates__Default__Password = "<mot-de-passe-du-certificat>"
```

Le certificat TLS doit être approuvé par les postes clients. Autoriser le port TCP 5080 dans le pare-feu Windows uniquement depuis le sous-réseau local ; ne pas transférer ce port sur le routeur ni exposer l'API à Internet. L'API refuse une écoute HTTP non locale.

Exemple de règle entrante limitée au sous-réseau local (à exécuter en PowerShell administrateur) :

```powershell
New-NetFirewallRule -DisplayName "Isshin API LAN" -Direction Inbound -Protocol TCP -LocalPort 5080 -Action Allow -RemoteAddress LocalSubnet
```

Ne créez aucune règle entrante pour le port MariaDB.

## Démarrage automatique du serveur

Comme les clés de protection sont liées à DPAPI `CurrentUser`, le serveur doit démarrer sous le même compte Windows que celui qui les a créées. Une tâche planifiée à l'ouverture de session permet de relancer automatiquement l'API après connexion au compte ; évitez de l'exécuter sous un autre compte ou comme service système.

Publier une version du serveur dans un dossier versionné distinct du dossier contenant les données DPAPI :

```powershell
.\deployment\windows\Publish-IsshinServer.ps1
```

Le script affiche le chemin de `IsshinAsshina.Server.exe`. Dans le lanceur `Start-IsshinServer.ps1` du dossier `%LOCALAPPDATA%\IsshinAsshina\Server`, définir `$serverExecutable` sur ce chemin puis remplacer `dotnet run --project ...` par `Push-Location (Split-Path -Parent $serverExecutable); try { & $serverExecutable } finally { Pop-Location }`. Ne publiez jamais dans le dossier des clés et de la configuration ; le script refuse ce chemin.

Pour le lanceur local créé lors de la configuration, enregistrer la tâche dans PowerShell sous le compte serveur :

```powershell
$serverScript = Join-Path $env:LOCALAPPDATA "IsshinAsshina\Server\Start-IsshinServer.ps1"
$account = "$env:USERDOMAIN\$env:USERNAME"
$action = New-ScheduledTaskAction -Execute "powershell.exe" `
  -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$serverScript`""
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $account
$principal = New-ScheduledTaskPrincipal -UserId $account -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable `
  -MultipleInstances IgnoreNew -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1)
Register-ScheduledTask -TaskName "IsshinAsshina Server" -Action $action `
  -Trigger $trigger -Principal $principal -Settings $settings
```

Cette tâche démarre l'API après l'ouverture de session Windows, pas avant la connexion de l'utilisateur. Vérifier son état dans le Planificateur de tâches après un redémarrage.

Installer également le contrôle de démarrage, qui attend l'API, vérifie la connexion à MariaDB et consigne le résultat après chaque ouverture de session :

```powershell
.\deployment\windows\Register-IsshinStartupCheck.ps1
Get-Content "$env:LOCALAPPDATA\IsshinAsshina\Server\startup-verification.log"
```

## Sauvegardes automatiques et test de restauration

Depuis la racine du dépôt, sous le compte Windows du serveur, enregistrer la tâche quotidienne :

```powershell
.\deployment\windows\Register-IsshinBackupTask.ps1
```

Elle s'exécute à l'ouverture de session et chaque jour à 03:00. Elle sauvegarde la base MariaDB ainsi que les trois clés DPAPI dans `%LOCALAPPDATA%\IsshinAsshina\Backups\`, protège les fichiers par ACL pour le compte serveur et conserve 30 jours de sauvegardes. Copier régulièrement ces sauvegardes vers un support distinct ; une sauvegarde uniquement sur le PC serveur ne protège pas contre la panne de ce disque.

Effectuer une sauvegarde immédiate puis un test de restauration isolé :

```powershell
.\deployment\windows\Backup-IsshinServer.ps1
$backup = Get-ChildItem "$env:LOCALAPPDATA\IsshinAsshina\Backups" -Directory |
  Sort-Object Name -Descending | Select-Object -First 1
.\deployment\windows\Test-IsshinBackup.ps1 -BackupPath $backup.FullName
```

Le test contrôle les SHA-256, restaure dans une base MariaDB temporaire, charge les clés DPAPI copiées et vérifie que l'API HTTPS démarre dessus. La base et le compte temporaires sont supprimés à la fin.

## Installer Isshin sur chaque poste client

Le PC administrateur héberge la base MariaDB et l'API centrale. Il doit rester allumé, connecté au réseau local et exécuter la tâche **IsshinAsshina Server**. Les autres PC n'installent que l'application cliente et Ollama : ils ne reçoivent ni la base MariaDB, ni les clés DPAPI, ni la configuration SMTP du serveur.

La version v1.2.0 ajoute des commandes d'actualisation côté client et ne modifie pas le contrat de l'API. Le paquet serveur v1.2.0 peut être déployé indépendamment du client.

La release v1.2.0 fournit `IsshinAsshina-Server-v1.2.0.zip` pour le PC administrateur. Déployer l'archive dans un dossier de programme versionné distinct de `%LOCALAPPDATA%\IsshinAsshina\Server`, qui contient la configuration SMTP et les clés DPAPI. Conserver ces données et lancer le serveur sous le même compte Windows qui les a créées. Le serveur v1.2.0 nécessite le runtime .NET 10 sur le PC serveur.

### 1. Préparer le serveur sur le PC administrateur

Réserver une adresse DHCP stable au PC serveur ou créer un nom DNS local stable. Dans le routeur, faire cette réservation en utilisant l'adresse MAC de l'interface réseau effectivement utilisée par les clients. Autoriser TCP 5080 dans le pare-feu Windows depuis le réseau local uniquement; ne pas ouvrir MariaDB ni transférer ces ports vers Internet.

Transmettre aux utilisateurs l'adresse HTTPS du serveur, par exemple `https://<nom-dns-du-serveur>:5080/`. Elle ne doit pas contenir `localhost` sur un autre PC. Le nom d'hôte (ou l'adresse IP) doit correspondre à un nom DNS ou une adresse IP inscrits dans le certificat TLS que l'installateur distribuera. Pour consulter les identités inscrites dans le certificat du serveur :

```powershell
certutil.exe -dump "$env:LOCALAPPDATA\IsshinAsshina\Server\IsshinAsshina-server.cer"
```

Le nom doit aussi être résolu par les postes clients. Si le routeur ne fournit pas de résolution DNS pour le nom du serveur, configurer un enregistrement DNS local ou faire émettre un certificat contenant l'adresse stable réellement utilisée avant de créer et distribuer un nouvel installateur. Ne contournez pas l'erreur de certificat et ne demandez pas aux clients de choisir une adresse absente du certificat.

Depuis le PC serveur, confirmer que l'API est prête :

```powershell
Invoke-RestMethod "https://localhost:5080/api/health"
```

La réponse attendue contient `status = ok`.

### 2. Distribuer l'installateur

La version publiée est disponible dans la [release GitHub v1.2.0](https://github.com/Rin-svg/isshin_ashina/releases/tag/v1.2.0). Copier `IsshinAsshina-Setup-v1.2.0.exe` et son fichier `.sha256` sur chaque PC, par exemple via une clé USB ou un partage interne approuvé. Le paquet contient le certificat public, jamais la clé privée du serveur ni ses secrets.

Sur chaque PC, vérifier l'empreinte avant d'ouvrir l'installateur :

```powershell
$setup = Join-Path $env:USERPROFILE "Downloads\IsshinAsshina-Setup-v1.2.0.exe"
$expected = [regex]::Match((Get-Content "$setup.sha256" -Raw), "[A-Fa-f0-9]{64}").Value
$actual = (Get-FileHash $setup -Algorithm SHA256).Hash
if (-not $expected -or $actual -ne $expected) { throw "L'empreinte de l'installateur ne correspond pas." }
```

L'empreinte du fichier `.sha256` lui-même doit provenir d'une source de confiance, telle que la page de release GitHub ouverte en HTTPS.

### 3. Installer sous le compte Windows de chaque utilisateur

Répéter ces étapes sur chaque PC et pour chaque profil Windows qui utilisera l'application :

1. Connecter le PC au même réseau local que le serveur.
2. Installer Ollama sur ce PC, ouvrir une session sous le compte Windows de l'utilisateur, puis exécuter `ollama pull llama3.2:1b` et vérifier avec `ollama list`. Ollama doit être démarré sous ce compte lorsqu'il utilise Isshin.
3. Toujours sous le compte Windows de l'utilisateur, lancer `IsshinAsshina-Setup-v1.2.0.exe`. L'installation est par utilisateur : elle écrit dans `%LOCALAPPDATA%`, approuve le certificat dans le magasin **CurrentUser** et enregistre l'URL de l'API pour cet utilisateur. Elle ne demande pas les droits administrateur Windows.
4. Dans l'assistant, saisir l'adresse HTTPS communiquée par l'administrateur. Utiliser le nom DNS inscrit dans le certificat et résolu sur le réseau; ne pas saisir `https://localhost:5080/` sauf si le client tourne sur le PC serveur lui-même.
5. Après l'installation, vérifier depuis une fenêtre PowerShell du même compte que l'API est joignable et que le certificat est approuvé :

```powershell
$serverName = "nom-dns-du-serveur"
$apiUrl = "https://$($serverName):5080/"
Test-NetConnection -ComputerName $serverName -Port 5080
Invoke-RestMethod ($apiUrl.TrimEnd("/") + "/api/health")
```

La première commande doit indiquer `TcpTestSucceeded : True`; la seconde doit répondre `status = ok`. Lancer ensuite **Isshin Asshina** depuis le menu Démarrer et se connecter avec le compte Isshin fourni par l'administrateur.

Le compte Windows et le compte Isshin sont distincts. L'administrateur initialise le premier compte Isshin depuis le PC serveur via `https://localhost:5080/`, puis crée un compte Isshin individuel pour chaque utilisateur et lui attribue le rôle nécessaire. Ne partagez pas les identifiants de l'administrateur et ne communiquez pas aux utilisateurs le compte Windows de l'administrateur. Sur un PC partagé par plusieurs profils Windows, refaire l'installation depuis chaque profil; l'URL et l'approbation du certificat ne sont pas communes à tous les utilisateurs Windows.

Pour générer un nouvel installateur Windows x64 sur le PC administrateur, installer Inno Setup 6 puis exécuter :

```powershell
.\deployment\windows\Build-IsshinSetup.ps1
```

Le script publie le client en autonome, intègre uniquement le certificat public du serveur et crée `IsshinAsshina-Setup-v1.2.0.exe` ainsi que son empreinte SHA-256 dans `%USERPROFILE%\Downloads`. Inno Setup utilise `deployment\windows\License.txt` et demande l'URL HTTPS de l'API. Ollama et `llama3.2:1b` doivent être installés et actifs sur le PC client avant la fin de l'installation. Pour une autre version ou un autre dossier de sortie, utiliser `-Version` et `-OutputDirectory`; reconstruire l'installateur après un changement de certificat et distribuer ensemble l'exécutable et son nouveau fichier `.sha256`.

## Depuis les sources

À la racine du dépôt, exécuter dans PowerShell :

```powershell
dotnet restore
dotnet build .\IsshinAsshina.sln -c Release -warnaserror
dotnet test .\IsshinAsshina.sln -c Release
```

Démarrer l'API sur le poste WAMP, puis lancer l'application cliente. Les deux commandes s'exécutent dans des consoles séparées :

```powershell
dotnet run --project .\src\IsshinAsshina.Server
```

```powershell
$env:ISSHIN_API_URL = "https://<nom-ou-ip-du-serveur>:5080/"
dotnet run --project .\src\IsshinAsshina.App
```

Sur le poste serveur, `ISSHIN_API_URL` peut valoir `https://localhost:5080/`. Chaque client doit utiliser une URL dont le certificat TLS est approuvé par Windows. La création du premier administrateur est autorisée uniquement depuis le poste serveur, via `https://localhost:5080/` ; effectuez cette étape avant de connecter les clients du réseau. Choisissez un mot de passe d'au moins 12 caractères. Il n'existe aucun identifiant par défaut.

## Installation publiée

La version publiée est disponible dans la [release GitHub v1.2.0](https://github.com/Rin-svg/isshin_ashina/releases/tag/v1.2.0). Pour mettre à jour le serveur local, extraire `IsshinAsshina-Server-v1.2.0.zip` dans un nouveau dossier versionné, modifier le `$serverExecutable` du lanceur `%LOCALAPPDATA%\IsshinAsshina\Server\Start-IsshinServer.ps1` vers ce nouvel exécutable, puis redémarrer la tâche sous le même compte Windows :

```powershell
Stop-ScheduledTask -TaskName "IsshinAsshina Server"
Start-ScheduledTask -TaskName "IsshinAsshina Server"
Invoke-RestMethod "https://localhost:5080/api/health"
```

La réponse de santé doit contenir `status = ok`. Ne remplacez pas le dossier `%LOCALAPPDATA%\IsshinAsshina\Server` : il conserve la configuration SMTP et les clés DPAPI. Installer et lancer `IsshinAsshina.Server.exe` sur le poste WAMP, puis configurer `ISSHIN_API_URL` pour chaque poste client avant de lancer `IsshinAsshina.App.exe`.
Pour l'envoi des factures, définir la configuration SMTP décrite dans [`factures-courriel.md`](factures-courriel.md) dans l'environnement du compte Windows qui lance l'application.
Pour l'envoi automatique du rapport IA, lancer `.\deployment\windows\Configure-IsshinSmtp.ps1` dans une session PowerShell du même compte Windows que la tâche **IsshinAsshina Server**, puis redémarrer la tâche. Pour Gmail, créer dans Google Cloud Console un client OAuth de type **Application de bureau**, configurer l'écran de consentement et ajouter l'adresse expéditeur comme utilisateur test si demandé; le script ouvre le navigateur pour recueillir le consentement OAuth2 et chiffre les jetons avec DPAPI `CurrentUser`. Pour Outlook ou un autre SMTP, le script demande les identifiants dans des invites, sans afficher le mot de passe. Il n'envoie pas de courriel de test. Pour les autres installations, les variables `ISSHIN_SMTP_*` restent prises en charge côté serveur.

La base MariaDB est centrale. Sauvegarder la base ainsi que le dossier configuré par `ISSHIN_DATA_DIRECTORY` (par défaut `%ProgramData%\IsshinAsshina\Server\`; dans l'installation locale décrite ci-dessus, `%LOCALAPPDATA%\IsshinAsshina\Server\`) : il contient les clés DPAPI de protection des passagers, du journal d'audit et de signature des billets. Sans ces clés, les données chiffrées et les anciens billets ne sont plus exploitables. Les clés DPAPI sont liées au compte Windows du serveur ; sauvegarder/restaurer sous ce même compte et vérifier régulièrement une restauration.

Les anciennes bases SQLite présentes dans `%LOCALAPPDATA%\IsshinAsshina\` ne sont pas importées automatiquement. Avant de mettre en service des données existantes, prévoir une migration contrôlée ; ne pas supprimer ces fichiers.

## Ollama obligatoire sur les postes clients et le serveur

Suivre [`ia-ollama.md`](ia-ollama.md) sur chaque poste client et sur le poste WampServer. Installer Ollama, exécuter `ollama pull llama3.2:1b` et laisser le service démarré sous le compte Windows concerné. L'installateur et le démarrage du client contrôlent l'API locale `127.0.0.1:11434` et ce modèle ; le client ne démarre pas si l'un manque. L'API du serveur utilise aussi son Ollama local pour créer automatiquement le rapport agrégé de la journée précédente ; en cas d'indisponibilité, elle réessaie toutes les 15 minutes. Les clients n'accèdent jamais à l'Ollama du serveur, et aucun appel cloud n'est effectué. Ne saisissez pas de donnée personnelle dans les questions.

## Limites avant mise en production

La connexion, la création du schéma et l'accès HTTPS ont été validés sur WampServer avec MariaDB 11.5.2. Le projet n'est pas qualifié pour la production : tester la concurrence entre plusieurs postes, le renouvellement et l'approbation du certificat TLS, la restauration complète, SMTP, l'impression et le lecteur QR avant d'y confier des données réelles.
