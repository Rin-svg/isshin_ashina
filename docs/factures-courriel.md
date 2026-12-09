# Factures par courriels

Depuis la gestion des réservations, un administrateur ou un caissier peut sélectionner une réservation payée ou embarquée, saisir l'adresse du client et générer puis envoyer une facture PDF. L'application transmet la demande au serveur central; le serveur vérifie la réservation, construit la facture et le billet à partir des données enregistrées, puis envoie les deux PDF en pièces jointes. Après confirmation de l'envoi, l'application enregistre localement le PDF exact de la facture dans `%LOCALAPPDATA%\IsshinAsshina\Invoices`. Le numéro de facture est déterministe pour cette réservation afin qu'une nouvelle tentative conserve la même référence.

L'envoi ne change pas l'état du paiement. Le résultat (succès ou erreur) est affiché dans l'application ; aucun historique de livraison ni accusé de réception n'est conservé. Une erreur SMTP peut survenir après acceptation par le serveur distant, auquel cas une reprise peut entraîner un courriel en double.

## Configuration SMTP

Pour le serveur Windows installé localement, configurer le compte SMTP à l'aide du script interactif exécuté sous le même compte Windows que la tâche **IsshinAsshina Server** :

```powershell
.\deployment\windows\Configure-IsshinSmtp.ps1
```

Le script demande le fournisseur, l'adresse expéditeur, l'identifiant et le mot de passe dans une invite sécurisée, puis chiffre la configuration avec DPAPI `CurrentUser` dans `%LOCALAPPDATA%\IsshinAsshina\Server\smtp-settings.bin`. Cette configuration est lisible uniquement par le même compte Windows et doit être recréée si le compte change. Pour Gmail, utiliser un mot de passe d'application; pour Outlook/Microsoft 365, vérifier que l'authentification SMTP est autorisée. Redémarrer la tâche planifiée du serveur après la configuration. Le script ne transmet ni n'affiche le mot de passe et n'envoie pas de courriel de test.

Pour une installation non gérée par le lanceur local, les paramètres peuvent aussi être définis dans l'environnement du processus serveur :

| Variable | Obligatoire | Description |
|---|---|---|
| `ISSHIN_SMTP_HOST` | Oui | Nom d'hôte du serveur SMTP. |
| `ISSHIN_SMTP_PORT` | Non | Port SMTP ; 587 par défaut. Le port 465 utilise TLS implicite. Les autres ports utilisent STARTTLS obligatoire. |
| `ISSHIN_SMTP_SENDER` | Oui | Adresse courriel d'expédition. |
| `ISSHIN_SMTP_SENDER_NAME` | Non | Nom affiché ; `Isshin Asshina` par défaut. |
| `ISSHIN_SMTP_USERNAME` | Selon le serveur | Identifiant SMTP ; à définir avec le mot de passe. |
| `ISSHIN_SMTP_PASSWORD` | Selon le serveur | Mot de passe SMTP ; à définir avec l'identifiant. |
| `ISSHIN_SMTP_AUTH_MODE` | Non | `password` par défaut ; `google-oauth2` active XOAUTH2 Gmail. |
| `ISSHIN_SMTP_OAUTH_CLIENT_ID` | OAuth2 | Identifiant client OAuth Google de type application de bureau. |
| `ISSHIN_SMTP_OAUTH_CLIENT_SECRET` | OAuth2 | Secret client OAuth Google. |
| `ISSHIN_SMTP_OAUTH_REFRESH_TOKEN` | OAuth2 | Jeton de renouvellement accordé par Google ; à conserver comme un secret. |

Exemple temporaire dans PowerShell, pour lancer l'application depuis le même terminal :

