# Mnemosphere

Application web MVP (F01–F12) qui transforme un sujet en français en musée 3D explorable par défilement, généré par IA sous forme de JSON strict validé côté serveur.

## Stack
- **Frontend (`/frontend`)** : React, TypeScript, Vite, React Three Fiber, drei, GSAP ScrollTrigger, Lenis, SignalR client
- **Backend (`/backend/Mnemosphere.Api`)** : ASP.NET Core (.NET 10), ASP.NET Core Identity, SignalR, EF Core (`Npgsql` pour PostgreSQL + repli `SQLite` en développement hors-ligne)
- **IA** : Appels serveur uniquement vers `build.nvidia.com` (API compatible OpenAI) avec clé dans `.NET user-secrets` et modèles vérifiés (`nvidia/nemotron-3.5-super-vl-120b-a12b`, repli `nvidia/nemotron-3.5-lightning-30b-a3b`).
- **Tests** : xUnit (`/backend/Mnemosphere.Tests`), Vitest (`/frontend`), configuration Playwright (`/frontend/playwright.config.ts`).

## Configuration locale des secrets (ne jamais commiter de clé)
```bash
dotnet user-secrets set "AI:Provider" "Nvidia" --project backend/Mnemosphere.Api/Mnemosphere.Api.csproj
dotnet user-secrets set "AI:ApiKey" "<VOTRE_CLE_BUILD_NVIDIA>" --project backend/Mnemosphere.Api/Mnemosphere.Api.csproj
```
Pour un démarrage local hors-ligne sans appel réseau : définissez `AI:Provider` à `"Demo"`.

## Démarrage
### Base de données PostgreSQL (recommandée)
```bash
docker compose up -d postgres
DB_PROVIDER=Postgres dotnet ef database update --project backend/Mnemosphere.Api/Mnemosphere.Api.csproj
```
En `Development`, `appsettings.Development.json` active un repli SQLite (`mnemosphere.db`) lorsque PostgreSQL n'est pas démarré.

### Backend (.NET 10)
```bash
cd backend/Mnemosphere.Api
dotnet run
```
L'API écoute sur `http://localhost:5080` et amorce 2 musées d'exemple publics ainsi que les comptes de démonstration :
- Utilisateur : `etudiant@mnemosphere.local` / `Etudiant!Mnemo2026` (modifiable via `SEED_USER_PASSWORD`)
- Administrateur : `admin@mnemosphere.local` / `Admin!Mnemo2026` (modifiable via `SEED_ADMIN_PASSWORD`)

### Frontend (React + Vite)
```bash
cd frontend
npm install
npm run dev
```
L'interface est accessible sur `http://localhost:5173` (proxy `/api` et `/hubs` vers `http://localhost:5080`).

## Tests
```bash
dotnet test backend/Mnemosphere.Tests/Mnemosphere.Tests.csproj
cd frontend && npm run build && npm test
```

## Contrats essentiels
- Schémas JSON : `ai/schemas/museum-plan.v1.schema.json`, `ai/schemas/museum-room.v1.schema.json`
- Prompts versionnés : `ai/prompts/v1/`, `ai/prompts/v2/`
- Jeu de 40 sujets d'évaluation : `ai/eval/topics.json`
- Licences tierces : `THIRD_PARTY_NOTICES.md`

> Tout contenu généré par IA est affiché avec la mention **« Contenu généré par IA, à vérifier auprès de sources fiables. »**.
