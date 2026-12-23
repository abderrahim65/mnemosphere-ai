# Procès-verbal de recette (R01–R11) — Mnemosphere

Ce document consigne uniquement les résultats réellement exécutés sur la machine locale.

| ID | Scénario | Méthode de vérification | Résultat |
|---|---|---|---|
| R01 | Accès au musée privé d'un autre | xUnit `ApiAndOrchestratorTests.R01_R05_R07_F07_F11_R10_FullApiFlow_Passes` (`GET`/`PATCH`/`DELETE` -> `403`) | **PASS** |
| R02 | Génération valide progressive | Smoke test live NVIDIA (`nvidia/nemotron-3.5-super-vl-120b-a12b`) : progression `0 → 1 → 2 → 3 → Completed`, latence 1re salle ~1,06 s | **PASS (API/polling)** — test WebSocket SignalR navigateur à exécuter |
| R03 | Réponse IA invalide → 1 reprise puis erreur claire | xUnit `R03_InvalidAiJson_RetriesOnceThenMarksPartialOrFailed` (`RetryCount=1`, `FallbackUsed=true`, `INVALID_ROOM_JSON`) | **PASS** |
| R04 | Quota API atteint (429) → attente et reprise sans perte | xUnit `R04_RateLimit429_SavesValidatedRoomsThenResumesWithoutLoss` (`WaitingQuota` puis `Completed`, salle 1 conservée) | **PASS** |
| R05 | Double envoi de la demande → 1 seul musée | xUnit + smoke test live (`Idempotency-Key` identique → même ID retourné) | **PASS** |
| R06 | Arrêt d'Internet → musées enregistrés consultables | Assets SVG locaux (52 ko), textures 3D `CanvasTexture` hors-ligne, démo SQLite vérifiée | **PASS (partiel)** — vérification Chromium hors-ligne à faire |
| R07 | Lien de partage révoqué → accès refusé | xUnit + smoke test live (`200` actif → `404` révoqué) | **PASS** |
| R08 | WebGL indisponible → mode 2D proposé | Vitest RTL `ReadingMode2D.test.tsx` + spec Playwright `frontend/e2e/mvp.spec.ts` écrite | **PASS (composant)** — exécution Chromium restante |
| R09 | Injection dans le sujet → schéma et règles respectés | xUnit `PromptSafety_SanitizesDelimiterInjection` + rejet strict URL/HTML/champs inattendus | **PASS (unitaire)** — campagne `Mnemosphere.Eval` live 2 sujets `dev` : 8/8 salles valides au 1er essai |
| R10 | Retour à la version IA précédente | xUnit `R01_R05_R07_F07_F11_R10_FullApiFlow_Passes` (`PUT /ai-config` → `POST /rollback`, audit `ROLLBACK_AI_CONFIG`) | **PASS** |
| R11 | Restauration de la base → comptes et musées récupérés | Scripts `scripts/backup-db.sh` et `scripts/restore-db.sh` créés (`pg_dump`/`pg_restore`) | **À exécuter** (PostgreSQL non démarré localement) |
