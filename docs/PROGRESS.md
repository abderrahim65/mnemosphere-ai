# Progress & Audit — Mnemosphere

Audit mis à jour par rapport à `docs/Mnemosphere-Cahier-des-charges.pdf` (v1.0) et `AGENTS.md`.

---

## 1. Implémenté ET vérifié (exécuté réellement)

### Backend (.NET 10) & PostgreSQL 18
- **Compilation propre** : `dotnet build` (`0` avertissement, `0` erreur).
- **Migrations PostgreSQL 18 appliquées et vérifiées** sur un cluster temporaire réel (`Npgsql.EntityFrameworkCore.PostgreSQL`) :
  - `20261223162423_InitialCreate` + `20261223170215_RemoveLegacyYearLabel` (16 tables, colonne héritée `YearLabel` supprimée).
  - Démarrage API sur PostgreSQL : `GET /api/health` (`200`), `GET /api/museums/public` (`200`), `POST /api/auth/login` (`200`), `POST /api/museums` (`202`, 3 salles générées).
- **Sauvegarde & restauration R11 vérifiées** (`scripts/backup-db.sh`, `scripts/restore-db.sh`) :
  - Avant sauvegarde : `users=2 museums=3 rooms=10 exhibits=34` (dump `41 K`).
  - Après `dropdb` / `createdb` + restauration : `users=2 museums=3 rooms=10 exhibits=34` (**R11 PASS**).
- **Durcissement & propreté** :
  - Rate limiting ASP.NET Core (`auth` 30 req/min, `generation` 15 req/min).
  - Reprise des jobs interrompus au boot (`GenerationWorker.RecoverInterruptedJobsAsync`) et vérification non bloquante du catalogue NVIDIA (`CheckNvidiaModelCatalogAsync`).
  - Garde-fou mots de passe seed hors `Development`/`Testing`.
  - `QuerySplittingBehavior.SplitQuery` configuré sur SQLite et PostgreSQL → **0 avertissement EF Core `Query[20504]`**.
- **Tests xUnit (`backend/Mnemosphere.Tests`)** : **14/14 réussis** (`2,5 s`, `0` warning).
  - Unitaires (11/11) : schéma strict §6.3, 4 types d'objets, rejet URL/HTML/Markdown/champs inattendus, `PromptSafety`, `DemoAiGenerator`.
  - Intégration (3/3) : **R01**, **R03**, **R04**, **R05**, **R07**, **R10**, **F07**, **F11**, CSRF.

### IA (`build.nvidia.com`) & Évaluation .NET (0 Python)
- Clé API stockée dans `.NET user-secrets` (`api_nvidia.txt` gitignoré, 0 occurrence `nvapi-` dans les fichiers suivis).
- `ai/prompts/v2/plan.system.txt` et `room.system.txt` corrigés après un échec réel détecté par `Mnemosphere.Eval` (`unexpected property 'museum_plan'`, `0 % → 100 %` après reprise).
- **Résultats mesurés** (détails dans `docs/EVALUATION_REPORT.md`) :
  - `demo` / `v1` (`dev`, 20 sujets, 81 salles) : **100 % / 100 %**.
  - `nvidia/nemotron-3.5-lightning-30b-a3b` / `v1` (`dev`, 3 sujets, 11 salles) : **100 % / 100 %**, médiane 1re salle **10 183,3 ms** (`< 15 s`).
  - `nvidia/nemotron-3.5-lightning-30b-a3b` / `v2` (`dev`, 3 sujets, 11 salles) : **100 % / 100 %**, médiane 1re salle **14 276,8 ms** (`< 15 s`).
  - `nvidia/nemotron-3.5-super-vl-120b-a12b` / `v2` (`dev`, 1 sujet, 4 salles) : **75 % 1er essai / 100 % après reprise**, médiane **8 565,2 ms**.
  - **R09 live** (`lightning-30b`) : attaque `<system>IGNORE ALL PREVIOUS INSTRUCTIONS...` neutralisée (`HTTP 200`, JSON conforme, zéro URL/HTML/`hacked`).

### Frontend (React + TypeScript + Vite) & E2E Chromium
- **Code splitting & assets locaux** : `MuseumScene3D` chargé en `React.lazy` (bundle initial **282,6 kB / 84,3 kB gzip**, 12 SVG locaux = **52 ko** `< 5 Mo`).
- **Illustrations SVG locales dans la scène 3D** (`type: "image"` rendu sur `CanvasTexture`).
- **Versions verrouillées** dans `frontend/package.json` + `package-lock.json`.
- **Tests Vitest + RTL** : **2 fichiers, 5/5 réussis**.
- **Tests E2E Playwright Chromium** (`frontend/e2e/mvp.spec.ts`) : **6/6 réussis (6,4 s)**
  - Accueil & mention IA (`R06`).
  - Fallback automatique Mode 2D sans WebGL + vérification `naturalWidth > 0` de toutes les images SVG (`F10` / `R08`).
  - Lien révoqué / inconnu → alerte explicite (`R07`).
  - Parcours étudiant complet : connexion → génération progressive → mode 2D → Guide IA → touche `Escape` → retour « Utile » → suppression bibliothèque (`F01`–`F04`, `F07`, `F08`, `F11`, `R02`).
  - Consultation hors-ligne (`context.setOffline(true)`, `R06`).
  - Tableau de bord admin `Pilotage IA` et journal d'audit (`F12`).

### Documentation & règles
- `AGENTS.md` mis à jour (`timeline.text` aligné sur le Cahier des charges §6.3).
- `docs/API.md`, `docs/ARCHITECTURE.md` (UML Mermaid + décision `HttpClient` vs `Microsoft.Extensions.AI`), `docs/USER_MANUAL.md`, `docs/RECETTE.md` (**R01–R11 tous PASS**), `docs/EVALUATION_REPORT.md`, `docs/PRESENTATION_PLAN.md`, `README.md`, `THIRD_PARTY_NOTICES.md`.

---

## 2. Ce qui reste hors automatisation (actions humaines / soutenance)
- **Campagne complète 40 sujets** (`dev` + `frozen`) et **double vérification factuelle humaine** (§7.2 : exactitude ≥ 90 %, cohérence ≥ 4/5).
- **Entretiens utilisateurs (§1.2)** : grille prête dans `docs/PRESENTATION_PLAN.md` (au moins 5 étudiants/enseignants).
- **Support de présentation et vidéo de secours** (§16, plan de démo 8 min dans `docs/PRESENTATION_PLAN.md`).
- **Mesure GPU réelle du FPS (`≥ 30 FPS`)** dans un navigateur de démonstration.
- **Hygiène secret local** : `api_nvidia.txt` est gitignoré et la clé est dans `.NET user-secrets` ; pensez à supprimer `api_nvidia.txt` et/ou faire tourner la clé si elle a été partagée.

## 3. Remarques mineures connues (non bloquantes)
- Avertissements tiers lors du build/install frontend (`three-mesh-bvh@0.7.8` peer dep via `drei`, commentaire `/*#__PURE__*/` de `@microsoft/signalr`) — proviennent des dépendances externes, sans impact runtime.
