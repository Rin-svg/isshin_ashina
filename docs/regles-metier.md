# Règles métier

## Départs et flotte

- Une capacité de bus est comprise entre 4 et 100 places.
- Les villes d'un trajet sont distinctes et sa durée est comprise entre 1 minute et 48 heures.
- Les horaires sont stockés en UTC et l'arrivée doit suivre le départ.
- Un bus ne peut effectuer deux départs dont les intervalles se chevauchent ; des départs qui se suivent exactement sont acceptés.
- Les bus en maintenance ou hors service ne peuvent pas être affectés à un nouveau départ.
- Un bus ayant un départ futur ne peut pas être placé en maintenance ou hors service tant que ce départ n'est pas terminé.
- La gestion des bus, trajets et départs, y compris les changements d'état, exige une session administrateur. Les contrôles sont appliqués par le service métier, pas seulement par l'interface.
- L'interface accepte les horaires dans le fuseau local de la machine au format `AAAA-MM-JJ HH:mm`, puis les convertit en UTC pour le stockage.

Le service de flotte permet actuellement de consulter la flotte, les trajets et les départs, d'ajouter un bus ou un trajet, de modifier l'état d'un bus et de planifier un départ. La modification et la suppression d'entités restent à réaliser.

## Réservations

États définis : `Reserved` (réservé), `Paid` (payé), `Boarded` (embarqué) et `Cancelled` (annulé).

- Une nouvelle réservation commence à `Reserved`.
- Seule une réservation `Reserved` peut être payée.
- Seule une réservation `Paid` peut être embarquée.
- Une réservation réservée ou payée peut être annulée ; une réservation embarquée ou déjà annulée ne peut pas l'être.
- Une place reste indisponible dans tous les états, sauf `Cancelled`.
- L'index unique SQLite sur le départ et le siège protège contre deux écritures concurrentes sur une même base.
- Une réservation exige une session administrateur ou caissier.
- La validation à l'embarquement exige une session administrateur ou contrôleur.
- Les sièges disponibles sont calculés à partir de la capacité du bus affecté et des réservations actives du départ.

## Tarification

Le prix est le tarif de base de la classe, augmenté d'une majoration et diminué d'une remise. Les ajustements sont positifs ou nuls, la remise ne dépasse pas le montant avant remise, et le résultat est arrondi à deux décimales (arrondi commercial).

Ces règles constituent le socle J1 ; annulation commerciale, paiement, remboursement et validation des horaires de vente restent à préciser avant leur intégration complète.
