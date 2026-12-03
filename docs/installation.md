# Installation et sauvegarde

## Prérequis

- Windows 10 ou 11 en x64.
- SDK .NET 10 pour compiler depuis les sources.
- Git pour récupérer le dépôt.
- Ollama est facultatif : le tableau de bord reste disponible sans lui.

## Depuis les sources

À la racine du dépôt, exécuter dans PowerShell :

```powershell
dotnet restore
dotnet build .\IsshinAsshina.sln -c Release -warnaserror
dotnet test .\IsshinAsshina.sln -c Release
dotnet run --project .\src\IsshinAsshina.App
```

Au premier lancement, l'application applique ses migrations et propose de créer le premier compte administrateur. Choisissez un nom d'utilisateur et un mot de passe d'au moins 12 caractères. Il n'existe aucun identifiant par défaut.

## Installation publiée

Une version publiée doit être fournie par le responsable du projet. Après publication pour `win-x64`, lancer `IsshinAsshina.App.exe`. L'application crée automatiquement son dossier de données et sa base locale.
Pour l'envoi des factures, définir la configuration SMTP décrite dans [`factures-courriel.md`](factures-courriel.md) dans l'environnement du compte Windows qui lance l'application.

Pour un essai de premier démarrage isolé (sans toucher au dossier utilisateur normal), fournir un chemin absolu dédié :

```powershell
.\IsshinAsshina.App.exe --data-directory "$env:TEMP\IsshinAsshina-smoke-test"
```

Cette option redirige la base, les clés DPAPI et les rapports. Vérifier le chemin avant l'exécution et ne pas réutiliser un dossier de données réel.

## Données locales et sauvegardes

La base, les clés DPAPI et les rapports sont stockés sous `%LOCALAPPDATA%\IsshinAsshina\` :

- `IsshinAsshina.db` : base SQLite ;
- `ticket-signing-key.bin` : clé de signature des billets ;
- `passenger-data-key.bin` : clé protégée par DPAPI utilisée pour chiffrer les noms des passagers ;
- `Reports\` : rapports HTML exportés.

Pour une sauvegarde cohérente, fermer l'application puis sauvegarder ensemble la base SQLite et les deux fichiers de clés. La base seule ne suffit pas : sans les clés originales, les noms chiffrés ne peuvent pas être lus et les anciens QR ne peuvent pas être vérifiés. Les clés DPAPI `CurrentUser` ne sont utilisables que par le même compte Windows ; une restauration sous un autre compte ou sur un autre ordinateur nécessite une procédure de transfert sécurisée à définir avant déploiement.

La base SQLite est conçue pour un seul poste et ne doit pas être partagée sur un lecteur réseau. Une sauvegarde de la base ne remplace pas un test périodique de restauration.

## Assistant Ollama (facultatif)

Suivre [`ia-ollama.md`](ia-ollama.md). L'application communique seulement avec Ollama local sur `127.0.0.1:11434`; ne saisissez pas de donnée personnelle dans les questions.

## Limites avant mise en production

Le projet n'est pas encore qualifié pour la production ni pour plusieurs postes. Une revue de sécurité ciblée et des tests automatisés du plan de sièges et des capacités par rôle ont été effectués, mais la revue exhaustive reste à faire. La recette SMTP avec un compte réel, les essais sur imprimante et lecteur QR, l'installation sur une machine vierge et le test de restauration des sauvegardes restent à valider.
