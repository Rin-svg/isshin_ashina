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
- L'index unique sur départ et siège actif protège contre deux écritures concurrentes dans la base centrale ; avec MariaDB, le serveur met à jour une clé nullable lors de chaque sauvegarde, nulle pour une réservation annulée.
- Une réservation exige une session administrateur ou caissier.
- La validation à l'embarquement exige une session administrateur ou contrôleur.
- Les sièges disponibles sont calculés à partir de la capacité du bus affecté et des réservations actives du départ.

## Tarification

Le prix est le tarif de base de la classe, augmenté d'une majoration et diminué d'une remise. Les ajustements sont positifs ou nuls, la remise ne dépasse pas le montant avant remise, et le résultat est arrondi à deux décimales (arrondi commercial).

## Fidélité

- Les points sont calculés sur les réservations payées ou embarquées et non annulées : 1 point par tranche complète de 1 000 FCFA encaissés.
- Le palier Bronze commence à 0 point, Argent à 100 points (5 % de remise) et Or à 500 points (10 %).
- La remise s'applique automatiquement au tarif de base de la classe lors de la réservation suivante et le tarif final est conservé comme photographie sur la réservation.
- Les profils sont consultables par les rôles administrateur et caissier. Le calcul actuel identifie un client par son nom saisi; aucun compte client durable n'est créé.

## Remboursements

- Seule une réservation payée, non embarquée et dont le départ est encore à venir peut être remboursée.
- Le remboursement est intégral, égal au tarif encaissé ; aucun remboursement partiel ni frais de retenue n'est appliqué.
- Le remboursement annule le billet, libère le siège et crée une écriture unique dans `ReservationRefunds`. L'action est journalisée dans l'audit.
- Une réservation gratuite, déjà annulée, déjà embarquée ou déjà remboursée ne peut pas être remboursée.

## Billets, rapports et notifications

- Le billet PDF est une page horizontale de 200 × 82 mm, avec QR signé HMAC-SHA256. Un QR valide peut embarquer une réservation payée une seule fois.
- L'administrateur peut créer un rapport HTML journalier ou hebdomadaire à partir des agrégats du tableau de bord. Les rapports sont enregistrés sous `%LOCALAPPDATA%\\IsshinAsshina\\Reports`.
- L'administrateur peut également exporter un CSV journalier ou hebdomadaire des revenus par jour et des ventes par classe. Ces exports sont agrégés et n'incluent aucun nom de passager.
- Le rapport exclut les données nominatives et échappe les textes affichés en HTML.
- Les administrateurs, caissiers et contrôleurs peuvent consulter les notifications opérationnelles des départs prévus dans les prochaines 24 heures ; elles affichent uniquement le trajet, le bus et les nombres de réservations payées ou à régulariser.
- La recherche d'historique passager est réservée aux administrateurs et caissiers, exige au moins deux caractères et renvoie au plus 100 voyages récents. Les noms chiffrés en base ne sont déchiffrés que côté serveur pour la comparaison.

Les notifications sont internes à l'application : aucun courriel ni SMS n'est envoyé aux passagers. Un canal externe nécessiterait de collecter les coordonnées et le consentement, puis de définir sa gestion.
