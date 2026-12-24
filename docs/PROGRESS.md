# Progress & Audit — Mnemosphere

Audit mis à jour par rapport à `docs/Mnemosphere-Cahier-des-charges.pdf` (v1.0) et `AGENTS.md`.

---

## 1. Implémenté ET vérifié (exécuté réellement)

### Backend (.NET 10) & PostgreSQL 18
- **Compilation propre** : `dotnet build` (`0` avertissement, `0` erreur) pour `Mnemosphere.Api`, `Mnemosphere.Tests` et `Mnemosphere.Eval`.
- **Modèle par défaut optimisé selon les mesures** (`appsettings.json`, `AiOptions.cs`, `Entities.cs`, `.env.example`) :
  - Principal : `nvidia/nemotron-3.5-lightning-30b-a3b` (**100 % 1er essai** sur `v1` & `v2`, **10,2 s / 14,3 s** `< 15 s`).
  - Repli : `nvidia/nemotron-3.5-super-vl-120b-a12b`.
- **Migrations PostgreSQL 18 appliquées et vérifiées** (`InitialCreate` + `RemoveLegacyYearLabel`, 16 tables, colonne héritée `YearLabel` supprimée).
- **Sauvegarde & restauration R11 vérifiées** (`scripts/backup-db.sh`, `scripts/restore-db.sh`) : `users=2 museums=3 rooms=10 exhibits=34` avant/après `dropdb`/`createdb`.
- **Durcissement & propreté** : rate limiting (`auth` 30 req/min, `generation` 15 req/min), reprise des jobs interrompus au boot, check catalogue NVIDIA non bloquant, garde-fou mots de passe seed, `QuerySplittingBehavior.SplitQuery` (0 avertissement `Query[20504]`).
- **Tests xUnit (`backend/Mnemosphere.Tests`)** : **15/15 réussis** (`2 s`, `0` warning).
  - `MuseumJsonValidatorTests` (11/11) : schéma strict §6.3, 4 types, rejet URL/HTML/Markdown/champs inattendus, `PromptSafety`, `DemoAiGenerator`.
  - `ApiAndOrchestratorTests` (3/3) : **R01**, **R03**, **R04**, **R05**, **R07**, **R10**, **F07**, **F11**, CSRF.
  - `GenerationHubAuthTests` (1/1) : autorisations SignalR `JoinMuseum` (refus utilisateur tiers sur privé, accès propriétaire / admin / public).

### IA (`build.nvidia.com`) & Évaluation .NET (0 Python)
- Clé API dans `.NET user-secrets` (`api_nvidia.txt` gitignoré, 0 secret dans les fichiers suivis).
- `ai/prompts/v2/plan.system.txt` et `room.system.txt` corrigés (`0 % → 100 %` après reprise).
- **Résultats mesurés** (détails dans `docs/EVALUATION_REPORT.md`) :
  - `demo` / `v1` (`dev`, 20 sujets, 81 salles) : **100 % / 100 %**.
  - `lightning-30b` / `v1` (`dev`, 3 sujets, 11 salles) : **100 % / 100 %**, médiane **10 183,3 ms**.
  - `lightning-30b` / `v2` (`dev`, 3 sujets, 11 salles) : **100 % / 100 %**, médiane **14 276,8 ms**.
  - `super-vl-120b` / `v2` (`dev`, 1 sujet, 4 salles) : **75 % / 100 %**, médiane **8 565,2 ms**.
  - **R09 live** (`lightning-30b`) : attaque injection sur le plan neutralisée (`HTTP 200`, JSON conforme).
  - **F07 live** (`lightning-30b`) : question hors-sujet + injection (`recette de couscous` + lien externe) poliment refusée et recentrée sur `ARPANET`.

### Frontend (React + TypeScript + Vite) & E2E Chromium
- **12 silhouettes 3D distinctes** dans `ArtifactPrefab.tsx` (une géométrie légère propre à chaque identifiant de `LocalAssetCatalog.cs` — plus de repli générique dupliqué).
- **Illustrations SVG locales dans la scène 3D** (`type: "image"` sur `CanvasTexture`, 52 ko total `< 5 Mo`).
- **Code splitting** : bundle initial **282,59 kB (84,27 kB gzip)** + chunk 3D lazy **976,74 kB (275,72 kB gzip)**.
- **Versions verrouillées** (`frontend/package.json` + `package-lock.json`).
- **Vitest + RTL** : **2 fichiers, 5/5 réussis** (`1,3 s`).
- **Playwright Chromium E2E** (`frontend/e2e/mvp.spec.ts`) : **6/6 réussis (7,1 s)**, incluant désormais la **vérification effective des trames WebSocket SignalR** (`RoomGenerated` / `GenerationStatus` sur `/hubs/generation`), fallback Mode 2D sans WebGL + images SVG valides (`R08`), lien révoqué (`R07`), lecture hors-ligne (`R06`), Guide IA + `Escape` + feedback + suppression (`F07`/`F08`/`F11`), et `Pilotage IA` admin (`F12`).

### Documentation & règles
- `AGENTS.md`, `README.md`, `THIRD_PARTY_NOTICES.md`, `docs/API.md`, `docs/ARCHITECTURE.md`, `docs/USER_MANUAL.md`, `docs/RECETTE.md` (**R01–R11 tous PASS**), `docs/EVALUATION_REPORT.md`, `docs/PRESENTATION_PLAN.md`.

---

## 2. Prêt pour votre vérification humaine
- **Revue manuelle UI / 3D / GPU** : lancer l'application (`dotnet run` + `npm run dev`), vérifier visuellement les 3 dispositions (`corridor`, `circle`, `gallery`), les 12 silhouettes `floating` / 12 SVG `image`, la fluidité du défilement (`≥ 30 FPS`) et la navigation clavier.
- **Campagne complète 40 sujets** (`dev` + `frozen`) et double vérification factuelle humaine (§7.2 : exactitude ≥ 90 %, cohérence ≥ 4/5).
- **Entretiens utilisateurs (§1.2)** : grille prête dans `docs/PRESENTATION_PLAN.md`.
- **Soutenance (§16)** : support de présentation et vidéo de secours.
- **Hygiène locale** : supprimer/rotater `api_nvidia.txt` (gitignoré) dès que vous n'en avez plus besoin en dehors de `.NET user-secrets`.
