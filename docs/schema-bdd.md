# Schéma de la base de données

## Moteur et déploiement

Le déploiement réseau utilise MariaDB sur le poste WampServer et le projet `IsshinAsshina.Server` comme API centrale. Les clients WPF n'accèdent jamais au port MariaDB. Le serveur applique les règles métier, chiffre les noms des passagers et garde les clés DPAPI ; les clients s'authentifient auprès de l'API avec un jeton temporaire. L'API doit être accessible en HTTPS depuis le réseau local uniquement.

SQLite reste utilisé dans les tests et par les migrations EF Core historiques. Le serveur MariaDB crée son schéma depuis le modèle EF Core au premier lancement (`EnsureCreated`) et initialise les données d'exemple ; il ne rejoue pas les migrations SQLite. Toute évolution future du schéma MariaDB nécessite une migration serveur dédiée.

## Tables

| Table | Rôle | Contraintes principales |
|---|---|---|
| `Buses` | Flotte, immatriculation, capacité, disponibilité | Immatriculation unique ; capacité de 4 à 100 ; état défini |
| `TravelClasses` | Classe et tarif de base | Nom unique sans distinction de casse ; tarif positif ou nul |
| `Routes` | Villes de départ et d'arrivée, durée | Couple origine-destination unique sans distinction de casse ; villes différentes ; durée de 1 à 2 880 minutes |
| `Departures` | Route, bus et horaires UTC | Clés étrangères restrictives ; arrivée après départ ; index bus/heure |
| `Reservations` | Place, passager, date et état | Clé étrangère restrictive ; siège unique par départ tant que la réservation n'est pas annulée |
| `ReservationRefunds` | Remboursement intégral d'une réservation | Une seule écriture par réservation ; montant positif ; créé automatiquement au démarrage pour les bases MariaDB existantes |
| `Users` | Nom de connexion, empreinte du mot de passe, rôle, activation et compteurs de verrouillage | Nom d'utilisateur unique sans distinction de casse ; aucun mot de passe en clair ; rôle et compteur bornés |
| `AuditLogEntries` | Événements d'authentification et de réservation reliés par une chaîne SHA-256 | Hash de l'entrée précédente unique ; l'identifiant d'acteur n'est pas une FK afin de conserver l'historique |

L'index unique partiel SQLite `IX_Reservations_DepartureId_SeatNumber` exclut uniquement l'état `Cancelled`. Sur MariaDB, l'index unique `IX_Reservations_ActiveSeat` porte sur le départ, le siège et une clé nullable `ActiveSeatKey`, mise à jour par le contexte EF Core à chaque sauvegarde (NULL si annulée). Il protège de la même façon contre les doubles réservations concurrentes, sans dépendre des colonnes générées dont la syntaxe varie entre MySQL et MariaDB.

Les réservations enregistrent `TravelClassName`, `FareAmount` et `PaidAtUtc` comme instantané de vente. `PassengerName` est chiffré par AES-GCM au moyen d'un convertisseur EF Core ; les lignes en clair d'une base existante sont rechiffrées par `DatabaseInitializer` au démarrage. La clé est protégée par DPAPI `CurrentUser` sur le compte Windows du serveur, séparément de la base. Les clés de signature des billets et d'intégrité du journal sont également conservées uniquement sur le serveur. Les points de fidélité sont calculés depuis les réservations payées ou embarquées, sans table ni compte client ; la comparaison de noms est effectuée en mémoire après déchiffrement. Les remboursements intégraux sont conservés dans `ReservationRefunds` et journalisés. Les rapports HTML et CSV sont des fichiers dérivés des agrégats, sans données nominatives. La chaîne d'audit permet de détecter les altérations partielles, mais pas la réécriture complète de la base par un attaquant ayant accès au serveur et à ses clés.

## Migrations et données d'exemple

Les migrations EF Core sont dans `src/IsshinAsshina.Infrastructure/Persistence/Migrations`. Pour SQLite, `DatabaseInitializer` applique les migrations. Le serveur MariaDB crée le schéma initial avec `EnsureCreated`; pour les bases existantes, il ajoute la table `ReservationRefunds` de manière idempotente, puis insère les données d'exemple si les tables sont vides : 5 bus, les classes de billetterie, 6 trajets et des départs sur 7 jours. Aucun compte de connexion par défaut n'est créé.

Les données d'exemple ne contiennent aucun utilisateur. Au premier lancement interactif, l'écran de configuration demande la création d'un compte administrateur avec un mot de passe choisi par l'utilisateur ; aucun mot de passe par défaut n'est créé.
