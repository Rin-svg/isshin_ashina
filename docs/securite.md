# Modèle de sécurité initial

## Menaces et mesures prévues

| Menace | Mesure |
|---|---|
| Vol d'une base locale | Ne pas stocker de mot de passe en clair ; chiffrer les noms des passagers et protéger la clé par DPAPI |
| Deviner un mot de passe | Hachage PBKDF2-SHA512, sel aléatoire et paramètres versionnés ; verrouillage progressif appliqué par le service d'authentification |
| Contourner un rôle via l'interface | Vérifier les autorisations dans les services métier, pas uniquement en masquant des boutons |
| Réserver deux fois une place | Index unique partiel dans SQLite, en plus de la validation de service |
| Modifier ou supprimer l'historique | Chaîne d'audit vérifiable ; une chaîne de hachage seule n'empêche pas un attaquant de réécrire toute la base |
| Exposer des données par l'IA | Endpoint fixé à `127.0.0.1`, données agrégées sans identité passager, limites de taille/délai/débit et réponses sans effet métier |

## Mesures déjà présentes

- `Pbkdf2PasswordHasher` utilise PBKDF2-HMAC-SHA512 avec 220 000 itérations, un sel aléatoire de 16 octets, une empreinte de 64 octets et une comparaison en temps constant.
- Le format stocké inclut l'algorithme, le nombre d'itérations, le sel et l'empreinte ; les paramètres lus sont bornés avant le calcul.
- `AuthService` renvoie le même résultat d'échec pour un compte inconnu, un mauvais mot de passe, un compte inactif ou verrouillé. Il applique un verrouillage progressif après cinq échecs et le réinitialise après une authentification réussie.
- `AuthorizationService` applique la politique de moindre privilège à partir de la session active. Les services de flotte exigent le rôle administrateur ; les réservations appliquent les rôles administrateur, caissier et contrôleur selon l'opération.
- Le tableau de bord masque les montants et graphiques financiers aux contrôleurs. Le contexte de l'assistant utilise uniquement les agrégats du tableau de bord ; sa question libre est aussi transmise à Ollama local. Les questions et réponses ne sont pas journalisées et les réponses ne déclenchent aucune opération.
- `OllamaAgencyAssistant` utilise exclusivement `http://127.0.0.1:11434`, désactive les redirections, limite la question à 1 000 caractères, le prompt à 8 Kio, la réponse à 16 Kio, les demandes à une toutes les trois secondes et le délai à 12 secondes.
- Le premier compte est créé par un écran de configuration explicite, uniquement lorsque la base ne contient aucun utilisateur. Aucun identifiant ou mot de passe par défaut n'est distribué.
- `UserSessionService` conserve la session en mémoire uniquement et l'expire après 20 minutes sans activité de fenêtre ou après 8 heures au maximum ; fermer la session supprime immédiatement son état.
- `AesGcmPassengerDataProtector` chiffre les noms avec un nonce aléatoire, AES-GCM et des données associées fixes. La clé aléatoire de 256 bits est protégée par DPAPI `CurrentUser` dans `%LOCALAPPDATA%\IsshinAsshina\passenger-data-key.bin`. Les anciens noms en clair sont migrés au démarrage par `DatabaseInitializer`. La recherche de fidélité compare les noms déchiffrés en mémoire, car le chiffrement aléatoire n'est pas interrogeable directement par égalité SQL.
- Les connexions, créations de réservation, paiements, annulations, tentatives de validation et embarquements confirmés sont inscrits dans `AuditLogEntries`. Chaque entrée référence le hash SHA-256 de la précédente; l'index unique sur `PreviousHash` empêche la création normale de deux branches concurrentes et `VerifyIntegrityAsync` détecte les changements de contenu ou de chaînage.
- Les QR de billet sont signés avec HMAC-SHA256. La clé aléatoire de 256 bits est persistée sous DPAPI `CurrentUser` dans `%LOCALAPPDATA%\IsshinAsshina\ticket-signing-key.bin`. Le service d'embarquement vérifie la signature, le numéro du billet, le siège, le départ, le paiement et le statut avant de confirmer l'embarquement; la seconde validation est refusée.
- Les données de démonstration utilisent un libellé générique (« Passager démonstration ») ; aucune identité réelle, aucun compte ni mot de passe ne sont inclus.
- Les dépendances EF Core/SQLite sont contrôlées contre les avis NuGet et ne doivent pas désactiver les avertissements de vulnérabilité.

## Travaux de sécurité restant à terminer

Le journal d'audit est dans la même base que les données métier : un attaquant ayant le droit de réécrire la base entière peut recalculer la chaîne. Une ancre externe ou une signature avec clé protégée est nécessaire pour contrer ce scénario. Les appels Ollama ne sont pas inclus dans la chaîne d'audit. La qualité des réponses doit aussi être vérifiée manuellement avec Ollama et le modèle recommandé, et la recette avec le matériel cible ainsi que la restauration des sauvegardes restent à faire. Ne déployez pas l'application avec des comptes réels avant ces travaux.
