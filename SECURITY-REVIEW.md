# Revue de sécurité

**Périmètre :** audit applicatif du 3 décembre 2026 et corrections appliquées sur la branche `feature/gps-ticket-options-email`.

## Constatations corrigées

| ID | Sévérité | Constat | Correction |
|---|---|---|---|
| SEC-01 | Moyenne | Deux validations simultanées pouvaient lire une réservation payée et confirmer toutes deux l'embarquement. | La transition `Paid` vers `Boarded` est maintenant une mise à jour conditionnelle atomique. Seule l'opération ayant modifié exactement une ligne confirme l'embarquement. L'écriture du statut et l'entrée d'audit de succès partagent une transaction. Une validation concurrente est refusée et journalisée. |
| SEC-02 | Moyenne | Le service exposait le montant du billet aux contrôleurs dans la liste des réservations. | La projection renvoie un montant nul et `CanViewFare = false` pour ce rôle; l'affichage omet le tarif. Administrateurs et caissiers conservent le montant. |

Des tests de régression vérifient le comportement concurrent de validation de QR, l'intégrité de la chaîne d'audit après la course, et la visibilité du tarif par rôle. Le test de concurrence a réussi lors de dix exécutions consécutives. Après correction, le build Release passe avec `-warnaserror` et 115 tests passent dans les projets Core, Infrastructure et App.

## Résultats et limites

- L'audit ciblé initial n'a identifié aucun autre problème exploitable dans les domaines examinés.
- Aucun package NuGet vulnérable n'a été signalé par `dotnet list package --vulnerable --include-transitive` lors de la vérification du 3 décembre 2026.
- Le journal d'audit demeure dans la même base SQLite que les données métier. Une personne pouvant modifier la base entière peut réécrire les entrées et recalculer la chaîne; une ancre externe ou une signature protégée serait nécessaire pour couvrir ce scénario.
- La vérification complète de toutes les entrées, la configuration SMTP réelle, l'installation sur machine vierge et les essais avec le matériel QR cible demeurent des travaux de validation distincts.

Ce rapport décrit un audit de code et ses corrections; il ne constitue ni une certification ni une garantie de sécurité absolue.
