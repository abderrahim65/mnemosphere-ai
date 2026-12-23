# Progress & Audit — Mnemosphere

Audit réalisé par rapport à `docs/Mnemosphere-Cahier-des-charges.pdf` (v1.0) et `AGENTS.md`.
Dernier commit de code vérifié : `5d8b482` (`master`).

---

## 1. Implémenté ET vérifié (exécuté réellement)

### Backend (.NET 10)
- **Compilation propre** : `dotnet build backend/Mnemosphere.Api/Mnemosphere.Api.csproj --no-restore` (`0` avertissement, `0` erreur).
- **Tests unitaires xUnit** (`backend/Mnemosphere.Tests/MuseumJsonValidatorTests.cs`) : **11/11 réussis**
  - Exemple minimal du Cahier des charges §6.3 accepté (`title`, `mood`, `layout`, `exhibits[]` avec `timeline` utilisant `title` + `text`).
  - Les 4 types (`text`, `image`, `timeline`, `floating`) avec `assetId` local valide acceptés.
  - Rejet strict des `mood` invalides (`obsidian`, `ivory`, `amber`, `unknown`), `layout` invalide (`rotunda`), `assetId` inconnu, champs inattendus (`events`), URLs, HTML/script et blocs Markdown.
  - Assainissement des balises d'injection dans `PromptSafety` et détection des signaux d'injection.
  - Validité du plan et des 4 salles produits par `DemoAiGenerator`.
- **Intégration live `build.nvidia.com` et secrets** :
  - `api_nvidia.txt` ajouté à `.gitignore` ; `git grep "nvapi-"` confirme **0 secret** suivi dans Git.
  - `<UserSecretsId>` présent dans `Mnemosphere.Api.csproj` ; `AI:ApiKey` et `AI:Provider=Nvidia` stockés dans `.NET user-secrets`.
  - Catalogue live vérifié : anciens IDs (`nvidia/nemotron-3-super-120b-a12b`, `meta/llama-3.3-70b-instruct`) absents ; modèles actifs vérifiés : `nvidia/nemotron-3.5-super-vl-120b-a12b` (principal) et `nvidia/nemotron-3.5-lightning-30b-a3b` (repli) avec `chat_template_kwargs: { enable_thinking: false }`.
