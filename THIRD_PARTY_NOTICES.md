# Third-Party Notices

Mnemosphere prototype MVP — dependencies and local graphic assets.

## Backend (.NET 10)
- `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (10.0.16) — MIT License
- `Microsoft.AspNetCore.OpenApi` (10.0.16) — MIT License
- `Microsoft.EntityFrameworkCore.Design` (10.0.16) — MIT License
- `Microsoft.EntityFrameworkCore.Sqlite` (10.0.15) — MIT License
- `Npgsql.EntityFrameworkCore.PostgreSQL` (10.0.4) — PostgreSQL License
- `xunit` (2.9.3), `xunit.runner.visualstudio` (3.1.4), `Microsoft.NET.Test.Sdk` (17.14.1), `coverlet.collector` (6.0.4) — Apache-2.0 / MIT

## Frontend (React + Vite)
- `react`, `react-dom` — MIT License
- `react-router-dom` — MIT License
- `@microsoft/signalr` — MIT License
- `three`, `@react-three/fiber`, `@react-three/drei` — MIT License
- `lenis` — MIT License
- `lucide-react` — ISC License
- `gsap` — **Standard "No Charge" GSAP License** (vérifier les conditions sur https://gsap.com/standard-license/ avant tout usage commercial). Note : utilisation académique / prototypage gratuit uniquement.
- `vite`, `typescript`, `vitest`, `@testing-library/react`, `@testing-library/jest-dom`, `@playwright/test`, `jsdom` — MIT / Apache-2.0

## Local Graphic Assets (`frontend/public/assets/exhibits/`)
Les 12 planches SVG (`network-nodes`, `clockwork-astrolabe`, `printing-press`, `botanical-plate`, `marble-arch`, `circuit-matrix`, `stellar-atlas`, `acoustic-wave`, `geometric-monolith`, `prism-crystal`, `orbital-sphere`, `archival-scroll`) ont été créées spécifiquement pour le projet Mnemosphere (CC0-1.0 / Domaine public).

La scène 3D utilise des textures `CanvasTexture` générées localement dans le navigateur (aucune police ni ressource distante chargée pendant la visite hors-ligne).
