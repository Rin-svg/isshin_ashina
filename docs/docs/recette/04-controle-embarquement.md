# Scénario 4 : contrôle à l'embarquement

**Rôle utilisé :** Contrôleur

| Cas | Action | Résultat attendu |
|---|---|---|
| Billet valide | Scanner ou saisir le code | Accepté, état « embarqué » |
| Deuxième scan | Scanner le même billet | Refusé : billet déjà utilisé |
| Billet inconnu | Saisir un code qui n'existe pas | Refusé : billet inconnu |
| Billet modifié | Changer un caractère du code | Refusé : billet falsifié |
| Mauvais départ | Scanner un billet d'un autre départ | Refusé : mauvais départ |

Chaque validation crée une entrée dans le journal d'audit.
