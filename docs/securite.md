# Modèle de sécurité initial

## Menaces et mesures prévues

| Menace | Mesure |
|---|---|
| Vol d'une sauvegarde MariaDB | Ne pas stocker de mot de passe en clair ; chiffrer les noms et sauvegarder séparément les clés DPAPI du serveur |
| Deviner un mot de passe | Hachage PBKDF2-SHA512, sel aléatoire et paramètres versionnés ; verrouillage progressif appliqué par le service d'authentification |
| Contourner un rôle via l'interface ou l'API | Vérifier les autorisations dans les services métier du serveur, pas uniquement en masquant des boutons |
| Intercepter les identifiants sur le réseau | HTTPS obligatoire pour toute écoute API accessible hors localhost ; filtrage du port par le pare-feu local |
| Réserver deux fois une place sur plusieurs postes | Index unique côté MariaDB et validation côté service |
| Modifier ou supprimer l'historique | Chaîne d'audit vérifiable ; une chaîne de hachage seule n'empêche pas un attaquant de réécrire toute la base |
| Exposer des données par l'IA | Endpoint fixé à `127.0.0.1`, données agrégées sans identité passager, limites de taille/délai/débit et réponses sans effet métier |

## Mesures déjà présentes

- `Pbkdf2PasswordHasher` utilise PBKDF2-HMAC-SHA512 avec 220 000 itérations, un sel aléatoire de 16 octets, une empreinte de 64 octets et une comparaison en temps constant.
- Le format stocké inclut l'algorithme, le nombre d'itérations, le sel et l'empreinte ; les paramètres lus sont bornés avant le calcul.
- `AuthService` renvoie le même résultat d'échec pour un compte inconnu, un mauvais mot de passe, un compte inactif ou verrouillé. Il applique un verrouillage progressif après cinq échecs et le réinitialise après une authentification réussie.
- `AuthorizationService` applique la politique de moindre privilège à partir de la session active. Les services de flotte exigent le rôle administrateur ; les réservations appliquent les rôles administrateur, caissier et contrôleur selon l'opération.
- La création du premier administrateur est limitée aux connexions loopback ; les adresses LAN ou distantes sont refusées avant l'appel au service de configuration.
- `IsshinAsshina.Server` expose les services via une API HTTPS. Les jetons aléatoires sont conservés sous forme de hash en mémoire, avec expiration après 20 minutes d'inactivité ou 8 heures ; l'autorisation est revérifiée côté serveur pour chaque opération métier.
- Le tableau de bord masque les montants et graphiques financiers aux contrôleurs. Le contexte de l'assistant utilise uniquement les agrégats du tableau de bord ; sa question libre est aussi transmise à Ollama local. Les questions et réponses ne sont pas journalisées et les réponses ne déclenchent aucune opération.
- `OllamaAgencyAssistant` utilise exclusivement `http://127.0.0.1:11434`, désactive les redirections, limite la question à 1 000 caractères, le prompt à 8 Kio, la réponse à 16 Kio et les demandes à une toutes les trois secondes. Le délai est de 12 secondes pour l'assistant interactif et de 90 secondes pour le rapport quotidien.
- Ollama et le modèle `llama3.2:1b` sont obligatoires localement sur chaque poste client. L'application vérifie leur présence au démarrage et le script d'installation effectue le même contrôle ; aucun endpoint distant ou service cloud n'est accepté.
- Le service serveur utilise aussi Ollama sur `127.0.0.1` pour générer une fois par jour un rapport d'indicateurs agrégés, conservé dans `DailyAiReports` et accessible uniquement aux administrateurs. En cas d'échec, la tâche réessaie après 15 minutes ; aucune donnée nominative n'est sélectionnée pour le prompt. Le PDF est envoyé par SMTP chiffré aux adresses enregistrées des administrateurs actifs; les adresses des autres destinataires ne sont pas exposées entre eux. La configuration SMTP demeure dans l'environnement du serveur et doit rester hors du dépôt.
- Le premier compte est créé uniquement lorsque la base ne contient aucun utilisateur et que la requête provient d'une adresse loopback (`127.0.0.1` ou `::1`). La configuration doit être faite depuis le poste serveur avant les clients du réseau. Son e-mail est validé et conservé pour la livraison des rapports ; aucun identifiant ou mot de passe par défaut n'est distribué.
- Le client conserve une session UI en mémoire ; le serveur contrôle indépendamment son jeton et ses expirations. Un redémarrage du serveur invalide les jetons existants et oblige les utilisateurs à se reconnecter.
- `AesGcmPassengerDataProtector` chiffre les noms avec un nonce aléatoire, AES-GCM et des données associées fixes. La clé aléatoire de 256 bits est protégée par DPAPI `CurrentUser` sous `%ProgramData%\IsshinAsshina\Server\passenger-data-key.bin`, sous le compte Windows du serveur. Les anciens noms en clair sont migrés au démarrage par `DatabaseInitializer`. La recherche de fidélité compare les noms déchiffrés en mémoire, car le chiffrement aléatoire n'est pas interrogeable directement par égalité SQL.
- Les connexions, créations de réservation, paiements, annulations, tentatives de validation et embarquements confirmés sont inscrits dans `AuditLogEntries`. Chaque entrée référence le hash SHA-256 de la précédente; l'index unique sur `PreviousHash` empêche la création normale de deux branches concurrentes et `VerifyIntegrityAsync` détecte les changements de contenu ou de chaînage.
- Les QR de billet sont signés avec HMAC-SHA256. La clé aléatoire de 256 bits est persistée sous DPAPI `CurrentUser` dans `%ProgramData%\IsshinAsshina\Server\ticket-signing-key.bin`. Le service d'embarquement central vérifie la signature, le numéro du billet, le siège, le départ, le paiement et le statut avant de confirmer l'embarquement ; la seconde validation est refusée.
- Les données de démonstration utilisent un libellé générique (« Passager démonstration ») ; aucune identité réelle, aucun compte ni mot de passe ne sont inclus.
- Les dépendances EF Core/SQLite sont contrôlées contre les avis NuGet et ne doivent pas désactiver les avertissements de vulnérabilité.

## Travaux de sécurité restant à terminer

La base, les clés DPAPI, la configuration TLS et le pare-feu ont été vérifiés sur l'installation locale WampServer/MariaDB, mais une personne contrôlant le compte Windows serveur peut accéder aux clés. Les appels Ollama ne sont pas inclus dans la chaîne d'audit. La qualité des réponses, la concurrence entre plusieurs postes, la recette avec le matériel cible, l'envoi SMTP réel et la restauration des sauvegardes restent à valider. Ne déployez pas l'application avec des comptes réels avant ces travaux.
