# Guide utilisateur

## Première ouverture et connexion

Lorsqu'aucun compte n'existe, l'écran de première configuration permet de créer le premier administrateur. Il choisit le nom d'utilisateur, son adresse e-mail et un mot de passe d'au moins 12 caractères, puis se connecte depuis l'écran de connexion.

Une fois connecté, l'administrateur peut créer des comptes, y compris d'autres administrateurs, et choisir pour chacun le rôle Administrateur, Caissier ou Contrôleur. La section « Gestion des comptes » permet aussi de consulter la liste, modifier le nom, l'adresse e-mail (facultative) et le rôle d'un autre compte, ainsi que définir un nouveau mot de passe facultatif. L'administrateur peut également modifier les informations de son propre compte, mais ne peut pas changer son propre rôle ni désactiver son compte.

La suppression désactive le compte et ferme ses sessions; son historique est conservé. Un compte désactivé peut être réactivé depuis la même liste. Le dernier compte administrateur actif ne peut ni être supprimé ni perdre son rôle. Un changement de rôle ou de mot de passe ferme les sessions de la personne concernée. Les mots de passe modifiés doivent contenir au moins 12 caractères.

Les comptes créés avant l'ajout du champ e-mail peuvent ne pas avoir d'adresse; renseignez-en une pour que leurs administrateurs reçoivent les rapports automatiques.

Le bouton « Déconnexion » ferme la session. Une session inactive expire automatiquement.

## Rôles

| Rôle | Actions disponibles |
|---|---|
| Administrateur | Gestion de la flotte, des comptes et des départs ; ventes, paiements, annulations et remboursements ; recherche d'historique ; validation d'embarquement ; rapports |
| Caissier | Vente de billets, consultation des départs et réservations, recherche d'historique, paiements, annulations, remboursements et fidélité |
| Contrôleur | Consultation des réservations et validation des billets à l'embarquement |

Les services contrôlent aussi les autorisations : masquer un bouton ne constitue pas la seule protection.

## Préparer l'exploitation

L'administrateur peut ajouter des bus, indiquer leur capacité et leur état, renseigner l'échéance de maintenance, créer les trajets, ajouter les classes tarifaires et planifier les départs. Une classe peut recevoir une promotion de 1 à 90 %, avec dates locales `AAAA-MM-JJ HH:mm` (début inclus, fin exclue). Un bus indisponible ne peut pas être utilisé pour une vente.

Les boutons « Actualiser » rechargent les données depuis le serveur dans le tableau de bord, la flotte et les horaires, les réservations et la gestion des comptes. Dans la flotte, cette action met à jour les bus, trajets, classes et départs. Le journal d'audit et la recherche d'historique ont leurs propres actions de chargement.

Sur une base neuve, l'application ajoute des données de démonstration. Elles sont synthétiques et servent à illustrer le tableau de bord ; ne les confondez pas avec des ventes réelles.

## Vendre un billet

1. Dans la section des réservations, choisir un départ planifié et la classe de voyage. Pour afficher un bus lié à un nouveau trajet, l'administrateur doit d'abord planifier le départ avec le bus, le trajet et la date/heure.
2. Dans « Plan du bus en 3D », cliquer sur « Actualiser » pour recharger les départs et le plan du départ sélectionné si celui-ci vient d'être créé ou si les places ont changé.
3. Saisir le nom du passager. Le bouton « Fidélité » affiche son profil calculé à partir de ses billets payés ou embarqués.
4. Sélectionner un siège libre sur le plan, puis choisir « Réserver le siège ».
5. Sélectionner la réservation, saisir le montant reçu, choisir le mode de paiement puis « Enregistrer le paiement ». Plusieurs paiements sont possibles ; le billet passe à payé lorsque le solde est réglé. « Marquer payé » reste un raccourci pour encaisser le solde en espèces.
6. Choisir « Générer le billet PDF ». Le PDF est au format horizontal **200 × 82 mm**, et non sur une page A4.
7. Pour une réservation payée ou embarquée, saisir l'adresse du client dans « Envoyer la facture par courriel » et lancer l'envoi. La configuration SMTP doit être fournie par l'administrateur de l'installation ; un message confirme l'envoi ou signale l'échec.

Le tarif et la classe sont enregistrés comme instantané de vente. Une promotion active est appliquée avant la remise de fidélité.
Les factures sont en A4 et les informations légales doivent être complétées par l'agence. Voir [la configuration SMTP et les limites](factures-courriel.md).

## Rechercher un passager et rembourser

Les administrateurs et caissiers peuvent rechercher un passager par au moins deux caractères de son nom. Jusqu'à 100 voyages récents sont affichés, avec le trajet, le départ, le siège, l'état et le tarif. La recherche est effectuée sur le serveur après déchiffrement des noms ; les noms restent chiffrés dans la base.

Un remboursement partiel ou intégral est possible uniquement pour un billet payé, non embarqué et avant le départ, sans dépasser le montant encaissé restant. Le remboursement intégral annule le billet et libère le siège. Une annulation d'une réservation ayant reçu un acompte rembourse automatiquement les sommes encaissées.

Quand le départ est complet, le caissier peut ajouter un passager à la liste d'attente. Une place libérée est attribuée à la plus ancienne inscription, sous forme d'une nouvelle réservation à régler. Le manifeste (trajet, passagers, sièges et statuts) peut être exporté en CSV depuis la sélection du départ.

## Contrôler l'embarquement

Un administrateur ou un contrôleur sélectionne le départ, puis scanne le QR code avec un lecteur USB configuré comme clavier ou colle son contenu dans le champ de validation et choisit « Valider le billet et embarquer ». Seuls les billets signés, payés et associés au bon départ peuvent être validés ; un billet déjà embarqué est refusé.

La lecture du QR et l'impression doivent encore être essayées avec le matériel réellement utilisé par l'agence.

## Tableau de bord, rapports et assistant

Le tableau de bord présente les indicateurs disponibles, dont les départs à venir, le remplissage, les revenus selon le rôle, les alertes de maintenance et les anomalies de revenus. Le bouton « Actualiser » recharge les indicateurs et les notifications internes des prochaines 24 heures; celles-ci indiquent le trajet, le bus et les réservations payées ou à régulariser, sans contacter les passagers. L'administrateur peut exporter des rapports journaliers ou hebdomadaires de gestion en PDF, ainsi que les données détaillées au format CSV. Un rapport quotidien distinct, généré automatiquement par l'IA à partir de données agrégées, est présenté par rubriques; « Générer / actualiser » recharge ce rapport et « Exporter en PDF » en produit une version A4 mise en page, avec l'identité visuelle Isshin Asshina, des repères chronologiques et une présentation bleu et blanc. Le serveur envoie ce même PDF aux adresses e-mail des administrateurs actifs. L'envoi requiert une configuration SMTP sur le serveur; en cas d'échec, la tâche réessaie. Les rapports sont agrégés et n'incluent pas les noms. Les manifestes constituent un export nominatif distinct. L'administrateur peut également actualiser les 100 dernières entrées du journal d'audit dans la section flotte.

Les remboursements sont visibles par historique; les modifications des classes ne réécrivent pas les anciens prix de vente, qui restent conservés sur chaque réservation.

Ollama et le modèle `llama3.2:1b` doivent être installés et actifs localement sur chaque poste qui exécute Isshin ; l'application refuse de démarrer s'ils manquent. L'assistant reçoit des indicateurs agrégés ainsi que la question saisie ; n'y incluez aucune donnée personnelle. Ses réponses sont informatives et ne remplacent pas les contrôles métier.
