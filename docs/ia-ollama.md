# Assistant local Ollama

L'assistant est facultatif. L'application utilise uniquement l'API locale `http://127.0.0.1:11434`; aucune API cloud n'est appelée. Le modèle configuré par défaut est `llama3.2:1b`, adapté aux machines modestes.

## Installation

1. Installer Ollama depuis [ollama.com](https://ollama.com).
2. Télécharger le modèle : `ollama pull llama3.2:1b`.
3. Démarrer le serveur local : `ollama serve`.
4. Lancer Isshin Asshina et vérifier l'état affiché dans le panneau « Assistant IA ».

Le service Ollama doit être démarré avant la demande. S'il est absent ou arrêté, les indicateurs du tableau de bord restent disponibles. Après son démarrage, une nouvelle demande rétablit l'assistant sans redémarrer l'application.

## Données et protections

- Le contexte fourni par l'application contient uniquement les indicateurs agrégés ; il n'inclut ni nom de passager, ni siège, ni identifiant de réservation. La question saisie est aussi envoyée à Ollama local : ne saisissez aucune donnée personnelle.
- Le tarif et le nom de classe sont copiés sur la réservation lors de sa création afin que les revenus historiques ne changent pas après modification d'un tarif.
- Les ventes sont datées à l'encaissement. Une alerte statistique compare le revenu du jour à la moyenne et à l'écart-type des sept jours précédents (au moins trois jours avec ventes, période sélectionnée d'au moins huit jours) ; l'assistant reçoit le message agrégé de l'alerte pour l'expliquer.
- L'endpoint est fixé à `127.0.0.1`, les redirections HTTP sont désactivées et une URL externe n'est pas configurable.
- Les questions sont limitées à 1 000 caractères, les prompts à 8 Kio, les réponses à 16 Kio et les appels à un toutes les trois secondes. Les requêtes expirent après 12 secondes.
- L'application journalise les événements d'appel et les erreurs techniques, pas le texte de la question ou la réponse.
- Les réponses du modèle sont non fiables, informatives uniquement et ne peuvent pas lancer d'opération ni modifier les autorisations.

Le test automatisé couvre les indicateurs, l'endpoint local, la limite de requêtes et le mode dégradé. La vérification de la qualité des réponses avec Ollama installé reste une recette manuelle.
