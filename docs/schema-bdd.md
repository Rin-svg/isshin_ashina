# Schéma de la base de données

## Moteur et déploiement

Le moteur actuel est SQLite, destiné à une installation locale sur un seul poste. Le fichier de base n'est pas à placer sur un partage réseau ni à ouvrir simultanément depuis plusieurs postes. SQLite assure l'unicité d'une réservation dans la même base ; il ne fournit pas un service central pour plusieurs caisses. Le déploiement multi-poste devra être décidé avant la mise en service et testé avec un moteur serveur adapté.

## Tables

| Table | Rôle | Contraintes principales |
|---|---|---|
| `Buses` | Flotte, immatriculation, capacité, disponibilité | Immatriculation unique ; capacité de 4 à 100 ; état défini |
| `TravelClasses` | Classe et tarif de base | Nom unique sans distinction de casse ; tarif positif ou nul |
| `Routes` | Villes de départ et d'arrivée, durée | Couple origine-destination unique sans distinction de casse ; villes différentes ; durée de 1 à 2 880 minutes |
| `Departures` | Route, bus et horaires UTC | Clés étrangères restrictives ; arrivée après départ ; index bus/heure |
| `Reservations` | Place, passager, date et état | Clé étrangère restrictive ; siège unique par départ tant que la réservation n'est pas annulée |
| `Users` | Nom de connexion, empreinte du mot de passe, rôle, activation et compteurs de verrouillage | Nom d'utilisateur unique sans distinction de casse ; aucun mot de passe en clair ; rôle et compteur bornés |

L'index unique partiel `IX_Reservations_DepartureId_SeatNumber` exclut uniquement l'état `Cancelled`. Il est la protection finale contre la double attribution d'un siège : une vérification préalable dans l'interface ne la remplace pas.

## Migrations et données d'exemple

Les migrations EF Core sont dans `src/IsshinAsshina.Infrastructure/Persistence/Migrations`. `DatabaseInitializer` applique les migrations et insère des exemples si les tables correspondantes sont vides : 5 bus, 3 classes, 6 trajets et des départs sur 7 jours. Aucun compte de connexion par défaut n'est créé.

Les données d'exemple ne contiennent aucun utilisateur. Au premier lancement interactif, l'écran de configuration demande la création d'un compte administrateur avec un mot de passe choisi par l'utilisateur ; aucun mot de passe par défaut n'est créé.
