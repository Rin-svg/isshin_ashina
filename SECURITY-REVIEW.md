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