```powershell
$env:ISSHIN_SMTP_HOST = "smtp.example.com"
$env:ISSHIN_SMTP_PORT = "587"
$env:ISSHIN_SMTP_SENDER = "billets@example.com"
$env:ISSHIN_SMTP_SENDER_NAME = "Isshin Asshina"
$env:ISSHIN_SMTP_USERNAME = "billets@example.com"
$env:ISSHIN_SMTP_PASSWORD = Read-Host "Mot de passe SMTP"
$env:ISSHIN_API_URL = "https://<nom-ou-ip-du-serveur>:5080/"
dotnet run --project src/IsshinAsshina.App
```

Pour Gmail, sélectionner **Gmail avec OAuth2** dans le script. Il faut d'abord créer un identifiant client OAuth de type **Application de bureau** dans Google Cloud Console, configurer l'écran de consentement et autoriser le compte expéditeur comme utilisateur test si l'application est en mode test. Le script ouvre le navigateur, demande le consentement Google pour l'envoi, échange le code avec PKCE et conserve uniquement le jeton de renouvellement chiffré par DPAPI. Le client et le serveur obtiennent un jeton d'accès temporaire juste avant l'authentification SMTP XOAUTH2. Le secret client et le jeton ne doivent jamais être copiés dans le dépôt ou les journaux.

Pour une application OAuth externe conservée en mode test, Google peut faire expirer le jeton de renouvellement après sept jours; il faudra alors relancer la configuration et le consentement. Une application Google Workspace soumise à des règles d'organisation peut également exiger l'approbation de l'administrateur.

Le serveur API central doit être démarré et son certificat TLS approuvé sur le poste. Utiliser un compte d'expédition dédié et un environnement de test avant d'activer l'envoi réel. L'adresse saisie dans le formulaire est le destinataire de la facture; la configuration SMTP du serveur fournit l'expéditeur. L'application n'envoie pas de courriel de test au démarrage.

Les rapports quotidiens sont envoyés aux comptes administrateur actifs dont l'adresse e-mail est enregistrée. Un administrateur peut mettre à jour sa propre adresse dans **Gestion des comptes**. Si aucun administrateur actif n'a d'adresse, le rapport reste en attente; ce problème est distinct de la configuration SMTP.

## Rapport IA quotidien aux administrateurs

Chaque compte nouvellement créé doit fournir une adresse e-mail valide. L'API envoie automatiquement le PDF quotidien aux administrateurs actifs; les autres rôles ne reçoivent pas le rapport. Le rapport est généré à partir d'indicateurs agrégés, et son état d'envoi est conservé afin que la tâche réessaie après un échec au prochain intervalle de 15 minutes. Une panne après acceptation SMTP mais avant l'enregistrement de l'état peut entraîner un doublon.

Pour cet envoi automatique, la configuration doit être disponible dans l'environnement du compte Windows qui exécute **IsshinAsshina.Server** (et non seulement dans l'application cliente). Les destinataires peuvent utiliser Gmail, Outlook ou tout fournisseur courriel; SMTP configure le compte expéditeur, pas les boîtes destinataires. Utiliser un compte d'expédition dédié et consulter la documentation du fournisseur pour les exigences actuelles.

Après modification de l'environnement du serveur, redémarrer l'API pour qu'elle prenne en compte les variables. Ne pas copier le mot de passe SMTP dans un fichier versionné ou dans l'application cliente.

## Limites

Le PDF est un justificatif interne et mentionne que les informations légales et fiscales restent à compléter par l'agence. Vérifier les obligations locales avant de l'utiliser comme facture officielle. L'application ne suit pas encore la livraison, ne stocke pas l'historique des envois et ne prévient pas automatiquement les doublons en cas de réessai.

## Validation des billets par caméra

Dans **Réservations du départ**, un contrôleur ou administrateur peut cliquer **Scanner avec la caméra**. L'application utilise une caméra Windows accessible, décode le QR code localement, puis envoie le code signé à l'API pour validation. Aucune image n'est envoyée au serveur. Si la caméra est bloquée, autoriser son utilisation dans les paramètres de confidentialité Windows; la saisie ou le collage du code reste disponible.
