# Modèle de sécurité initial

## Menaces et mesures prévues

| Menace | Mesure |
|---|---|
| Vol d'une base locale | Ne pas stocker de mot de passe en clair ; protéger les données passagers et les clés au repos avant mise en production |
| Deviner un mot de passe | Hachage PBKDF2-SHA512, sel aléatoire et paramètres versionnés ; verrouillage progressif appliqué par le service d'authentification |
| Contourner un rôle via l'interface | Vérifier les autorisations dans les services métier, pas uniquement en masquant des boutons |
| Réserver deux fois une place | Index unique partiel dans SQLite, en plus de la validation de service |
| Modifier ou supprimer l'historique | Journal d'audit chaîné à intégrer et à vérifier ; une chaîne de hachage seule n'empêche pas un attaquant de réécrire toute la base |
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
- Les données de démonstration utilisent un libellé générique (« Passager démonstration ») ; aucune identité réelle, aucun compte ni mot de passe ne sont inclus.
- Les dépendances EF Core/SQLite sont contrôlées contre les avis NuGet et ne doivent pas désactiver les avertissements de vulnérabilité.

## Travaux de sécurité restant à terminer

Le chiffrement des identités, la protection des clés par DPAPI, l'audit inviolable et la signature des billets restent à implémenter. La qualité des réponses doit aussi être vérifiée manuellement avec Ollama et le modèle recommandé. Ne déployez pas l'application avec des comptes réels avant ces travaux.
