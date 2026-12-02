# Modèle de sécurité initial

## Menaces et mesures prévues

| Menace | Mesure |
|---|---|
| Vol d'une base locale | Ne pas stocker de mot de passe en clair ; protéger les données passagers et les clés au repos avant mise en production |
| Deviner un mot de passe | Hachage PBKDF2-SHA512, sel aléatoire et paramètres versionnés ; verrouillage progressif appliqué par le service d'authentification |
| Contourner un rôle via l'interface | Vérifier les autorisations dans les services métier, pas uniquement en masquant des boutons |
| Réserver deux fois une place | Index unique partiel dans SQLite, en plus de la validation de service |
| Modifier ou supprimer l'historique | Journal d'audit chaîné à intégrer et à vérifier ; une chaîne de hachage seule n'empêche pas un attaquant de réécrire toute la base |
| Exposer des données par l'IA | Aucun envoi cloud ; seules des données agrégées pourront être soumises à Ollama local |

## Mesures déjà présentes

- `Pbkdf2PasswordHasher` utilise PBKDF2-HMAC-SHA512 avec 220 000 itérations, un sel aléatoire de 16 octets, une empreinte de 64 octets et une comparaison en temps constant.
- Le format stocké inclut l'algorithme, le nombre d'itérations, le sel et l'empreinte ; les paramètres lus sont bornés avant le calcul.
- `AuthService` renvoie le même résultat d'échec pour un compte inconnu, un mauvais mot de passe, un compte inactif ou verrouillé. Il applique un verrouillage progressif après cinq échecs et le réinitialise après une authentification réussie.
- Aucune identité ni aucun mot de passe ne sont inclus dans les données d'exemple.
- Les dépendances EF Core/SQLite sont contrôlées contre les avis NuGet et ne doivent pas désactiver les avertissements de vulnérabilité.

## À ne pas considérer comme terminé

L'expiration de session, la création initiale d'un administrateur, l'autorisation par rôle dans les services, le chiffrement des identités, la protection des clés par DPAPI et l'audit n'ont pas encore été implémentés. Le service d'authentification n'est pas encore relié à l'interface. Ne déployez pas l'application avec des comptes réels avant leur livraison et leurs tests.
