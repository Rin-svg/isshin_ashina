# Isshin Asshina — Gestion d'agence de transport de voyageurs

Application de bureau Windows (C# / .NET 10 LTS / WPF) pour gérer une agence de transport : flotte, classes, horaires, réservations, plan de sièges 3D, billet PDF horizontal de 200 × 82 mm avec QR signé, tableau de bord et assistant IA local (Ollama).

> **Ce README est le document de référence de l'équipe.** Il explique (1) quoi construire et dans quel ordre (jalons), (2) qui fait quoi, (3) comment travailler ensemble sur GitHub sans se marcher dessus. À lire en entier avant la première ligne de code.

> **État actuel :** le socle SQLite, l'authentification avec rôles, la gestion de flotte et d'horaires, les réservations avec contrainte anti-doublon, le tableau de bord et l'assistant Ollama local sont présents. Le billet est un PDF d'une page de 200 × 82 mm; son QR porte une signature HMAC dont la clé est protégée par DPAPI sur Windows, et le contrôle peut valider l'embarquement. Les tests de réservation concurrente couvrent deux contextes SQLite locaux. Le tableau de bord signale les départs sous-remplis, la maintenance à venir et les écarts de revenus; la fidélité attribue des points et applique des remises; l'administrateur peut exporter un rapport HTML journalier ou hebdomadaire. Les connexions et le cycle de vie des réservations alimentent un audit chaîné dont les entrées sont authentifiées par HMAC avec une clé DPAPI; sa chaîne et ses signatures sont vérifiées au démarrage, et l'historique antérieur est authentifié après vérification de sa chaîne existante. Les noms des passagers sont chiffrés par AES-GCM avec une clé protégée par DPAPI, et les anciens noms en clair sont chiffrés au démarrage. Les trajets prennent en charge les coordonnées GPS des arrêts et les liens d'itinéraire Google Maps; les offres de billets configurent catégorie et franchise bagage, instantanées sur la réservation. Une facture PDF peut être générée et envoyée par SMTP pour une réservation payée ou embarquée. Le build Release passe sans avertissement et les 116 tests Core, Infrastructure et App réussissent. Le démarrage de la publication a réussi avec un dossier utilisateur isolé sur le poste de développement; ce test ne remplace pas l'installation sur une machine vierge. La revue de sécurité a relevé deux problèmes de sévérité moyenne — double validation concurrente d'un billet et exposition du tarif aux contrôleurs — corrigés et couverts par des tests; voir [`SECURITY-REVIEW.md`](SECURITY-REVIEW.md). L'authentification HMAC réduit le risque de réécriture de la base seule, mais ne détecte pas le rollback/suppression de l'historique et ne protège pas contre un attaquant ayant le même compte Windows; une ancre externe reste nécessaire pour ces scénarios. La recette SMTP réelle, l'installation sur machine vierge, la restauration de sauvegarde et les tests sur matériel réel restent à faire : le projet n'est pas qualifié pour la production ni pour plusieurs postes simultanés.
>
> **Jalon J1 — terminé pour M1 et M2 :** migrations, données d'exemple, services de flotte et d'horaires, première configuration administrateur, hachage PBKDF2-SHA512, verrouillage progressif, sessions avec expiration et politique centralisée des rôles sont implémentés et testés.

---

## Sommaire

1. [Vue d'ensemble technique](#1-vue-densemble-technique)
2. [L'équipe et la répartition des rôles](#2-léquipe-et-la-répartition-des-rôles)
3. [Les jalons (J0 à J6)](#3-les-jalons-j0-à-j6)
4. [Comment travailler sur GitHub](#4-comment-travailler-sur-github)
5. [Règles de code et définition de « terminé »](#5-règles-de-code-et-définition-de--terminé-)
6. [Installation et commandes](#6-installation-et-commandes)
7. [Contrats entre modules](#7-contrats-entre-modules-pour-travailler-en-parallèle)
8. [Fonctionnalités originales retenues](#8-fonctionnalités-originales-retenues)
9. [Communication et réunions](#9-communication-et-réunions)

---

## 1. Vue d'ensemble technique

| Sujet | Choix | Raison |
|---|---|---|
| Plateforme | **.NET 10 (LTS)** | Version LTS actuelle (.NET 8 et 9 ne sont plus supportés). |
| Interface | **WPF** (`net10.0-windows`) + **MVVM** | Meilleur compromis pour une appli de gestion Windows animée avec 3D native (`Viewport3D`). |
| 3D | `HelixToolkit.Wpf` (ou `Viewport3D` natif) | Visualisation du bus et des sièges sans moteur de jeu. |
| Graphiques | `LiveChartsCore.SkiaSharpView.WPF` | Graphiques interactifs et animés. |
| Base de données | **SQLite** + **EF Core** avec migrations | Locale, simple à déployer, requêtes paramétrées par construction. |
| QR code | `QRCoder` | Génération locale, sans service externe. |
| MVVM / DI | `CommunityToolkit.Mvvm` + `Microsoft.Extensions.Hosting` | Standard, peu de code répétitif. |
| Journalisation | `Serilog` (fichier) | Détails techniques dans les logs, jamais dans les messages à l'utilisateur. |
| IA locale | **Ollama** via API HTTP `http://localhost:11434` | Aucun cloud ; l'appli reste utilisable si Ollama est absent. |
| Tests | `xUnit` + `NSubstitute` | Tests de la logique critique (places, tarifs, sécurité). |

> ⚠️ **WPF ne fonctionne que sous Windows.** Un membre sous macOS/Linux peut compiler et tester `Core` et `Infrastructure` (ils visent `net10.0`), mais pas lancer l'interface. Prévoir une machine Windows pour les membres UI (M4).

> **Déploiement et SQLite :** SQLite stocke un fichier local ; ne placez pas ce fichier sur un partage réseau et ne l'ouvrez pas depuis plusieurs postes. Le scénario multi-poste doit être décidé au J0 : il faudra un service central et une base serveur (ou une autre architecture explicitement testée) pour garantir l'absence de double réservation entre postes. La concurrence SQLite décrite plus bas concerne une même base locale.

### Architecture en couches

```
IsshinAsshina.sln
├── src/
│   ├── IsshinAsshina.Core/            # net10.0 — Domaine + règles métier + interfaces (AUCUNE dépendance UI/BDD)
│   │   ├── Domain/                    #   Entités : Bus, ClasseVoyage, Trajet, Depart, Billet, Utilisateur...
│   │   ├── Services/                  #   Attribution des places, tarification, fidélité
│   │   └── Abstractions/              #   Interfaces (contrats) : IAuthService, IBilletService, IAssistantIa...
│   ├── IsshinAsshina.Infrastructure/  # net10.0 — Implémentations techniques
│   │   ├── Persistence/               #   DbContext, configurations, migrations, données d'exemple
│   │   ├── Security/                  #   Hachage, verrouillage, chiffrement, audit, signature des billets
│   │   ├── Tickets/                   #   QR code signé, billet PDF 200 × 82 mm
│   │   └── Ai/                        #   Client Ollama
│   └── IsshinAsshina.App/             # net10.0-windows — WPF, MVVM, vues, 3D, animations
│       ├── Views/  ViewModels/  Controls/  Themes/  Assets/
│       └── Program/App.xaml.cs        #   Composition racine (injection de dépendances)
├── tests/
│   ├── IsshinAsshina.Core.Tests/
│   ├── IsshinAsshina.Infrastructure.Tests/
│   └── IsshinAsshina.App.Tests/       # ViewModels uniquement
├── docs/                              # Schéma BDD, décisions d'architecture (ADR), captures
├── .github/
│   ├── workflows/ci.yml
│   ├── pull_request_template.md
│   └── CODEOWNERS
├── Directory.Build.props              # Nullabilité, analyseurs, avertissements bloquants
├── .editorconfig
├── .gitignore
└── README.md
```

**Règle d'or : la logique ne vit jamais dans une fenêtre.** Le code-behind ne contient que le transfert d'événements et de saisies sensibles (comme les contrôles `PasswordBox`) vers un ViewModel. Tout le reste est dans `Core` ou un ViewModel, parce que seul ce code est testable automatiquement.

Les décisions et règles métier détaillées sont documentées dans [`docs/schema-bdd.md`](docs/schema-bdd.md), [`docs/regles-metier.md`](docs/regles-metier.md), [`docs/securite.md`](docs/securite.md), [GPS et Google Maps](docs/gps-google-maps.md), [catégories et bagages](docs/classes-billets.md) et [factures par courriel](docs/factures-courriel.md).

---

## 2. L'équipe et la répartition des rôles

> Remplacez les `Membre X` par vos noms et vos pseudos GitHub. Les rôles sont conçus pour que **chacun possède un périmètre de fichiers distinct**, ce qui limite fortement les conflits Git.

| Rôle | Membre | Pseudo GitHub | Responsabilité principale | Dossiers possédés |
|---|---|---|---|---|
| **M1 — Chef de projet & Données** | *Membre 1* | `@pseudo1` | Squelette, base de données, migrations, flotte/classes/horaires, CI, intégration, release | `Core/Domain`, `Infrastructure/Persistence`, `.github/`, `docs/` |
| **M2 — Sécurité** | *Membre 2* | `@pseudo2` | Authentification, rôles, verrouillage, chiffrement, audit, signature des billets, durcissement | `Infrastructure/Security`, `Core/Abstractions/Security*` |
| **M3 — Réservations & Billets** | *Membre 3* | `@pseudo3` | Attribution des places (anti-double réservation), tarification, billet PDF 200 × 82 mm, QR, validation à l'embarquement, fidélité | `Core/Services`, `Infrastructure/Tickets` |
| **M4 — UI/UX & 3D** | *Membre 4* | `@pseudo4` | Coque de l'appli, splash animé, transitions, thème, plan 3D du bus, sélection visuelle des sièges, écrans de gestion | `App/` (Views, Controls, Themes, Assets) |
| **M5 — Dashboard & IA** | *Membre 5* | `@pseudo5` | Indicateurs, graphiques, client Ollama, analyses en langage naturel, anomalies, alertes intelligentes | `Infrastructure/Ai`, `App/ViewModels/Dashboard*`, `Core/Services/Analytics*` |

**Chacun est aussi relecteur** : M1 relit M2, M2 relit M3, M3 relit M4, M4 relit M5, M5 relit M1 (relecture croisée en anneau). Pour les changements qui touchent plusieurs périmètres, le propriétaire du dossier modifié doit être relecteur.

### Matrice des responsabilités par fonctionnalité

`R` = réalise · `C` = consulté avant arbitrage · `V` = valide (relecture) · case vide = non impliqué. Le responsable `R` sollicite les personnes marquées `C`, prend en compte leur retour et résume l'arbitrage dans la PR; `C` ne signifie pas une responsabilité de réalisation. Chaque ligne indique un relecteur principal, conformément à la relecture croisée en anneau décrite ci-dessus.

| Fonctionnalité | M1 | M2 | M3 | M4 | M5 |
|---|:-:|:-:|:-:|:-:|:-:|
| Gestion de la flotte (bus, état, maintenance) | **R** | C (rôles et accès) | | R (écran) | V |
| Classes de voyage et tarification | R (données) | V | **R** (calcul) | R (écran) | |
| Horaires, trajets, départs, affectation bus | **R** | | C (impact sur réservations et billets) | R (écran) | V |
| Coordonnées GPS et liens d'itinéraire Google Maps | **R** (données) | | C (impact sur le parcours de réservation) | R (écran) | V |
| Attribution des places (concurrence) | R (schéma) | V | **R** | R (écran + 3D) | |
| Catégories de billets et franchises bagages | R (données) | V | **R** (tarification) | R (écran) | |
| Billets 200 × 82 mm, QR, validation | V | **R** (signature) | **R** | R (aperçu) | |
| Factures PDF et envoi par courriel (SMTP) | | V (sécurité SMTP) | **R** (service) | R (écran) | |
| Authentification, rôles et audit | V | **R** | | R (écran connexion) | |
| Dashboard et graphiques | | | | V (coque) | **R** |
| IA locale Ollama | | C (confidentialité et données transmises) | | V | **R** |
| Interface animée, splash, 3D | | | V | **R** | |
| Fidélité | | V | **R** | R (écran) | |
| Alertes intelligentes | C (fiabilité et définition des données métier) | | | V (affichage) | **R** |
| Rapports automatiques | **R** | | | R (écran) | V (données) |

---

## 3. Les jalons (J0 à J6)

Les durées sont **indicatives** (à ajuster selon votre calendrier). Un jalon est terminé uniquement quand **tous ses critères de validation sont cochés** et que `main` compile et passe les tests. Créez un *Milestone* GitHub par jalon (voir §4.6).

```
J0 Fondations ──► J1 Socle ──► J2 Réservation ──► J3 Interface + 3D ──► J4 Dashboard + IA ──► J5 Originalité + Sécurité ──► J6 Release
 (≈ 1 sem.)       (≈ 2 sem.)    (≈ 2 sem.)         (≈ 2–3 sem.)          (≈ 2 sem.)            (≈ 2 sem.)                    (≈ 1–2 sem.)
```

### J0 — Fondations *(tout le monde, piloté par M1)*

**But : un dépôt propre où chacun peut travailler en parallèle dès le jalon suivant.**

| Qui | Tâches |
|---|---|
| **M1** | Créer la solution et les 3 projets + 3 projets de tests. Ajouter `Directory.Build.props`, `.editorconfig`, `.gitignore` (.NET). Configurer la **protection de `main`**, `ci.yml`, `CODEOWNERS`, modèle de PR, labels et milestones. Écrire le **schéma de base de données** (`docs/schema-bdd.md`) et trancher le scénario de déploiement multi-poste avant de figer SQLite. |
| **M1 + tous** | **Figer les contrats** (§7) : interfaces dans `Core/Abstractions` + implémentations *factices en mémoire* pour que M4 et M5 ne soient jamais bloqués. |
| **M2** | Rédiger `docs/securite.md` : modèle de menaces (5 menaces principales) et liste des mesures prévues. |
| **M3** | Rédiger `docs/regles-metier.md` : règles de tarification, états d'un billet (réservé, payé, embarqué, annulé), règles d'annulation. |
| **M4** | Maquettes papier/Figma de l'écran de connexion, de la coque et du plan des sièges. Choix du thème (couleurs, polices). |
| **M5** | Tester Ollama en local (`ollama run`), choisir le modèle, écrire `docs/ia-ollama.md`. |

✅ **Critères de validation**
- [ ] Après création de la solution, `git clone` + `dotnet build` fonctionnent sur la machine de chacun.
- [ ] La CI est verte sur `main`.
- [ ] Les interfaces de contrat sont publiées et les implémentations factices existent.
- [ ] Chaque membre a fait une première PR (même un simple ajout dans `docs/`) pour tester le circuit complet.

---

### J1 — Socle : données, métier, sécurité de base

**But : le cœur fonctionnel sans interface. Tout est testé par des tests unitaires.**

| Qui | Tâches |
|---|---|
| **M1** | Entités et `DbContext` EF Core : `Bus`, `PlanSieges`, `Siege`, `ClasseVoyage`, `Trajet`, `Depart`. **Première migration**. **Données d'exemple** (seed : 5 bus, 3 classes, 6 trajets, départs sur 7 jours). Services de gestion de la flotte (CRUD + état/maintenance), des classes et des départs avec **validations** (bus indisponible, chevauchement d'horaires). |
| **M2** | Hachage des mots de passe (**PBKDF2-SHA512 avec sel aléatoire**, ≥ 220 000 itérations, ou Argon2), **verrouillage progressif** après échecs (délais croissants), rôles `Administrateur` / `Caissier` / `Contrôleur`, politique de **moindre privilège** (attributs/politiques d'autorisation), service de session avec expiration. Création du premier administrateur au premier lancement. |
| **M3** | `ServiceTarification` (prix par classe, majorations, remises) en code pur et **testé**. Début de `ServiceAttributionPlaces` : modèle de verrouillage des places (algorithme + tests sur SQLite en mémoire, pas sur le fournisseur EF Core InMemory). |
| **M4** | Projet WPF : `Host` + injection de dépendances, thème, navigation entre vues, **écran de chargement animé (splash)**, écran de connexion branché sur `IAuthService` (factice puis réel). |
| **M5** | Client Ollama local avec délai d'attente, limitation de débit et dégradation propre ; premier tableau de bord branché sur les données SQLite. |

✅ **Critères de validation**
- [x] `dotnet ef database update` applique les migrations ; l'initialiseur idempotent ajoute les exemples, sans compte utilisateur par défaut.
- [x] Les classes de voyage peuvent être listées, créées, modifiées et supprimées ; les noms en double et les tarifs invalides sont refusés.
- [x] Connexion fonctionnelle (mauvais mot de passe → verrouillage progressif, messages sans fuite d'information).
- [x] Au premier démarrage, l'administrateur choisit ses propres identifiants ; aucun compte par défaut n'existe.
- [x] Une session inactive expire et peut être fermée explicitement.
- [x] Tests unitaires verts : tarification, hachage, verrouillage, validation des horaires.
- [x] Le splash s'affiche, la connexion s'ouvre, et l'application reste fluide.

---

### J2 — Réservation et billets *(cœur métier)*

**But : vendre un billet de bout en bout, sans doublon possible.**

| Qui | Tâches |
|---|---|
| **M3** | **Attribution des places** : transaction + **index unique partiel** `(DepartureId, SeatNumber)` sur les réservations actives. Test concurrent sur deux contextes SQLite locaux. Génération d'un billet PDF horizontal de **200 × 82 mm** (nom de l'agence, trajet, date/heure, bus, siège, tarif et QR signé). **Validation à l'embarquement** (billet inconnu, déjà utilisé, falsifié, mauvais départ). L'impression physique et le QR avec un lecteur réel restent à valider sur le matériel cible. |
| **M2** | **Signature des billets** (HMAC-SHA256 ou Ed25519) intégrée dans le QR, vérification côté contrôleur, rejet des doublons de scan. **Journal d'audit à altération détectable** (chaîne de hachage : chaque entrée contient le hash de la précédente). Chiffrement des données sensibles au repos (ex. identité du passager) via `AesGcm`, clés protégées par DPAPI. |
| **M1** | Migration pour `Billet`, `Reservation`, `JournalAudit`. Données d'exemple de billets. Revue d'intégration : cohérence entre les migrations de M2 et M3. |
| **M4** | Écran de **vente de billets** (choix du départ → choix de la classe → choix du siège sur un plan 2D provisoire → paiement → aperçu du billet). Écran de **contrôle d'embarquement** (saisie/scan du code). |
| **M5** | Brancher les indicateurs sur de vraies données (remplissage, revenus, départs du jour, classes les plus vendues) via requêtes paramétrées. |

✅ **Critères de validation**
- [x] Deux requêtes concurrentes sur deux contextes de la même base SQLite locale ne peuvent pas vendre le même siège. Cela ne couvre pas plusieurs postes.
- [x] Le PDF est une page de 200 × 82 mm ; la signature HMAC, l'état payé et les données de départ/siège sont contrôlés par le service d'embarquement.
- [x] Un deuxième embarquement du même billet est refusé avec message explicite.
- [x] Les ventes, annulations, validations d'embarquement et connexions sont journalisées dans une chaîne de hachage; un test détecte la modification d'une entrée.
- [x] Les noms des passagers sont chiffrés avec AES-GCM ; les anciennes lignes en clair sont rechiffrées au démarrage et couvertes par des tests.

---

### J3 — Interface moderne et 3D

**But : l'application devient belle, fluide et agréable. La logique ne change pas.**

| Qui | Tâches |
|---|---|
| **M4** | **Visualisation 3D du bus** (`Viewport3D`/Helix) : carrosserie simple, sièges 3D colorés selon l'état (libre, occupé, sélectionné), rotation/zoom à la souris, **sélection d'un siège en cliquant dessus** (liaison au ViewModel). Plans de sièges adaptés par classe (VIP : 2+1, Simple : 2+2). Transitions entre vues, animations d'interface, **chargement asynchrone pour ne jamais figer l'UI**. Écrans de gestion : flotte, classes, trajets, départs, utilisateurs. |
| **M3** | Corriger/ajouter ce qui manque côté logique pour l'UI (annulation, remplacement de siège, re-impression d'un billet). Tests des ViewModels de vente. |
| **M1** | Écrans-exemples de gestion (avec M4), gestion des erreurs globales (`DispatcherUnhandledException`, `TaskScheduler.UnobservedTaskException`) avec messages clairs. Revue de performance (requêtes lentes, `AsNoTracking`, index). |
| **M2** | Application des rôles dans l'interface (menus masqués, mais **toujours contrôlés côté service**). Revue sécurité de l'UI (aucune logique d'autorisation uniquement dans la vue). |
| **M5** | Maquette du panneau dashboard (cartes d'indicateurs, graphiques interactifs). |

✅ **Critères de validation**
- [ ] La fluidité du plan du bus reste à mesurer sur le matériel cible ; l'interface ne doit pas geler pendant les chargements.
- [x] Cliquer un siège disponible le sélectionne ; un siège occupé reste désactivé.
- [x] Un caissier ne voit pas l'administration ; un contrôleur n'accède qu'à l'embarquement (et le service refuse même si on contourne l'UI).
- [x] Toute l'interface métier est en français.

**Vérifications automatisées ajoutées :** le contrôle du plan désactive les sièges occupés, limite la sélection et respecte la capacité configurée; les ViewModels exposent les capacités prévues pour les rôles administrateur, caissier et contrôleur. Le clic dans la vue 3D, l'affichage effectif selon le rôle, la fluidité et l'accessibilité restent à vérifier manuellement.

---

### J4 — Dashboard et IA locale

**But : piloter l'agence avec des chiffres et une IA qui explique.**

| Qui | Tâches |
|---|---|
| **M5** | **Dashboard** : taux d'occupation des départs à venir, revenus encaissés, départs du jour, classes vendues ; historique graphique avec filtre par période/trajet et détection statistique d'écarts de revenus. Le tarif et la classe sont enregistrés à la réservation, l'heure de paiement à l'encaissement. **IA Ollama** : analyse en français des agrégats, sans identité de passager issue de la base ; endpoint limité à `127.0.0.1`, avec délai d'attente, limitation de débit et taille maximale. La question saisie est transmise au modèle local : ne pas y inclure de donnée personnelle. Le dashboard reste disponible hors ligne. Les réponses de l'IA sont informatives et ne déclenchent aucune action métier. |
| **M2** | Protection de l'appel à Ollama : URL forcée sur `localhost`/`127.0.0.1`, **limitation de débit**, taille maximale des requêtes/réponses, délai d'attente et audit des appels IA. Considérer les questions et réponses du modèle comme non fiables : elles ne déclenchent jamais d'action ni ne remplacent les contrôles d'accès. |
| **M4** | Intégration visuelle du dashboard (animations, transitions) et du panneau « Assistant IA ». |
| **M1** | Données d'exemple plus riches pour que les graphiques soient parlants (≈ 3 mois d'historique généré). |
| **M3** | Tests de cohérence des indicateurs (un revenu affiché = somme des billets réels). |

✅ **Critères de validation**
- [x] L'absence d'Ollama ne bloque pas le tableau de bord ; l'assistant retente l'endpoint local à chaque demande.
- [x] Revenus, remplissage, départs et ventes par classe sont calculés depuis SQLite et couverts par des tests.
- [x] L'initialiseur fournit 90 jours de ventes synthétiques sur une base neuve non configurée ; les données réelles ne sont pas modifiées.
- [x] Une question simple a été vérifiée avec Ollama local : le taux d'occupation a été restitué correctement en français ; cela ne valide pas toutes les questions ni la fiabilité générale du modèle.
- [x] L'URL est fixée sur `127.0.0.1` ; la réponse du modèle est du texte d'information et ne déclenche aucune action métier.

---

### J5 — Fonctionnalités originales et durcissement sécurité

| Qui | Tâches |
|---|---|
| **M3** | **Programme de fidélité** (points par billet, paliers, remise automatique, écran client). |
| **M5** | **Alertes intelligentes** : départ sous-rempli à J-1, bus dont la maintenance approche, anomalie de revenus. |
| **M1** | **Rapports automatiques** : rapport journalier/hebdomadaire généré en fichier (PDF ou HTML) au dossier des rapports de l'appli. |
| **M2** | **Audit de sécurité complet** de l'application (checklist ci-dessous), correction des failles trouvées, test d'entrées hostiles. |
| **M4** | Finition UI de ces trois fonctionnalités, accessibilité (contrastes, navigation clavier), raccourcis clavier. |

✅ **Critères de validation**
- [x] Fidélité, alertes opérationnelles du tableau de bord et rapports HTML administrateur sont utilisables et testés.
- [ ] Audit de sécurité exhaustif terminé et checklist cochée (voir §5.4). Les deux constats de la revue ciblée ont été corrigés; la validation exhaustive des entrées et la protection contre la réécriture complète de la base restent à traiter.
- [x] Build Release vérifié avec `-warnaserror` : aucune alerte ni erreur.

---

### J6 — Stabilisation et livraison

| Qui | Tâches |
|---|---|
| **M1** | Gel des fonctionnalités, `release/1.0`, publication (`dotnet publish -c Release -r win-x64`), tag `v1.0.0`, notes de version. |
| **Tous** | Test de recette croisé : chacun teste le module d'un autre avec un scénario écrit. Correction des bugs. |
| **M2** | Revue finale de sécurité de la version publiée (secrets absents du dépôt, configuration hors du code). |
| **M3** | Manuel utilisateur (caissier, contrôleur, administrateur) dans `docs/`. |
| **M4** | Captures d'écran, démonstration vidéo, relecture de tous les textes français. |
| **M5** | Documentation d'installation d'Ollama + modèle recommandé, jeu de questions de démonstration. |

✅ **Critères de validation**
- [ ] Installation « depuis zéro » testée sur une machine vierge en suivant uniquement le README.
- [x] Tous les tests automatisés disponibles sont verts (116 tests); cela ne constitue pas encore une exécution CI indépendante.
- [x] Première ouverture de la publication vérifiée avec `--data-directory` vers un dossier isolé sur le poste de développement; la base et la clé du profil normal sont restées inchangées.
- [x] Aucun TODO ou `NotImplementedException` repéré dans le code source; la base neuve contient explicitement des données synthétiques documentées.
- [ ] Recette croisée et essais sur l'imprimante et le lecteur QR cibles terminés.
- [ ] Restauration d'une sauvegarde vérifiée sur l'environnement prévu.
- [x] Version `v1.0.0` publiée sur GitHub (Releases).
- [ ] Les écrans de démonstration isolés ne constituent pas une vente simulée; les données de démonstration sont documentées.

**État de préparation :** une publication candidate `win-x64` framework-dependent a été produite localement avec `dotnet publish`. Elle requiert le runtime .NET correspondant et n'a pas encore été installée sur une machine vierge; ce n'est ni un installateur ni une release qualifiée.

---

### J7 — Localisation, offres tarifaires et facturation électronique

**But :** renseigner les arrêts, configurer les produits tarifaires et transmettre les justificatifs aux clients.

| Fonctionnalité | Portée et limites |
|---|---|
| **Coordonnées GPS et Google Maps** | L'administrateur peut saisir les coordonnées des points de départ et d'arrivée d'un trajet. Un lien ouvre l'itinéraire routier Google Maps dans le navigateur ; aucune clé API Google n'est requise. Cela ne constitue pas un suivi GPS en temps réel des bus, qui nécessite un appareil ou une application et un service de transmission dédié. |
| **Catégories et bagages** | Les offres portent une catégorie (simple, VIP, enfant), un tarif et une franchise bagage. Les exemples incluent simple sans bagage, simple avec bagage, VIP et enfant. La vente enregistre un instantané de la formule. L'âge et les justificatifs enfant doivent être contrôlés par l'agent ; les tarifs et franchises doivent être confirmés par l'agence. |
| **Factures par courriel** | Générer un PDF de facture pour une réservation payée ou embarquée et l'envoyer à l'adresse fournie par l'opérateur. SMTP exige STARTTLS (ou TLS implicite sur le port 465) ; les paramètres viennent des variables d'environnement `ISSHIN_SMTP_*`. L'envoi ne modifie pas le paiement et son résultat est affiché à l'opérateur. |

✅ **État du jalon**
- [x] Coordonnées GPS facultatives et liens d'itinéraire Google Maps implémentés.
- [x] Catégories de billet et franchise bagage configurables, instantanées sur la réservation et visibles sur le billet.
- [x] Génération PDF, envoi SMTP sécurisé et interface opérateur réservés aux ventes payées/embarquées.
- [x] Tests du PDF et du service d'envoi avec transport SMTP factice.
- [x] Documentation de configuration SMTP et des limites de la facture.
- [ ] Recette sur un serveur SMTP de test avec configuration et destinataire dédiés, délivrabilité vérifiée et scénarios d'échec/reprise. Aucun compte de test n'est configuré dans l'environnement de développement; le transport réel n'a donc pas été essayé.

---

## 4. Comment travailler sur GitHub

### 4.1 Mise en place (une seule fois par membre)

```bash
# 1. Installer : Git, le SDK .NET 10 et, sur Windows, Visual Studio avec prise en charge de .NET 10 ou Rider
# 2. Se présenter à Git
git config --global user.name  "Prénom Nom"
git config --global user.email "ton-email@exemple.com"
git config --global pull.rebase true         # historique linéaire, moins de commits de fusion inutiles
git config --global core.autocrlf true       # Windows : évite les conflits de fins de ligne

# 3. Cloner le dépôt (M1 vous aura ajouté comme collaborateur)
git clone https://github.com/Rin-svg/isshin_ashina.git
cd isshin_ashina
# La compilation devient possible après la fusion du squelette J0.
dotnet build
```

> **M1 :** *Settings → Collaborators* pour inviter les 4 autres membres. Activez aussi l'authentification à deux facteurs (2FA) sur vos comptes GitHub.

### 4.2 Les branches

| Branche | Rôle | Qui peut y écrire |
|---|---|---|
| `main` | Toujours **compilable et testée**. Représente l'état « livrable ». | **Seul le propriétaire `@Rin-svg` peut pousser directement** (exception de contournement). Tous les autres membres passent par une Pull Request. |
| `feature/<jalon>-<module>-<sujet>` | Une tâche = une branche courte (idéalement ≤ 3 jours). | Son auteur. |
| `fix/<sujet>` | Correction de bug. | Son auteur. |
| `release/x.y` | Stabilisation avant livraison (J6). | M1. |

**Exemples de noms :**
`feature/j2-billets-pdf-200x82`, `feature/j1-securite-hachage-mdp`, `fix/siege-double-reservation`.

> On n'utilise **pas** de branche `develop` : avec 5 personnes, la complexité n'apporte rien. On intègre souvent et en petit dans `main`.

### 4.3 Le cycle de travail d'une tâche (à suivre à chaque fois)

```bash
# 1. Partir d'un main à jour
git switch main
git pull

# 2. Créer sa branche
git switch -c feature/j1-securite-hachage-mdp

# 3. Travailler, committer souvent et en petit
git add src/IsshinAsshina.Infrastructure/Security/MotDePasseHasher.cs
git commit -m "feat(securite): hachage PBKDF2 avec sel aléatoire"

# 4. Rester à jour avec main (au moins une fois par jour)
git fetch origin
git rebase origin/main            # en cas de conflit : voir §4.7

# 5. Vérifier AVANT de pousser
dotnet build -warnaserror
dotnet test

# 6. Pousser et ouvrir la Pull Request
git push -u origin feature/j1-securite-hachage-mdp
#    → sur GitHub : « Compare & pull request », remplir le modèle, assigner un relecteur
```

### 4.4 Messages de commit

Format : `type(périmètre): description courte à l'impératif`, en français.

| Type | Usage |
|---|---|
| `feat` | Nouvelle fonctionnalité |
| `fix` | Correction de bug |
| `test` | Ajout/modification de tests |
| `refactor` | Réorganisation sans changement de comportement |
| `docs` | Documentation |
| `chore` | Outillage, CI, dépendances |
| `sec` | Correctif ou renforcement de sécurité |

Exemples : `feat(billets): génération du billet PDF 200 × 82 mm`, `fix(places): refuser le siège déjà vendu`, `sec(auth): verrouillage progressif après 5 échecs`.

### 4.5 Pull Requests et relecture

**Une PR = une tâche, petite (idéalement < 400 lignes modifiées).** Les grosses PR ne sont pas relues sérieusement.

Protection configurée par un **ruleset GitHub actif** ciblant `refs/heads/main` :
- ✅ Toutes les modifications des collaborateurs doivent passer par une Pull Request ; les poussées directes sont refusées.
- ✅ Seul `@Rin-svg` est autorisé à contourner les règles pour pousser directement sur `main`. Aucun rôle d'équipe ni groupe d'administrateurs n'est ajouté à la liste de contournement.
- ✅ Les PR nécessitent **1 approbation**, la CI `build-and-test` verte et la résolution des conversations.
- ✅ Les suppressions de `main` et les poussées forcées sont interdites.
- ✅ Fusion recommandée : **Squash and merge** (un commit propre par PR), puis supprimer la branche.

**Important :** ne sélectionnez pas « Include administrators » / « Do not allow bypassing » si vous voulez garder votre exception de propriétaire. Si de nouveaux collaborateurs sont ajoutés, ils ne doivent pas être ajoutés aux exceptions de contournement.

**Pour l'auteur :** relire sa propre PR avant de demander une relecture, remplir le modèle, lier l'issue (`Closes #12`), vérifier que la CI est verte.
**Pour le relecteur :** répondre sous **24 h ouvrées**. Vérifier : logique, tests présents, sécurité (entrées validées ? secrets ?), lisibilité, respect du périmètre. Commenter avec bienveillance, proposer une solution plutôt que critiquer.

**`.github/pull_request_template.md`**

```markdown
## Ce que fait cette PR
<!-- 2-3 lignes -->

## Lié à
Closes #

## Jalon / périmètre
- [ ] J_ — module : ______

## Vérifications
- [ ] `dotnet build -warnaserror` passe
- [ ] `dotnet test` passe
- [ ] Tests ajoutés ou mis à jour (chemin normal + cas limites + entrée hostile si pertinent)
- [ ] Aucune logique métier dans le code-behind
- [ ] Toutes les entrées externes sont validées ; requêtes SQL paramétrées
- [ ] Aucun secret, mot de passe ou chemin personnel dans le code
- [ ] Textes de l'interface en français
- [ ] Migration EF Core ajoutée (si le schéma change) et testée

## Captures d'écran (si UI)
```

**`.github/CODEOWNERS`** *(demande automatiquement la relecture du propriétaire du dossier)*

```
# Remplacer par les vrais pseudos GitHub
/src/IsshinAsshina.Core/Domain/                 @pseudo1
/src/IsshinAsshina.Infrastructure/Persistence/  @pseudo1
/.github/                                       @pseudo1
/docs/                                          @pseudo1

/src/IsshinAsshina.Infrastructure/Security/     @pseudo2

/src/IsshinAsshina.Core/Services/               @pseudo3
/src/IsshinAsshina.Infrastructure/Tickets/      @pseudo3

/src/IsshinAsshina.App/                         @pseudo4

/src/IsshinAsshina.Infrastructure/Ai/           @pseudo5
```

**`.github/workflows/ci.yml`** *(créé par M1 au jalon J0)*

```yaml
name: CI
on:
  pull_request:
  push:
    branches: [main]

jobs:
  build-and-test:
    runs-on: windows-latest        # WPF exige Windows
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '10.0.x'
      - run: dotnet restore
      - run: dotnet build --no-restore -c Release -warnaserror
      - run: dotnet test --no-build -c Release --verbosity normal
```

### 4.6 Issues, Milestones et tableau de suivi

1. **Un Milestone GitHub par jalon** : `J0 Fondations`, `J1 Socle`, … `J6 Release`.
2. **Une Issue par tâche** (créée à partir des tableaux du §3), avec : titre clair, description, critères de validation, **assignée à un membre**, rattachée à son milestone.
3. **Labels** : `module:flotte`, `module:securite`, `module:billets`, `module:ui`, `module:ia`, `type:bug`, `type:feature`, `priorité:haute`, `bloqué`, `bonne-première-tâche`.
4. **GitHub Projects** : tableau Kanban avec les colonnes `À faire` → `En cours` → `En relecture` → `Terminé`. Une issue passe en `En cours` quand on crée la branche, en `En relecture` quand la PR est ouverte.
5. Chaque matin ou avant de coder : consulter le tableau, prendre **une** tâche, s'y assigner.

**Modèle d'issue :**

```markdown
**Contexte** : pourquoi cette tâche existe
**À faire** : liste à cocher
**Critères de validation** : comment on saura que c'est fini
**Dépend de** : #numéro (si bloquée par une autre issue)
```

### 4.7 Résoudre un conflit (sans paniquer)

```bash
git fetch origin
git rebase origin/main
# Git signale un conflit dans un fichier → l'ouvrir, chercher <<<<<<< ======= >>>>>>>
# Garder la bonne version (ou fusionner les deux), supprimer les marqueurs, puis :
git add <fichier>
git rebase --continue
dotnet build && dotnet test      # TOUJOURS revérifier après un conflit
git push --force-with-lease      # uniquement sur SA branche, jamais sur main
```

- **Ne jamais** `git push --force` sur `main`.
- Si vous n'êtes pas sûr du conflit, **appelez l'auteur de l'autre modification** avant de choisir.

### 4.8 Cas particuliers à connaître

| Situation | Règle |
|---|---|
| **Migrations EF Core** (source de conflits n°1) | Toute modification du schéma est annoncée dans le canal d'équipe et passe par une issue. **Une migration par PR**, nom explicite (`AjoutTableBillets`). Si deux migrations se croisent : le deuxième à fusionner **supprime sa migration, rebase, puis la régénère**. M1 arbitre. |
| **Fichiers XAML** | Fichiers possédés par M4 : les autres membres ne les modifient pas sans prévenir. Éviter de reformater des fichiers entiers (diff illisible). |
| **Secrets et configuration** | **Jamais dans Git** : pas de mot de passe, clé de signature, clé de chiffrement. Voir §5.3. |
| **Fichiers binaires** (images, modèles 3D) | Garder petits (< 5 Mo), dans `Assets/`. Au-delà, utiliser Git LFS. |
| **Une erreur de commit (secret poussé)** | Prévenir immédiatement M2 : le secret est considéré comme **compromis** et doit être changé, même après suppression de l'historique. |
| **Bug trouvé chez un autre** | Ouvrir une issue avec le label `type:bug`, étapes pour reproduire, comportement attendu. Ne pas corriger dans son propre périmètre sans en parler. |
| **Tâche bloquée** | Label `bloqué`, mention de l'issue bloquante, message dans le canal d'équipe. Ne pas attendre en silence. |

---

## 5. Règles de code et définition de « terminé »

### 5.1 Conventions

- **C# moderne**, nullabilité activée, `async/await` (jamais `.Result` ni `.Wait()` sur le thread UI, jamais `async void` hors gestionnaire d'événement).
- **Noms de classes/méthodes métier en français ou anglais, mais cohérents dans tout le projet** : décision d'équipe à prendre au J0 (recommandé : **code en anglais, textes d'interface en français**).
- Commentaires qui expliquent le **pourquoi**, pas le quoi. Aucune valeur « magique » : constantes nommées.
- Un fichier = une responsabilité. Pas de logique dans le code-behind.
- Toute action déclenchable par clic est protégée contre le **double clic** (commande asynchrone non ré-entrante).
- Exceptions : jamais de `catch {}` vide ; message clair pour l'utilisateur, détail technique dans le journal.
- Interface : tous les textes en français, centralisés dans un fichier de ressources.

### 5.2 Définition de « terminé » (une tâche)

- [ ] Le code compile sans avertissement (`-warnaserror`).
- [ ] Les tests couvrent : chemin normal, limites, entrée invalide/hostile.
- [ ] Les tests passent en local **et** en CI.
- [ ] La PR a été relue et approuvée.
- [ ] Aucun `TODO`, code mort ou fonctionnalité simulée.
- [ ] La documentation (`docs/`) est à jour si le comportement a changé.

### 5.3 Secrets et configuration

- Aucun secret dans le dépôt. Les clés (signature des billets, chiffrement) sont **générées au premier lancement** et protégées par **DPAPI** (`ProtectedData`) dans le dossier de données utilisateur (`%LOCALAPPDATA%\IsshinAsshina\`), **hors du dépôt**.
- `appsettings.json` ne contient que des valeurs non sensibles (URL d'Ollama `http://localhost:11434`, nom du modèle, délais).
- `.gitignore` doit exclure : `bin/`, `obj/`, `.vs/`, `*.user`, `*.db`, `*.db-shm`, `*.db-wal`, `secrets.*`, `appsettings.*.local.json`, `Reports/`.

### 5.4 Checklist de sécurité (utilisée par M2 au J5 et J6)

- [x] Mots de passe hachés avec sel PBKDF2 ; comparaison en temps constant ; aucun mot de passe dans les logs.
- [x] Verrouillage progressif après échecs ; messages d'erreur identiques pour « utilisateur inconnu » et « mot de passe incorrect ».
- [x] Rôles vérifiés **dans les services** (pas seulement dans l'interface).
- [x] Accès SQL paramétrés ou requêtes constantes sans entrée utilisateur concaténée.
- [ ] Toute entrée utilisateur validée (type, longueur, plage, format) côté ViewModel/Core — revue exhaustive restant à faire.
- [x] Noms des passagers chiffrés au repos (AES-GCM) ; clé hors du code source et protégée par DPAPI.
- [x] Journal d'audit chaîné ; test de détection d'altération.
- [x] Billets signés ; billet modifié ou dupliqué rejeté.
- [x] Appel à Ollama limité à `127.0.0.1`, avec limitation de débit, taille maximale et délai d'attente.
- [x] Gestionnaires globaux journalisent les erreurs ; l'interface affiche un message générique sans trace technique.
- [x] Aucun `BinaryFormatter`, aucune désérialisation de types arbitraires repérés dans le code source.
- [x] Aucune dépendance NuGet vulnérable (`dotnet list package --vulnerable --include-transitive`, vérifié le 3 décembre 2026).

---

## 6. Installation et commandes

**Prérequis :** Windows 10/11, SDK .NET 10, Git, Visual Studio 2026 ou Rider pour l'interface WPF, [Ollama](https://ollama.com) (facultatif : l'application fonctionne sans).

Les étapes complètes, l'emplacement des données et la stratégie de sauvegarde sont décrits dans [`docs/installation.md`](docs/installation.md). Le parcours par rôle est dans [`docs/guide-utilisateur.md`](docs/guide-utilisateur.md).

```bash
# Récupérer le projet
git clone https://github.com/Rin-svg/isshin_ashina.git
cd isshin_ashina

# Restaurer, compiler, tester
dotnet restore
dotnet build -c Release
dotnet test

# Base de données (migrations EF Core)
dotnet tool restore
dotnet ef migrations add <NomMigration> --project src/IsshinAsshina.Infrastructure
dotnet ef database update --project src/IsshinAsshina.Infrastructure

# Lancer l'application
dotnet run --project src/IsshinAsshina.App
# Au premier démarrage, un assistant crée le compte administrateur ; les migrations et exemples sont initialisés automatiquement.

# Vérifier les dépendances vulnérables
dotnet list package --vulnerable --include-transitive

# Publier une version
dotnet publish src/IsshinAsshina.App -c Release -r win-x64 --self-contained false -o publish/
```

**IA locale (facultatif) :**

```bash
ollama pull llama3.2:1b       # modèle léger recommandé pour l'assistant local
ollama serve                  # écoute sur http://localhost:11434
```

Alternative plus précise mais plus lourde : `qwen2.5:7b`. Voir [`docs/ia-ollama.md`](docs/ia-ollama.md) pour le modèle, le démarrage et le mode dégradé.

---

## 7. Contrats entre modules (pour travailler en parallèle)

Pour que personne ne soit bloqué, les interfaces suivantes sont **définies et figées au J0** dans `Core/Abstractions`, avec une implémentation factice en mémoire. Chaque propriétaire remplace ensuite l'implémentation factice par la vraie, **sans changer la signature**. Tout changement de signature passe par une issue + accord des consommateurs.

| Interface | Rôle | Propriétaire | Consommateurs |
|---|---|---|---|
| `IFlotteService` | Bus, plans de sièges, état/maintenance | M1 | M4, M5 |
| `IClasseVoyageService` | Classes (VIP, Simple…) et leurs tarifs de base | M1 | M3, M4 |
| `IDepartService` | Trajets, horaires, départs, affectation d'un bus | M1 | M3, M4, M5 |
| `IAuthService` | Connexion, verrouillage, session, rôles | M2 | M4 (tous les écrans) |
| `IAuditService` | Écriture/vérification du journal d'audit | M2 | Tous les services critiques |
| `ISignataireBillet` | Signature et vérification des billets | M2 | M3 |
| `ITarificationService` | Calcul du prix d'un billet | M3 | M4, M5 |
| `IAttributionPlacesService` | Réservation atomique d'un siège, annulation | M3 | M4 |
| `IBilletService` | Création, impression, validation d'un billet | M3 | M4 |
| `IFideliteService` | Points, paliers, remises | M3 | M4 |
| `IDashboardService` | Indicateurs agrégés (remplissage, revenus…) | M5 | M4 |
| `IAssistantIa` | Question en langage naturel → analyse ; état « disponible / indisponible » | M5 | M4 |
| `IAlerteService` | Alertes intelligentes | M5 | M4 |
| `IRapportService` | Génération des rapports automatiques | M1 | M4 |

**Règle :** `App` ne parle **jamais** à la base de données directement, uniquement via ces interfaces.

---

## 8. Fonctionnalités originales retenues

| # | Fonctionnalité | Responsable | Pourquoi (une phrase) |
|---|---|---|---|
| 1 | **Programme de fidélité** (points, paliers, remise automatique) | M3 | Fidéliser les voyageurs réguliers rapporte plus qu'en acquérir de nouveaux, et c'est un levier direct sur le taux de remplissage. |
| 2 | **Alertes intelligentes** (départ sous-rempli, maintenance proche, anomalie de revenus) | M5 | L'agence agit avant le problème (promotion de dernière minute, bus immobilisé) au lieu de le découvrir après coup. |
| 3 | **Rapports automatiques** journaliers/hebdomadaires | M1 | La direction obtient ses chiffres sans manipulation manuelle, ce qui économise du temps et réduit les erreurs de saisie. |

---

## 9. Communication et réunions

- **Canal d'équipe** (Discord/WhatsApp/Teams, au choix) : questions rapides, annonces de changement de schéma ou de contrat.
- **GitHub (Issues/PR)** : tout ce qui concerne le code et les décisions. **Ce qui n'est pas écrit dans une issue ou une PR n'a pas été décidé.**
- **Point rapide (15 min, 2 fois par semaine)** : chacun répond à *« Qu'ai-je fini ? Que vais-je faire ? Qu'est-ce qui me bloque ? »*
- **Revue de jalon (30–45 min, à la fin de chaque jalon)** : démonstration du résultat, vérification des critères de validation, décision de passer au jalon suivant, rétrospective (ce qui marche, ce qu'on change).
- **Décisions d'architecture importantes** : courte note dans `docs/adr/NNNN-titre.md` (contexte, décision, alternatives écartées).

### Si quelqu'un est absent ou en retard

La tâche est **réassignée** dans l'issue par M1 après discussion, jamais reprise silencieusement. Le but est de ne pas bloquer le jalon : un membre qui prend du retard le dit **tôt** et l'équipe ajuste.

---

*Bon travail à toute l'équipe. En cas de doute : petite PR, tests, relecture, et on avance.*
