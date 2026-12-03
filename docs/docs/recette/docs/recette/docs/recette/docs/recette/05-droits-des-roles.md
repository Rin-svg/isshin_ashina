# Scénario 3 : annulation d'un billet

**Rôle utilisé :** Caissier

1. Vendre un billet (voir scénario 1).
2. Ouvrir ce billet et demander l'annulation.
3. Confirmer.

**Résultat attendu :**
- L'état du billet passe à « annulé ».
- Le siège redevient libre sur le plan.
- Une entrée d'audit est créée.

**Cas d'erreur :** annuler un billet déjà embarqué doit être refusé avec un message clair.
