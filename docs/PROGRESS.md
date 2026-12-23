# Progress

## Done and verified
- **Room JSON aligned to Cahier des charges (`docs/Mnemosphere-Cahier-des-charges.pdf` §6.3, §9, F05, F06)** + `AGENTS.md`:
  - `mood`: `blueprint | warm | night`
  - `layout`: `corridor | circle | gallery`
  - `exhibits[].type`: `text | image | timeline | floating`
  - `exhibits[]`: strict `{ type, title, text, assetId? }` (no `events[]`, no `yearLabel`, no `assetRef`, no unknown fields, no URLs/HTML/code fences).
  - Updated JSON schemas (`ai/schemas/`), prompts (`ai/prompts/v1`, `v2`), backend (`LocalAssetCatalog`, `Dtos`, `MuseumJsonValidator`, `AiProvider`, `GenerationWorker`, `MuseumMapper`, `SeedData`), and frontend (`types/api.ts`, `utils/museum.ts`, components, pages).
- **No Python rule applied**: removed `ai/eval/evaluate.py`.
- **Secrets secured properly**:
  - Added `api_nvidia.txt` to `.gitignore`.
  - Added `<UserSecretsId>` to `backend/Mnemosphere.Api/Mnemosphere.Api.csproj`.
  - Stored NVIDIA API key and `AI:Provider=Nvidia` in `.NET user-secrets` only (never in code or Git).
- **Live NVIDIA catalog checked & verified**:
  - Previous candidate IDs (`nvidia/nemotron-3-super-120b-a12b`, `meta/llama-3.3-70b-instruct`) are not in the live `build.nvidia.com` catalog.
  - Configured verified live models: primary `nvidia/nemotron-3.5-super-vl-120b-a12b`, fallback `nvidia/nemotron-3.5-lightning-30b-a3b`, with `chat_template_kwargs: { enable_thinking: false }`.
- **SQLite dev-mode runtime bugs fixed**: fixed `DateTimeOffset` `OrderBy`/`OrderByDescending` and `CountUserGenerationsTodayAsync` in `backend/Mnemosphere.Api/Endpoints/ApiEndpoints.cs` while keeping server-side SQL on PostgreSQL.
- **Backend build & tests passed**:
  - `dotnet build backend/Mnemosphere.Api/Mnemosphere.Api.csproj --no-restore`: `0` warnings, `0` errors.
  - `dotnet test backend/Mnemosphere.Tests/Mnemosphere.Tests.csproj`: **11/11 passed** (strict Room JSON validation, Cahier des charges example, injection sanitization, Demo generator).
- **Live NVIDIA + API end-to-end smoke test passed** (`http://127.0.0.1:5081`, SQLite + live `build.nvidia.com`):
  - `GET /api/health` -> `200` (`providerMode: "Nvidia"`, `liveApiConfigured: true`).
  - `GET /api/museums/public` -> `200` (fixed).
  - `POST /api/auth/login` (student & admin) -> `200` (fixed).
  - `GET /api/admin/ai-status` as student -> `403`.
  - `POST /api/museums` without CSRF -> `400`.
  - Duplicate `Idempotency-Key` -> returns same museum ID.
  - Live 3-room generation (`nvidia/nemotron-3.5-super-vl-120b-a12b`) -> progressed `0 -> 1 -> 2 -> 3` -> `Completed` (`err: null`), valid Cahier des charges JSON with `timeline` (`title`+`text`), `image` (`assetId: "network-nodes"`), `floating` (`assetId: "circuit-matrix"`).
  - Share link: `200` when active, `404` after revocation.
  - Delete test museum -> `204`.
  - Admin `GET /api/admin/ai-status` -> `200` (`firstTryValidRatePct: 100`, `afterRetryValidRatePct: 100`, `medianFirstRoomLatencyMs: 1065`).
- **Frontend MVP completed, built, and unit-tested**:
  - Added `src/App.tsx` and pages: `HomePage`, `AuthPage`, `GeneratePage` (SignalR + polling fallback + idempotency key), `LibraryPage`, `MuseumViewerPage` (3D/2D toggle, WebGL fallback, share/revoke, resume, feedback, AI guide drawer), `AdminPage` (F12).
  - Replaced remote `@react-three/drei` `<Text>` CDN font dependency in `MuseumScene3D.tsx` with local offline `CanvasTexture` signage.
  - `npm install && npm run build` (`tsc -b && vite build`): succeeded (`dist/` built in 2.67 s).
  - `npm test` (Vitest): **3/3 passed**.
- **Docs added**: `README.md`, `THIRD_PARTY_NOTICES.md` (incl. GSAP Standard License note).

## Known limitations / remaining verification
- **PostgreSQL live migration not run yet**: PostgreSQL is not running locally (`/var/run/postgresql:5432 - no response`); `InitialCreate` migration targets PostgreSQL and should be tested once `docker compose up -d postgres` is started.
- **Browser UI / Playwright E2E not executed yet**: `playwright.config.ts` exists, but no E2E spec files have been run against a live Chromium browser yet.
- **Optional cleanup**: EF Core logs 4 `Query[20504]` warnings on SQLite seed queries (no runtime failures). Vite warns that the JS bundle is >500 kB (can be code-split later with dynamic imports).
- **Backup/restore scripts & UML diagrams** from §16 deliverables are not created yet.
- **Secret hygiene reminder**: `api_nvidia.txt` is gitignored locally — consider deleting it once you confirm `.NET user-secrets` covers your local setup, and rotate the key if it was ever shared outside this machine.
