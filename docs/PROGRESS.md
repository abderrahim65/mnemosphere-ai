# Progress & Audit — Mnemosphere

Audit mis à jour par rapport à `docs/Mnemosphere-Cahier-des-charges.pdf` (v1.0) et `AGENTS.md`.

---

## 1. Implémenté ET vérifié (exécuté réellement)

### Diapositives descriptives & anti-répétition (`v3`, nouveau)
- **Panneaux 3D riches et lisibles** (`frontend/src/components/MuseumScene3D.tsx`) :
  - `CanvasTexture` haute résolution (`1024×640`) sur panneaux élargis (`2.95×1.88`).
  - `text` : affiche désormais **l'intégralité du texte multi-lignes** (jusqu'à 8 lignes, au lieu du simple label `"Panneau texte"`).
  - `timeline` : pastille de date extraite automatiquement + barre verticale + récit complet (jusqu'à 7 lignes, au lieu de 52 car.).
  - `image` : illustration SVG locale en haut + badge **`ILLUSTRATION SYMBOLIQUE`** + bandeau légende avec titre et explication.
  - `floating` : cartel de socle affichant titre et description courte + 12 silhouettes 3D distinctes (`ArtifactPrefab.tsx`).
  - Mentions « Illustration symbolique locale » ajoutées dans `ReadingMode2D.tsx` et `GuideDrawer.tsx`.
- **Mémoire inter-salles & prompts `v3`** (`ai/prompts/v3/`, `PromptStore.cs`, `PromptSafety.cs`, `GenerationWorker.cs`, `Mnemosphere.Eval`) :
  - Injection du contexte `<deja_couvert>` (salles précédentes, titres déjà utilisés, `assetId` utilisés vs disponibles) dans chaque appel de salle.
  - `v3` défini comme version de prompt par défaut (`appsettings.json`, `AiOptions.cs`, `Entities.cs`). `v1` et `v2` restent disponibles pour comparaison et rollback.
  - Validateur `MuseumJsonValidator.ValidateRoom` enrichi (rétrocompatible) : rejette les titres dupliqués dans une salle ou entre salles et impose un minimum de 80 caractères pour `v3`.
  - `DemoAiGenerator` enrichi avec 6 étapes rédigées sans titres dupliqués ni textes génériques trop courts.
- **Vérification live `v3` sur `"l'histoire de casablanca"` (`nvidia/nemotron-3.5-lightning-30b-a3b`)** :
  - Textes : **moyenne 224 car. (min 178 car.)**, narrations **220–254 car.** (contre 39–70 car. en `v1`).
  - **0 titre dupliqué** (contre `Fondation de Casablanca` ×2, `1907` ×4, `Art Déco` ×4).
  - **3/3 ambiances** (`blueprint`, `warm`, `night`) et **3/3 dispositions** (`corridor`, `circle`, `gallery`).
  - **11/11 `assetId` uniques**.
  - *(Note honnête : le LLM peut encore commettre des imprécisions factuelles — ex. 1770 / 1999 — d'où l'importance de la mention IA et de la relecture humaine §7.2.)*
- **Diapositives de soutenance autonomes (`docs/slides.html`)** : 9 diapositives HTML/CSS/JS en français calées sur le plan 8 min (§16), navigation clavier (`←`/`→`, `Espace`, `F` plein écran), zéro CDN externe.

### Backend (.NET 10) & PostgreSQL 18
- **Compilation propre** : `dotnet build` (`0` warning, `0` error) pour `Mnemosphere.Api`, `Mnemosphere.Tests` et `Mnemosphere.Eval`.
- **Modèle par défaut** : `nvidia/nemotron-3.5-lightning-30b-a3b` (repli `nvidia/nemotron-3.5-super-vl-120b-a12b`).
- **Migrations PostgreSQL 18 vérifiées** (`InitialCreate` + `RemoveLegacyYearLabel`, 16 tables).
- **R11 sauvegarde & restauration vérifiées** (`backup-db.sh` / `restore-db.sh`).
- **Durcissement** : rate limiting, reprise au redémarrage, check catalogue NVIDIA non bloquant, `SplitQuery` (0 warning `Query[20504]`), `/api/health` retourne désormais `ActiveModel` et `ActivePromptVersion` depuis la DB, `usedAssetIds` suivi uniquement sur `image`/`floating`, retry feedback porté à 600 car.
- **Tests xUnit (`Mnemosphere.Tests`)** : **17/17 réussis** (`2 s`, incluant anti-répétition/longueur min `v3`, `CrossRoomMemory_PassesDejaCouvertAndOnlyTracksVisualAssets` et `GenerationHubAuthTests`).

### Frontend (React + TypeScript + Vite) & E2E
- **Build (`tsc -b && vite build`)** : réussi (`2,35 s`, bundle initial **283,44 kB / 84,47 kB gzip**, chunk 3D lazy **979,38 kB / 276,64 kB gzip**).
- **Vitest + RTL** : **2 fichiers, 5/5 réussis**.
- **TypeScript strict (`npm run typecheck`)** : `tsconfig.json` + `e2e/tsconfig.json` → **0 erreur**.
- **Playwright Chromium E2E** (`frontend/e2e/mvp.spec.ts`) : **6/6 réussis (7,9 s)** sur le code courant (trames WebSocket SignalR, fallback WebGL off → 2D, lien révoqué, offline, admin `Pilotage IA`).
- **Viewer (`MuseumViewerPage.tsx`)** : réinitialise `activeRoomIndex` et le tiroir `GuideDrawer` lors du changement de musée, et rafraîchit automatiquement après `Reprendre`.

### Documentation (§16)
- `AGENTS.md`, `README.md`, `THIRD_PARTY_NOTICES.md`, `docs/API.md`, `docs/ARCHITECTURE.md`, `docs/USER_MANUAL.md`, `docs/RECETTE.md` (**R01–R11 PASS**), `docs/EVALUATION_REPORT.md`, `docs/PRESENTATION_PLAN.md`, `docs/slides.html`.

---

## 2. Prêt pour votre vérification humaine
- **Revue manuelle UI / 3D / GPU** : lancer l'app (`dotnet run` + `npm run dev`), générer un nouveau musée en `v3` (les anciens musées en DB restent en `v1`) et vérifier visuellement les nouveaux panneaux 3D multi-lignes, les légendes d'illustration, les 3 dispositions et le FPS (`≥ 30 FPS`).
- **Campagne complète 40 sujets** (`dev` + `frozen`) et double vérification factuelle humaine (§7.2 : exactitude ≥ 90 %, cohérence ≥ 4/5).
- **Entretiens utilisateurs (§1.2)** : grille prête dans `docs/PRESENTATION_PLAN.md`.
- **Soutenance (§16)** : ouvrir `docs/slides.html` dans un navigateur et enregistrer la vidéo de secours.
- **Hygiène locale** : supprimer/rotater `api_nvidia.txt` (gitignoré) dès que vous n'en avez plus besoin en dehors de `.NET user-secrets`.
