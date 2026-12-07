# Revue de sécurité

**Périmètre :** audit applicatif du 3 décembre 2026 et corrections appliquées sur la branche `feature/gps-ticket-options-email`.

## Constatations corrigées

| ID | Sévérité | Constat | Correction |
|---|---|---|---|
| SEC-01 | Moyenne | Deux validations simultanées pouvaient lire une réservation payée et confirmer toutes deux l'embarquement. | La transition `Paid` vers `Boarded` est maintenant une mise à jour conditionnelle atomique. Seule l'opération ayant modifié exactement une ligne confirme l'embarquement. L'écriture du statut et l'entrée d'audit de succès partagent une transaction. Une validation concurrente est refusée et journalisée. |
| SEC-02 | Moyenne | Le service exposait le montant du billet aux contrôleurs dans la liste des réservations. | La projection renvoie un montant nul et `CanViewFare = false` pour ce rôle; l'affichage omet le tarif. Administrateurs et caissiers conservent le montant. |

Des tests de régression vérifient le comportement concurrent de validation de QR, l'intégrité de la chaîne d'audit après la course, et la visibilité du tarif par rôle. Le test de concurrence a réussi lors de dix exécutions consécutives. Après correction, le build Release passe avec `-warnaserror` et 115 tests passent dans les projets Core, Infrastructure et App.

## Résultats et limites

- Chaque entrée d'audit porte maintenant un HMAC-SHA-256 calculé avec une clé distincte de la base et protégée par DPAPI `CurrentUser`. Au démarrage, la chaîne SHA-256 et chaque HMAC sont vérifiés; une signature absente ou invalide bloque l'initialisation au lieu d'être réparée silencieusement. Lors de la migration, l'historique existant est d'abord vérifié avec la chaîne déjà présente, puis authentifié une seule fois; une chaîne historique invalide bloque la migration.
- Après ce durcissement, le build Release passe avec `-warnaserror` et les 116 tests Core, Infrastructure et App passent. Un test couvre la migration et l'authentification de l'historique existant ainsi que le rejet d'une chaîne recalculée ou d'une signature retirée.
- L'audit ciblé initial n'a identifié aucun autre problème exploitable dans les domaines examinés.
- Aucun package NuGet vulnérable n'a été signalé par `dotnet list package --vulnerable --include-transitive` lors de la vérification du 3 décembre 2026.
- La clé DPAPI est séparée du fichier SQLite, ce qui empêche une modification de la seule base de recalculer les HMAC. La migration initiale fait confiance à la validité de la chaîne historique SHA-256 : une réécriture antérieure à cette première authentification ne peut pas être détectée rétrospectivement.
- La base et la clé sont sous le même profil Windows. Un attaquant exécutant du code sous ce même compte peut accéder à DPAPI, et la suppression ou le rollback complet de l'historique n'est pas détecté sans ancre hors du profil (service distant ou stockage administré séparément). La protection vise donc la falsification de la base seule, pas une compromission du compte local ou l'anti-rollback.
- La vérification complète de toutes les entrées, la configuration SMTP réelle, l'installation sur machine vierge et les essais avec le matériel QR cible demeurent des travaux de validation distincts.

Ce rapport décrit un audit de code et ses corrections; il ne constitue ni une certification ni une garantie de sécurité absolue.

## Revue complémentaire des entrées et de l'API — 7 décembre 2026

**Périmètre :** revue des entrées utilisateur et requêtes externes, des contrats API, des validations dans les services métier, de la configuration et des parseurs de billets. Les changements apportés à l'interface ne sont pas considérés comme une frontière de sécurité : les vérifications importantes doivent être faites côté serveur.

### Constatation

| ID | Sévérité | Fichier | Lignes initiales | Constat | Statut |
|---|---|---|---|---|---|
| SEC-03 | Élevée | `src/IsshinAsshina.Server/Program.cs` | 112-120 | `POST /api/setup` permettait à un client du réseau de créer le premier administrateur d'une base encore vide. Sur une écoute LAN, le premier utilisateur à atteindre le serveur pouvait s'approprier le compte administrateur. | Corrigé : la route n'appelle le service que pour une connexion loopback ; les autres requêtes reçoivent HTTP 403. |

`InitialSetupAccessPolicy` accepte `127.0.0.1` et `::1`, traite explicitement les adresses IPv4 mappées en IPv6 et refuse une adresse distante ou absente. La création initiale doit être effectuée depuis le poste serveur avant de connecter les clients.

### Contrôles examinés

- Les opérations métier sensibles appliquent les rôles côté services, indépendamment des contrôles de l'interface.
- La configuration initiale, les comptes et les champs métier valident notamment les longueurs, le format de courriel, les plages et les rôles autorisés.
- Les parseurs de QR/billets bornent les données et le service central vérifie la signature ainsi que l'état métier du billet.
- Les requêtes EF Core sont construites avec LINQ ; aucune concaténation de SQL à partir des données de requête n'a été relevée.
- Les appels Ollama sont limités à la boucle locale et contraints par des limites de taille, de débit et de délai.

### Vérifications après correction

- Build Release de la solution avec `-warnaserror` : réussi, sans avertissement.
- Tests : 166 réussis (19 Core, 18 App, 129 Infrastructure).
- `dotnet list .\\IsshinAsshina.sln package --vulnerable --include-transitive` : aucun paquet vulnérable signalé par les sources NuGet consultées.
- Vérification fonctionnelle : la création locale est toujours disponible et un POST via l'adresse LAN reçoit HTTP 403.

Cette revue de code ne remplace pas les essais de concurrence multi-poste, la recette du certificat et du pare-feu dans l'environnement de déploiement, ni les tests SMTP et de restauration. Le rapport ne constitue pas une certification ni une garantie de sécurité absolue.
