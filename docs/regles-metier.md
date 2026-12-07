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

Le service de flotte permet de consulter la flotte, les trajets et les départs, d'ajouter un bus ou un trajet, de modifier l'état et la date de maintenance d'un bus, de modifier un trajet et de planifier un départ. Un bus ou un trajet peut être supprimé, et un trajet modifié, seulement s'il n'a aucun départ, planifié ou passé ; sinon l'opération est refusée avec un message explicite. La modification et la suppression d'un départ ne sont pas encore disponibles, et l'immatriculation et la capacité d'un bus ne sont pas modifiables.

## Réservations

États définis : `Reserved` (réservé), `Paid` (payé), `Boarded` (embarqué) et `Cancelled` (annulé).

- Une nouvelle réservation commence à `Reserved`.
- Les paiements peuvent être fractionnés et enregistrent montant, date et mode (espèces, mobile money, virement ou carte). L'état passe à `Paid` lorsque le total encaissé atteint exactement le tarif ; tout dépassement est refusé.
- Seule une réservation `Paid` peut être embarquée.
- Une réservation réservée ou payée peut être annulée ; une réservation embarquée ou déjà annulée ne peut pas l'être.
- Annuler une réservation avec des paiements enregistrés déclenche le remboursement du montant encaissé et libère la place.
- Une place reste indisponible dans tous les états, sauf `Cancelled`.
- L'index unique sur départ et siège actif protège contre deux écritures concurrentes dans la base centrale ; avec MariaDB, le serveur met à jour une clé nullable lors de chaque sauvegarde, nulle pour une réservation annulée.
- Une réservation exige une session administrateur ou caissier.
- La validation à l'embarquement exige une session administrateur ou contrôleur.
- Les sièges disponibles sont calculés à partir de la capacité du bus affecté et des réservations actives du départ.
- Quand un départ est complet, un caissier peut inscrire un passager à la liste d'attente. Lorsqu'une place est libérée, la plus ancienne inscription reçoit automatiquement une réservation à régler ; le tarif utilisé est celui mémorisé à l'inscription.

## Tarification

Les classes peuvent avoir un tarif de base et une promotion à pourcentage bornée (1 à 90 %) avec dates locales de début inclusives et de fin exclusive, stockées en UTC. La promotion active est appliquée avant la remise de fidélité. Chaque réservation conserve le prix final et le nom de classe au moment de la vente, même si les tarifs changent par la suite.

## Fidélité

- Les points sont calculés sur les réservations payées ou embarquées et non annulées : 1 point par tranche complète de 1 000 FCFA encaissés.
- Le palier Bronze commence à 0 point, Argent à 100 points (5 % de remise) et Or à 500 points (10 %).
- La remise s'applique automatiquement au tarif de base de la classe lors de la réservation suivante et le tarif final est conservé comme photographie sur la réservation.
- Les profils sont consultables par les rôles administrateur et caissier. Le calcul actuel identifie un client par son nom saisi; aucun compte client durable n'est créé.

## Remboursements

- Seule une réservation payée, non embarquée et dont le départ est encore à venir peut recevoir un remboursement manuel.
- Les remboursements peuvent être partiels sans dépasser le solde encaissé non remboursé. Le remboursement intégral annule le billet et libère le siège.
- Les remboursements cumulés sont enregistrés dans `ReservationRefunds`; chaque opération est journalisée dans l'audit.
- Une réservation gratuite, déjà annulée, déjà embarquée ou déjà remboursée ne peut pas être remboursée.

## Billets, rapports et notifications

- Le billet PDF est une page horizontale de 200 × 82 mm, avec QR signé HMAC-SHA256. Un QR valide peut embarquer une réservation payée une seule fois.
- L'administrateur peut créer un rapport PDF journalier ou hebdomadaire à partir des agrégats du tableau de bord, et exporter le détail en CSV. Les rapports sont enregistrés sous `%LOCALAPPDATA%\\IsshinAsshina\\Reports`.
- L'administrateur peut également exporter un CSV journalier ou hebdomadaire des revenus par jour et des ventes par classe. Ces exports sont agrégés et n'incluent aucun nom de passager.
- Les rapports incluent les ventes par trajet, les annulations et les remboursements. Les manifestes de départ CSV nominatifs ne sont accessibles qu'aux rôles autorisés et sont générés sur demande dans le dossier Documents du poste.
- Le rapport exclut les données nominatives et présente les indicateurs, ventes par classe et trajet ainsi que les alertes opérationnelles. Le rapport quotidien IA est aussi exportable en PDF A4 aux couleurs d'Isshin Asshina, avec une chronologie des rubriques; le PDF exporté et celui envoyé automatiquement aux administrateurs actifs ayant une adresse e-mail sont identiques.
- Les administrateurs peuvent consulter les 100 actions récentes du journal d'audit ; les accès sont limités par rôle et la chaîne reste vérifiable.
- Les administrateurs, caissiers et contrôleurs peuvent consulter les notifications opérationnelles des départs prévus dans les prochaines 24 heures ; elles affichent uniquement le trajet, le bus et les nombres de réservations payées ou à régulariser.
- La recherche d'historique passager est réservée aux administrateurs et caissiers, exige au moins deux caractères et renvoie au plus 100 voyages récents. Les noms chiffrés en base ne sont déchiffrés que côté serveur pour la comparaison.

Les notifications de départ sont internes à l'application : aucun rappel automatisé par courriel ou SMS n'est envoyé aux passagers. Un tel canal exige une collecte sécurisée des coordonnées et un consentement explicite et révocable, qui ne sont pas encore gérés.
