# Progress & Audit — Mnemosphere

Audit mis à jour par rapport à `docs/Mnemosphere-Cahier-des-charges.pdf` (v1.0) et `AGENTS.md`.

---

## 1. Implémenté ET vérifié (exécuté réellement)

### Backend (.NET 10)
- **Compilation propre** : `dotnet build backend/Mnemosphere.Api/Mnemosphere.Api.csproj --no-restore` (`0` avertissement, `0` erreur).
- **Durcissement ajouté & compilé** :
  - **Rate limiting ASP.NET Core** (`Program.cs`, `ApiEndpoints.cs`) : politiques `auth` (30 req/min) sur `/api/auth/login` & `/register`, et `generation` (15 req/min) sur `POST /api/museums`.
  - **Reprise après redémarrage** (`GenerationWorker.RecoverInterruptedJobsAsync`) : passe les musées bloqués en `Generating`/`Queued` vers `Partial` ou `Failed` au boot.
  - **Vérification non bloquante NVIDIA au démarrage** (`GenerationWorker.CheckNvidiaModelCatalogAsync`) : vérifie `ActiveModel` et `FallbackModel` contre `/v1/models` sans bloquer le mode hors-ligne.
  - **Garde-fou mots de passe seed** (`SeedData.cs`) : refuse les mots de passe démo codés en dur hors `Development`/`Testing`.
  - **Nettoyage du schéma** : colonne héritée `Exhibit.YearLabel` supprimée (`Entities.cs`, `AppDbContext.cs`) + migration PostgreSQL `RemoveLegacyYearLabel`.
