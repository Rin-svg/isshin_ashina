# Règles métier initiales

## Départs et flotte

- Une capacité de bus est comprise entre 4 et 100 places.
- Les villes d'un trajet sont distinctes et sa durée est comprise entre 1 minute et 48 heures.
- Les horaires sont stockés en UTC et l'arrivée doit suivre le départ.
- Un bus ne peut effectuer deux départs dont les intervalles se chevauchent ; des départs qui se suivent exactement sont acceptés.
- Les bus en maintenance ou hors service ne doivent pas être affectés à un nouveau départ. La validation au service de gestion des départs reste à implémenter.

## Réservations

États définis : `Reserved` (réservé), `Paid` (payé), `Boarded` (embarqué) et `Cancelled` (annulé).

- Une nouvelle réservation commence à `Reserved`.
- Seule une réservation `Reserved` peut être payée.
- Seule une réservation `Paid` peut être embarquée.
- Une réservation réservée ou payée peut être annulée ; une réservation embarquée ou déjà annulée ne peut pas l'être.
- Une place reste indisponible dans tous les états, sauf `Cancelled`.
- L'index unique SQLite sur le départ et le siège protège contre deux écritures concurrentes sur une même base.

## Tarification

Le prix est le tarif de base de la classe, augmenté d'une majoration et diminué d'une remise. Les ajustements sont positifs ou nuls, la remise ne dépasse pas le montant avant remise, et le résultat est arrondi à deux décimales (arrondi commercial).

Ces règles constituent le socle J1 ; annulation commerciale, paiement, remboursement et validation des horaires de vente restent à préciser avant leur intégration complète.
