# Assistant local Ollama

Ollama est obligatoire sur chaque ordinateur qui exécute Isshin. Au démarrage, l'application vérifie que le service local répond et que le modèle `llama3.2:1b` est installé ; sinon, elle refuse de démarrer. L'application utilise uniquement l'API locale `http://127.0.0.1:11434` et n'appelle aucune API cloud.

## Installations

1. Installer Ollama depuis [ollama.com](https://ollama.com) sur chaque poste client et sur le poste WampServer qui héberge l'API.
2. Télécharger le modèle sur chaque poste : `ollama pull llama3.2:1b`.
3. Vérifier le modèle : `ollama list`.
4. Laisser Ollama démarré sous le compte Windows qui exécute le client ou l'API. Si Ollama ne démarre pas automatiquement, lancer `ollama serve`.
5. Exécuter le paquet `Install-IsshinClient.ps1` puis lancer Isshin. L'installateur et l'application vérifient tous deux le service et le modèle local.

Chaque client utilise exclusivement son Ollama local pour l'assistant interactif. Sur le poste WampServer, l'API utilise son Ollama local pour générer automatiquement un rapport quotidien à partir des indicateurs de la journée précédente. Le traitement serveur réessaie toutes les 15 minutes si Ollama ou le modèle requis est indisponible ; un administrateur peut également relancer la génération depuis le tableau de bord. Aucun client ne se connecte à l'Ollama d'un autre poste et le modèle n'est pas téléchargé automatiquement.

## Données et protections

- Le contexte fourni par l'application contient uniquement les indicateurs agrégés ; il n'inclut ni nom de passager, ni siège, ni identifiant de réservation. La question saisie est aussi envoyée à Ollama local : ne saisissez aucune donnée personnelle.
- Le tarif et le nom de classe sont copiés sur la réservation lors de sa création afin que les revenus historiques ne changent pas après modification d'un tarif.
- Les ventes sont datées à l'encaissement. Une alerte statistique compare le revenu du jour à la moyenne et à l'écart-type des sept jours précédents (au moins trois jours avec ventes, période sélectionnée d'au moins huit jours) ; l'assistant reçoit le message agrégé de l'alerte pour l'expliquer.
- Le tableau de bord signale les départs du lendemain remplis à moins de 50 % et les bus dont la maintenance est prévue dans les 30 jours. Les dates de maintenance sont gérées depuis l'administration de la flotte.
- Sur une base neuve sans compte ni réservation, l'initialiseur ajoute 90 jours de départs et ventes synthétiques pour illustrer l'historique ; les réservations utilisent un libellé générique et ne contiennent aucune identité réelle. Cet ajout est idempotent et n'est pas appliqué à une base déjà configurée.
- L'endpoint est fixé à `127.0.0.1`, les redirections HTTP sont désactivées et une URL externe n'est pas configurable.
- Les questions sont limitées à 1 000 caractères, les prompts à 8 Kio, les réponses à 16 Kio et les appels à un toutes les trois secondes. L'assistant interactif expire après 12 secondes ; le rapport planifié dispose de 90 secondes pour permettre le chargement du modèle.
- L'application journalise les événements d'appel et les erreurs techniques, pas le texte de la question ou la réponse.
- Les réponses du modèle sont non fiables, informatives uniquement et ne peuvent pas lancer d'opération ni modifier les autorisations.
- Le rapport quotidien est sauvegardé dans MariaDB, consultable par les administrateurs et ne contient que des agrégats (revenus, départs, réservations, annulations, remboursements et ventes par classe/trajet), sans identité de passager.

Les tests automatisés couvrent les indicateurs, les alertes, l'endpoint local, la limite de requêtes et le mode dégradé. Un essai manuel avec `llama3.2:1b` a correctement restitué un taux d'occupation fourni dans les indicateurs ; les autres formulations et la fiabilité générale restent à vérifier manuellement.
