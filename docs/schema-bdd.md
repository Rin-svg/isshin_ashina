# Schéma de la base de données

## Moteur et déploiement

Le déploiement réseau utilise MariaDB sur le poste WampServer et le projet `IsshinAsshina.Server` comme API centrale. Les clients WPF n'accèdent jamais au port MariaDB. Le serveur applique les règles métier, chiffre les noms des passagers et garde les clés DPAPI ; les clients s'authentifient auprès de l'API avec un jeton temporaire. L'API doit être accessible en HTTPS depuis le réseau local uniquement.

SQLite reste utilisé dans les tests et par les migrations EF Core historiques. Le serveur MariaDB crée son schéma depuis le modèle EF Core au premier lancement (`EnsureCreated`) et initialise les données d'exemple ; il ne rejoue pas les migrations SQLite. Toute évolution future du schéma MariaDB nécessite une migration serveur dédiée.

## Tables

| Table | Rôle | Contraintes principales |
|---|---|---|
| `Buses` | Flotte, immatriculation, capacité, disponibilité | Immatriculation unique ; capacité de 4 à 100 ; état défini |
| `TravelClasses` | Classe, tarif de base et promotion datée | Nom unique sans distinction de casse ; tarif positif ou nul ; promotion facultative de 1 à 90 % |
| `Routes` | Villes de départ et d'arrivée, durée | Couple origine-destination unique sans distinction de casse ; villes différentes ; durée de 1 à 2 880 minutes |
| `Departures` | Route, bus et horaires UTC | Clés étrangères restrictives ; arrivée après départ ; index bus/heure |
| `Reservations` | Place, passager, dates et état | Clé étrangère restrictive ; siège unique par départ tant que la réservation n'est pas annulée |
| `ReservationPayments` | Paiements partiels ou complets et mode d'encaissement | Montant positif ; clé étrangère restrictive ; index par réservation/date |
| `ReservationRefunds` | Cumul des remboursements partiels ou intégraux | Une ligne par réservation, montant cumulé positif |
| `ReservationRefundTransactions` | Chaque opération de remboursement séparément | Montant positif ; clé étrangère restrictive ; index par réservation/date |
| `DepartureWaitlistEntries` | File FIFO des passagers en attente et attribution éventuelle | Clé étrangère restrictive ; index départ/date |
| `DailyAiReports` | Synthèse IA quotidienne à partir de métriques agrégées | Une ligne par date ; contenu sans identité de passager ; date d'envoi courriel facultative |
| `Users` | Nom de connexion, e-mail, empreinte du mot de passe, rôle, activation et compteurs de verrouillage | Nom d'utilisateur unique sans distinction de casse ; e-mail facultatif pour compatibilité historique, obligatoire à la création ; aucun mot de passe en clair |
| `AuditLogEntries` | Événements d'authentification et de réservation reliés par une chaîne SHA-256 | Hash de l'entrée précédente unique ; l'identifiant d'acteur n'est pas une FK afin de conserver l'historique |

L'index unique partiel SQLite `IX_Reservations_DepartureId_SeatNumber` exclut uniquement l'état `Cancelled`. Sur MariaDB, l'index unique `IX_Reservations_ActiveSeat` porte sur le départ, le siège et une clé nullable `ActiveSeatKey`, mise à jour par le contexte EF Core à chaque sauvegarde (NULL si annulée). Il protège de la même façon contre les doubles réservations concurrentes, sans dépendre des colonnes générées dont la syntaxe varie entre MySQL et MariaDB.

Les réservations enregistrent `TravelClassName`, `FareAmount`, `TotalPaidAmount`, `PaidAtUtc` et `CancelledAtUtc` comme instantané de vente et d'état. `PassengerName` est chiffré par AES-GCM au moyen d'un convertisseur EF Core ; les lignes en clair d'une base existante sont rechiffrées par `DatabaseInitializer` au démarrage. Les noms de la liste d'attente sont protégés de la même façon. Les paiements, remboursements et promotions tarifaires sont datés; chaque remboursement est conservé séparément et les anciens prix restent lisibles sur chaque réservation. La clé de données est protégée par DPAPI `CurrentUser` sur le compte Windows du serveur, séparément de la base. Les clés de signature des billets et d'intégrité du journal sont également conservées uniquement sur le serveur. Les points de fidélité sont calculés depuis les réservations payées ou embarquées, sans table ni compte client ; la comparaison de noms est effectuée en mémoire après déchiffrement. Les rapports agrégés ne contiennent pas de données nominatives, à l'exception du manifeste nominatif explicitement exporté par un employé autorisé. La chaîne d'audit permet de détecter les altérations partielles, mais pas la réécriture complète de la base par un attaquant ayant accès au serveur et à ses clés.

## Migrations et données d'exemple

Les migrations EF Core sont dans `src/IsshinAsshina.Infrastructure/Persistence/Migrations`. Pour SQLite, `DatabaseInitializer` applique les migrations. Le serveur MariaDB crée le schéma initial avec `EnsureCreated`; pour les bases existantes, il ajoute de manière idempotente les tables de remboursements, transactions de remboursement, paiements, liste d'attente et `DailyAiReports`, ainsi que les colonnes de suivi, de promotion, d'adresse e-mail des comptes et d'état d'envoi des rapports. Avant de créer les nouvelles clés étrangères et d'activer les opérations transactionnelles, il convertit au besoin `Departures` et `Reservations` en InnoDB. Sauvegarder la base avant cette évolution. Il insère ensuite les données d'exemple si les tables sont vides : 5 bus, les classes de billetterie, 6 trajets et des départs sur 7 jours. Aucun compte de connexion par défaut n'est créé.

Les données d'exemple ne contiennent aucun utilisateur. Au premier lancement interactif, l'écran de configuration demande la création d'un compte administrateur avec son adresse e-mail et un mot de passe choisi par l'utilisateur ; aucun mot de passe par défaut n'est créé.