- **Tests unitaires + intégration xUnit (`backend/Mnemosphere.Tests`)** : **14/14 réussis** (`2 s`)
  - `MuseumJsonValidatorTests` (11/11) : exemple minimal Cahier des charges §6.3, 4 types d'objets, rejet strict `mood`/`layout`/`assetId`/`events`/URL/HTML/Markdown, `PromptSafety`, `DemoAiGenerator`.
  - `ApiAndOrchestratorTests` (3/3) :
    - **R01** (`403` lecture/renommage/suppression musée privé d'autrui), **R05** (idempotence), **R07** (partage `200` → révocation `404`), **R10** (config IA + rollback + audit), **F07** (Guide IA + historique), **F11** (feedback + modération admin), **CSRF** (`400` sans jeton).
    - **R03** : JSON invalide → **1 reprise** avec `FallbackModel` puis échec explicite `INVALID_ROOM_JSON`.
    - **R04** : quota HTTP `429` simulé → salle 1 conservée, statut `WaitingQuota`, puis **reprise sans perte** jusqu'à `Completed`.
- **Évaluation IA reproductible en .NET 10 (`backend/Mnemosphere.Eval`, zéro Python)** :
  - Mode `demo` (`dev`, 20 sujets, 81 salles) : **100 % 1er essai**, **100 % après reprise** (`ai/eval/reports/eval-demo-dev-v1-20261223-170359.md`).
  - Mode live `nvidia` (`nvidia/nemotron-3.5-super-vl-120b-a12b`, `dev`, `--limit 2`, 8 salles) : **100 % 1er essai**, **100 % après reprise**, latence médiane plan + 1re salle : **18 009,1 ms** (`ai/eval/reports/eval-nvidia-dev-v1-20261223-170508.md`). *(Observation honnête : légèrement au-dessus de la cible `< 15 s` lorsque plan + salle 1 sont cumulés en cold/quota variable ; à surveiller/optimiser ou comparer avec `nvidia/nemotron-3.5-lightning-30b-a3b`.)*
- **Smoke test live précédent** (`http://127.0.0.1:5081`, SQLite + NVIDIA) : health `200`, public `200`, login `200`, student→admin `403`, génération progressive 3 salles `Completed` (~1 065 ms médiane), share/revoke `200`/`404`, delete `204`.

### Frontend (React + TypeScript + Vite)
- **Illustrations SVG locales dans la scène 3D** (`MuseumScene3D.tsx`) : les objets `type: "image"` chargent maintenant directement `/assets/exhibits/${assetId}.svg` sur `CanvasTexture` (100 % hors-ligne).
- **Code splitting** (`React.lazy` sur `MuseumScene3D` dans `MuseumViewerPage.tsx`) :
  - Bundle initial réduit de **1 258,5 kB (360 kB gzip)** → **282,6 kB (84,3 kB gzip)** (**-77 %**).
  - Chunk 3D `MuseumScene3D-*.js` (974,7 kB / 275,3 kB gzip) chargé uniquement en mode 3D.
- **Versions verrouillées** dans `frontend/package.json` (sans `^`) + `package-lock.json` (`gsap@3.15.1`, `three@0.170.0`, etc.).
- **Build & tests Vitest + RTL** (`npm run build && npm test`) : **2 fichiers, 5/5 tests réussis** (`src/utils/museum.test.ts` + `src/components/ReadingMode2D.test.tsx`).
- **Ressources graphiques locales** : 12 SVG = **52 ko** (cible `< 5 Mo`).

### Documentation & scripts (§16)
- `docs/API.md` — contrats REST + Hub SignalR.
- `docs/ARCHITECTURE.md` — diagrammes Mermaid (déploiement, cas d'utilisation, classes, séquence).
- `docs/USER_MANUAL.md` — guide d'installation et manuel utilisateur en français.
- `docs/RECETTE.md` — procès-verbal de recette R01–R11.
- `scripts/backup-db.sh` et `scripts/restore-db.sh` — validés par `bash -n`.
- `README.md`, `THIRD_PARTY_NOTICES.md`.
- `frontend/e2e/mvp.spec.ts` — spécifications Playwright (R06, R07, R08 WebGL off → 2D).

---

## 2. Ce qui reste à exécuter dans l'environnement cible
- **PostgreSQL live + R11** : PostgreSQL (`/var/run/postgresql:5432`) et le daemon Docker ne sont pas démarrés ici. À exécuter quand Docker/Postgres est actif :
  ```bash
  docker compose up -d postgres
  DB_PROVIDER=Postgres ~/.dotnet/tools/dotnet-ef database update --project backend/Mnemosphere.Api/Mnemosphere.Api.csproj
  ./scripts/backup-db.sh backups/test.dump && ./scripts/restore-db.sh backups/test.dump
  ```
- **Exécution Playwright Chromium (R02 SignalR, R06 hors-ligne, R08 WebGL off)** : Chromium / `~/.cache/ms-playwright` n'est pas installé dans ce conteneur. À exécuter localement :
  ```bash
  cd frontend && npx playwright install chromium && npm run test:e2e
  ```
- **Campagne complète d'évaluation IA (§7.2)** : lancer `Mnemosphere.Eval` sur les **20 sujets `dev`** puis les **20 sujets `frozen`** avec `v1` et `v2`, comparer avec `nvidia/nemotron-3.5-lightning-30b-a3b` pour optimiser la latence `< 15 s`, puis réaliser la double vérification humaine (exactitude ≥ 90 %, cohérence ≥ 4/5).
- **Entretiens utilisateurs (§1.2)**, **support de présentation** et **vidéo de secours** pour la soutenance (§16).

---

## 3. Améliorations mineures restantes (optionnelles)
- Mettre à jour l'exemple Room JSON dans `AGENTS.md` pour refléter `timeline.text` (conforme au Cahier des charges §6.3) au lieu de `timeline.events[]`.
- Supprimer `api_nvidia.txt` localement (déjà gitignoré) et régénérer la clé si elle a été partagée.
- Mesurer le FPS réel (`≥ 30 FPS`) et la fluidité GSAP/Lenis dans un navigateur avec GPU.
- Nettoyer les avertissements mineurs (`three-mesh-bvh@0.7.8` peer dep, commentaire `/*#__PURE__*/` de SignalR, `Query[20504]` EF Core sur SQLite).
- Documenter officiellement le choix `HttpClient` (vs `Microsoft.Extensions.AI` cité en §8) pour le support de `chat_template_kwargs` propre à Nemotron sur `build.nvidia.com`.
