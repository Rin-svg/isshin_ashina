# Guide utilisateur

## Première ouverture et connexion

Lorsqu'aucun compte n'existe, l'écran de première configuration permet de créer le premier administrateur. Il choisit le nom d'utilisateur et un mot de passe d'au moins 12 caractères, puis se connecte depuis l'écran de connexion.

Une fois connecté, l'administrateur crée les comptes des employés dans « Gestion des comptes » et choisit leur rôle. Seul un administrateur connecté peut créer des comptes, y compris d'autres administrateurs. La création d'un compte ne demande pas de ressaisir le mot de passe de l'administrateur.

Le bouton « Déconnexion » ferme la session. Une session inactive expire automatiquement.

## Rôles

| Rôle | Actions disponibles |
|---|---|
| Administrateur | Gestion de la flotte, des comptes et des départs ; ventes, paiements et annulations ; validation d'embarquement ; rapports |
| Caissier | Vente de billets, consultation des départs et réservations, paiements, annulations et fidélité |
| Contrôleur | Consultation des réservations et validation des billets à l'embarquement |

Les services contrôlent aussi les autorisations : masquer un bouton ne constitue pas la seule protection.

## Préparer l'exploitation

L'administrateur peut ajouter des bus, indiquer leur capacité et leur état, renseigner l'échéance de maintenance, créer les trajets, ajouter les classes tarifaires et planifier les départs. Un bus indisponible ne peut pas être utilisé pour une vente.

Sur une base neuve, l'application ajoute des données de démonstration. Elles sont synthétiques et servent à illustrer le tableau de bord ; ne les confondez pas avec des ventes réelles.

## Vendre un billet

1. Dans la section des réservations, choisir le départ et la classe de voyage.
2. Saisir le nom du passager. Le bouton « Fidélité » affiche son profil calculé à partir de ses billets payés ou embarqués.
3. Sélectionner un siège libre sur le plan, puis choisir « Réserver le siège ».
4. Sélectionner la réservation et choisir « Marquer payé » après encaissement.
5. Choisir « Générer le billet PDF ». Le PDF est au format horizontal **200 × 82 mm**, et non sur une page A4.
6. Pour une réservation payée ou embarquée, saisir l'adresse du client dans « Envoyer la facture par courriel » et lancer l'envoi. La configuration SMTP doit être fournie par l'administrateur de l'installation ; un message confirme l'envoi ou signale l'échec.

Le tarif et la classe sont enregistrés comme instantané de vente. La remise de fidélité est calculée lors de la réservation.
Les factures sont en A4 et les informations légales doivent être complétées par l'agence. Voir [la configuration SMTP et les limites](factures-courriel.md).

## Contrôler l'embarquement

Un administrateur ou un contrôleur sélectionne le départ, puis scanne le QR code ou colle son contenu dans le champ de validation et choisit « Valider le billet et embarquer ». Seuls les billets signés, payés et associés au bon départ peuvent être validés ; un billet déjà embarqué est refusé.

La lecture du QR et l'impression doivent encore être essayées avec le matériel réellement utilisé par l'agence.

## Tableau de bord, rapports et assistant

Le tableau de bord présente les indicateurs disponibles, dont les départs à venir, le remplissage, les revenus selon le rôle, les alertes de maintenance et les anomalies de revenus. L'administrateur peut exporter un rapport HTML journalier (« Rapport 1 j ») ou hebdomadaire (« Rapport 7 j »).

L'assistant est facultatif et nécessite Ollama en cours d'exécution. Il reçoit des indicateurs agrégés ainsi que la question saisie ; n'y incluez aucune donnée personnelle. Ses réponses sont informatives et ne remplacent pas les contrôles métier.
