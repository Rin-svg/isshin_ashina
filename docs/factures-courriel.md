# Factures par courriel

Depuis la gestion des réservations, un administrateur ou un caissier peut sélectionner une réservation payée ou embarquée, saisir l'adresse du client et générer puis envoyer une facture PDF. Le document reprend le passager, le trajet, le bus, le siège, la formule, la franchise bagage et le tarif enregistré sur la réservation. Le numéro de facture est déterministe pour cette réservation afin qu'une nouvelle tentative conserve la même référence.

L'envoi ne change pas l'état du paiement. Le résultat (succès ou erreur) est affiché dans l'application ; aucun historique de livraison ni accusé de réception n'est conservé. Une erreur SMTP peut survenir après acceptation par le serveur distant, auquel cas une reprise peut entraîner un courriel en double.

## Configuration SMTP

Définir les paramètres dans l'environnement du processus qui lance l'application :

| Variable | Obligatoire | Description |
|---|---|---|
| `ISSHIN_SMTP_HOST` | Oui | Nom d'hôte du serveur SMTP. |
| `ISSHIN_SMTP_PORT` | Non | Port SMTP ; 587 par défaut. Le port 465 utilise TLS implicite. Les autres ports utilisent STARTTLS obligatoire. |
| `ISSHIN_SMTP_SENDER` | Oui | Adresse courriel d'expédition. |
| `ISSHIN_SMTP_SENDER_NAME` | Non | Nom affiché ; `Isshin Asshina` par défaut. |
| `ISSHIN_SMTP_USERNAME` | Selon le serveur | Identifiant SMTP ; à définir avec le mot de passe. |
| `ISSHIN_SMTP_PASSWORD` | Selon le serveur | Mot de passe SMTP ; à définir avec l'identifiant. |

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

Le serveur API central doit être démarré et son certificat TLS approuvé sur le poste. Ne pas inscrire de secrets dans le dépôt, un script partagé ou les journaux. Utiliser un compte d'expédition dédié et un environnement de test avant d'activer l'envoi réel. L'application n'envoie pas de courriel de test au démarrage.

## Limites

Le PDF est un justificatif interne et mentionne que les informations légales et fiscales restent à compléter par l'agence. Vérifier les obligations locales avant de l'utiliser comme facture officielle. L'application ne suit pas encore la livraison, ne stocke pas l'historique des envois et ne prévient pas automatiquement les doublons en cas de réessai.
