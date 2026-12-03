# Scénario 5 : droits des rôles

| Rôle | Doit voir | Ne doit pas voir |
|---|---|---|
| Administrateur | Tous les écrans, dont l'administration | Rien d'interdit |
| Caissier | Vente de billets | Administration |
| Contrôleur | Contrôle d'embarquement uniquement | Vente, administration |

**Vérifications :**
1. Se connecter avec chaque rôle et comparer les menus au tableau.
2. Tester une connexion avec un mauvais mot de passe : le message ne doit pas préciser si l'utilisateur existe.
3. Rester inactif : la session doit expirer.