- **Test de bout en bout API + IA live (mode Développement / SQLite)** :
  - `GET /api/health` -> `200` (`providerMode: "Nvidia"`, `liveApiConfigured: true`).
  - `GET /api/museums/public` -> `200` (correctif `DateTimeOffset` SQLite vérifié).
  - `POST /api/auth/login` (étudiant et admin) -> `200` (correctif `CountUserGenerationsTodayAsync` vérifié).
  - `GET /api/admin/ai-status` en tant qu'étudiant -> `403`.
  - `GET /api/museums` non authentifié -> `401`.
  - `POST /api/museums` sans jeton CSRF -> `400`.
  - Double envoi avec même `Idempotency-Key` -> **même ID retourné** (R05 vérifié).
  - Génération live de 3 salles (`nvidia/nemotron-3.5-super-vl-120b-a12b`) -> progression `0 → 1 → 2 → 3 → Completed`, JSON conforme au 1er essai (`firstTryValidRatePct: 100`, `afterRetryValidRatePct: 100`, `medianFirstRoomLatencyMs: 1065` ms, bien sous l'objectif `< 15 s`).
  - Partage public : `200` tant qu'actif, `404` après révocation (R07 vérifié).
  - Suppression du musée de test -> `204`.
  - `GET /api/admin/ai-status` (admin) -> `200`.

### Frontend (React + TypeScript + Vite)
- **Compilation & build** : `npm install && npm run build` (`tsc -b && vite build`) réussi en `2,67 s`.
  - Poids total `frontend/dist` : **1,3 Mo** (`index-*.js` ~1,3 Mo brut / 360 ko gzip ; CSS 8,9 ko).
  - Poids des 12 ressources graphiques locales (`frontend/public/assets/exhibits/`) : **52 ko** (très inférieur à la cible `< 5 Mo`).
- **Tests unitaires Vitest** (`frontend/src/utils/museum.test.ts`) : **3/3 réussis** (validation F02, allowlist d'assets locaux, libellés FR pour `mood`/`layout`/`type`/statuts).
- **Licences vérifiées** : `gsap` installé en `3.15.1` (`Standard 'no charge' license: https://gsap.com/standard-license`), documenté dans `THIRD_PARTY_NOTICES.md`.

### Actifs IA & règles
- Schémas stricts (`ai/schemas/museum-plan.v1.schema.json`, `ai/schemas/museum-room.v1.schema.json`) alignés sur le Cahier des charges.
- Prompts versionnés `v1` et `v2` (`plan`, `room`, `guide`).
- Jeu de **40 sujets** (`ai/eval/topics.json` : 20 `dev`, 20 `frozen`).
- Règle « No Python » respectée : `ai/eval/evaluate.py` supprimé.
- Dépôt Git initialisé et propre (`5d8b482`).

---

## 2. Couverture du MVP (F01–F12)

| ID | Fonctionnalité | État réel | Détail de vérification |
|---|---|---|---|
| F01 | Authentification & rôles | **Implémenté, partiellement vérifié** | Login étudiant/admin et `401`/`403` vérifiés via API. Inscription, déconnexion, lockout et parcours UI navigateur non testés. |
| F02 | Saisie du sujet (FR, 3–200 car., 3–6 salles) | **Implémenté, partiellement vérifié** | Validation frontend testée (Vitest) et validation serveur présente (`ApiEndpoints.cs`). Formulaire UI non testé en navigateur. |
| F03 | Génération plan puis salles validés serveur | **Implémenté et vérifié (API live)** | Génération live 3 salles validée côté serveur via NVIDIA. Chemin retry sur JSON invalide et repli `FallbackModel` non encore testés par test dédié. |
| F04 | Affichage progressif par SignalR | **Implémenté, non vérifié en navigateur** | `GenerationHub` + client `@microsoft/signalr` + fallback polling écrits. Streaming réel WebSocket/SignalR non testé bout en bout (le smoke test a utilisé le polling HTTP). |
| F05 | Visite 3D (1 style, 3 dispositions) | **Implémenté, non vérifié en navigateur** | `MuseumScene3D.tsx` compile (`corridor`, `circle`, `gallery`, GSAP ScrollTrigger + Lenis, `CanvasTexture` hors-ligne). Rendu WebGL, caméra au défilement et FPS ≥ 30 non mesurés. |
| F06 | Objets exposés (texte, image, chronologie, flottant) | **Implémenté, défaut visuel 3D à corriger** | Les 4 types fonctionnent en mode 2D et dans `GuideDrawer`. **En 3D, le type `image` affiche un panneau texte `CanvasTexture` au lieu de l'illustration SVG locale.** |
| F07 | Guide IA contextuel | **Implémenté, non vérifié en live** | Endpoints `GET/POST /api/exhibits/{id}/questions`, rate limiter, `PromptSafety` et `GuideDrawer` présents. Aucun appel live NVIDIA sur le guide testé ni vérifié sur une question hors sujet / injection. |
| F08 | Bibliothèque (liste, renommage, suppression) | **Implémenté, partiellement vérifié** | `DELETE` vérifié (`204`). `GET /api/museums`, `PATCH` renommage et UI `LibraryPage` non testés. |
| F09 | Partage privé par défaut, lien révocable | **Implémenté et vérifié (API)** | Création, consultation publique `200` et révocation `404` vérifiées via API. UI de copie/révocation non testée en navigateur. |
| F10 | Mode lecture 2D sans WebGL ni animation | **Implémenté, non vérifié en navigateur** | `ReadingMode2D.tsx` + détection `isWebGLAvailable()` présents. Scénario WebGL désactivé (R08) non testé en navigateur. |
| F11 | Retours « Utile / pas utile » et signalement | **Implémenté, non vérifié** | `POST /api/feedback`, `FeedbackWidget`, boutons rapides `GuideDrawer`, modération admin écrits, non testés end-to-end. |
| F12 | Pilotage IA (modèle, prompt, métriques, rollback) | **Implémenté, partiellement vérifié** | `GET /api/admin/ai-status` vérifié (`200`). `PUT /api/admin/ai-config`, `POST /api/admin/ai-config/rollback`, `PATCH /api/admin/users/{id}`, `PATCH /api/admin/feedback/{id}` et UI `AdminPage` non testés. |

---

## 3. État du plan de recette (R01–R11)

| Test | Scénario | État |
|---|---|---|
| R01 | Accès au musée privé d'un autre | **Non testé** (logique présente dans `ApiEndpoints.cs` et `GenerationHub.cs`) |
| R02 | Génération valide progressive | **Partiel** (génération live `0 → 3` vérifiée par polling ; SignalR en navigateur non testé) |
| R03 | Réponse IA invalide → 1 reprise puis erreur | **Non testé** (code présent dans `GenerationWorker.cs`) |
| R04 | Quota API atteint (429) → attente et reprise | **Non testé** (code `AiRateLimitException` présent ; simulation 429 à écrire) |
| R05 | Double envoi → 1 seul musée | **Vérifié (API)** |
| R06 | Arrêt Internet → musées enregistrés consultables | **Partiel** (assets SVG et textures 3D 100 % locaux ; test réel hors-ligne en navigateur restant) |
| R07 | Lien de partage révoqué → accès refusé | **Vérifié (API → 404)** |
| R08 | WebGL indisponible → mode 2D proposé | **Non testé** (logique présente, test Playwright requis) |
| R09 | Injection dans le sujet → schéma respecté | **Partiel** (unit test `PromptSafety` OK ; test live NVIDIA avec sujet malveillant restant) |
| R10 | Retour à la version IA précédente | **Non testé** (endpoint `rollback` présent) |
| R11 | Restauration de la base → comptes/musées récupérés | **Non testé** (scripts backup/restore absents) |

---

## 4. Ce qui manque encore

### Infrastructure & base de données
- **PostgreSQL non démarré / non testé** : `/var/run/postgresql:5432` ne répond pas et le daemon Docker n'est pas accessible. La migration `20261223162423_InitialCreate` n'a donc jamais été appliquée ni testée contre PostgreSQL.
- **Scripts de sauvegarde / restauration PostgreSQL** (`pg_dump` / `pg_restore`) absents pour valider R11.

### Tests automatisés
- **Tests d'intégration backend** absents (`WebApplicationFactory` pour R01, R03, R04, R05, R07, R09, R10, CSRF, SignalR hub auth, `POST /api/exhibits/{id}/questions`, `POST /api/feedback`).
- **Tests E2E Playwright** absents : `playwright.config.ts` est configuré, mais aucun fichier dans `frontend/e2e/` n'a été écrit ni exécuté (R02 SignalR, R06 hors-ligne, R08 WebGL off, navigation clavier).
- **Tests composants React (Vitest + RTL)** absents au-delà de `src/utils/museum.test.ts`.

### Évaluation IA reproductible (§7.2 & §7.3)
- Le script Python a été retiré (règle « No Python »), mais **aucun remplaçant .NET** (commande CLI / projet `Mnemosphere.Eval` ou endpoint admin) n'a été créé pour lancer une évaluation reproductible sur les **20 sujets `dev`** et les **20 sujets `frozen`**.
- **Rapport d'évaluation IA** absent : pas encore de mesure sur les 40 sujets (seul 1 run live de 3 salles a donné 100 % au 1er essai / 1065 ms). Exactitude factuelle (≥ 90 %, double vérification sourcée) et cohérence (≥ 4/5) non évaluées.

### Livrables de soutenance (§16)
- **Diagrammes UML** absents (cas d'utilisation, classes, déploiement, séquence).
- **Documentation détaillée des endpoints** (export OpenAPI/Swagger ou document Markdown dédié) absente.
- **Guide d'installation complet** (PostgreSQL + Docker + mode hors-ligne) et **manuel utilisateur** absents (`README.md` actuel est succinct).
- **Procès-verbal de recette (R01–R11)**, **support de présentation** et **vidéo de secours** absents.
- **Validation des hypothèses (§1.2)** auprès d'au moins 5 utilisateurs potentiels non documentée.

---

## 5. Ce qui doit être amélioré pour atteindre le niveau attendu

### Priorité haute (qualité fonctionnelle & conformité spec)
1. **Afficher réellement les SVG locaux dans la scène 3D** (`frontend/src/components/MuseumScene3D.tsx`) : actuellement, les objets `type: "image"` affichent un panneau texte `CanvasTexture` au lieu de charger `/assets/exhibits/${assetId}.svg`. Utiliser un loader local (ou pré-rendu sur `CanvasTexture`) pour que les 4 types d'objets soient visuellement distincts en 3D.
2. **Vérifier la disponibilité et les quotas NVIDIA au démarrage** (§7.1) : ajouter un check léger au boot (ou endpoint dédié) qui valide les IDs de modèles configurés (`ActiveModel`, `FallbackModel`) contre `/v1/models` sans bloquer le mode hors-ligne.
3. **Reprise après arrêt brutal du serveur** (`backend/Mnemosphere.Api/Services/GenerationWorker.cs`) : au démarrage, passer automatiquement les musées restés bloqués en `Generating` / `Queued` vers `Partial` ou `Failed` (ou les ré-enfiler) afin qu'ils puissent être repris proprement.
4. **Nettoyer le schéma de base de données** (`Entities.cs`, migration) :
   - Supprimer la colonne morte `Exhibit.YearLabel` (`InitialCreate.cs:304`).
   - Harmoniser le nommage `Exhibit.AssetRef` vs `AssetId` (optionnel, cosmétique mais plus clair).
5. **Aligner `AGENTS.md` avec le Cahier des charges** : la section Room JSON de `AGENTS.md` mentionne encore `timeline.events: [{ date, label }]`, alors que le Cahier des charges §6.3/§9 (appliqué dans le code) utilise `timeline` avec `title` + `text`.

### Priorité moyenne (robustesse, sécurité & performance)
6. **Sécurité & hygiène des secrets** :
   - Supprimer `api_nvidia.txt` du disque une fois vérifié que `.NET user-secrets` suffit, et régénérer la clé NVIDIA si elle a été exposée.
   - Ajouter un **rate limiting** ASP.NET Core sur `/api/auth/login`, `/api/auth/register` et `POST /api/museums` (§11.1).
   - Remplacer les mots de passe de démonstration codés en dur en fallback dans `SeedData.cs` par une génération/config obligatoire hors dev (ou bloquer `Seed:Enabled` en Production).
   - Consigner en journal uniquement des métadonnées non sensibles (déjà propre : vérifier qu'aucun prompt utilisateur privé n'est loggé).
7. **Éliminer les 4 avertissements EF Core `Query[20504]`** sur SQLite (projections explicites / `AsSplitQuery` ou vérification des requêtes de seed).
8. **Code splitting frontend & performance 3D** (§11.2) :
   - Charger `MuseumScene3D` en `React.lazy` pour réduire le bundle initial (actuellement **1,3 Mo** brut) et éviter de charger Three.js en mode lecture 2D.
   - Vérifier en conditions réelles les **≥ 30 FPS** et la fluidité GSAP ScrollTrigger + Lenis (`MuseumScene3D.tsx`), ainsi que le respect de `prefers-reduced-motion` et la navigation clavier complète (focus/tab dans `GuideDrawer`, échappement, flèches).
9. **Alignement `Microsoft.Extensions.AI` (§8)** : le backend utilise aujourd'hui un `HttpClient` brut vers `/chat/completions` (propre et vérifié live avec `chat_template_kwargs`), alors que le Cahier des charges mentionne `Microsoft.Extensions.AI` + client OpenAI. Documenter ce choix d'architecture (ou migrer si exigé par l'encadrant, puisque `chat_template_kwargs` NVIDIA est spécifique).
10. **Résoudre l'avertissement npm** `three-mesh-bvh@0.7.8` (incompatibilité signalée avec `three@0.170`) et figer les versions sans `^` dans `frontend/package.json` (§8 : « versions fixées et verrouillées »).

### Priorité basse (soutenance & finition)
11. **Vérifier l'exigence de contrat OpenAPI** : `/openapi/v1.json` est exposé uniquement en `Development` ; générer un export statique ou documenter les 10+ endpoints clés dans `docs/API.md`.
12. **Conduire un test utilisateur court** (5 étudiants/enseignants) pour valider les hypothèses du §1.2 et recueillir de vrais retours F11.

---

## 6. Prochaines petites tâches recommandées (dans l'ordre)

1. **Corriger le rendu des `image` SVG en 3D** dans `MuseumScene3D.tsx` + `React.lazy` pour alléger le bundle initial.
2. **Démarrer PostgreSQL** (`docker compose up -d postgres`), appliquer `InitialCreate`, exécuter le smoke test complet contre PostgreSQL et écrire les scripts `scripts/backup-db.sh` / `scripts/restore-db.sh` (valider R11).
3. **Ajouter les tests d'intégration xUnit** (`WebApplicationFactory`) couvrant R01, R03 (retry JSON invalide), R04 (429), R05, R07, R09 (injection live/mock), R10 (rollback) et le Guide IA (F07).
4. **Ajouter les tests E2E Playwright** dans `frontend/e2e/` pour F01–F12, streaming SignalR (R02), WebGL off → 2D (R08), navigation clavier et hors-ligne (R06), puis vérifier visuellement l'UI et le FPS.
5. **Créer l'outil d'évaluation .NET** (`backend/Mnemosphere.Eval`) pour rejouer `ai/eval/topics.json` (`dev` puis `frozen`) et générer le rapport d'évaluation IA (§7.2).
6. **Produire les livrables de soutenance (§16)** : diagrammes UML (Mermaid/SVG), `docs/API.md`, manuel utilisateur, procès-verbal de recette R01–R11.
