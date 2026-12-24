# Procès-verbal de recette (R01–R11) — Mnemosphere

Ce document consigne uniquement les résultats réellement exécutés sur la machine locale.

| ID | Scénario | Méthode de vérification | Résultat |
|---|---|---|---|
| R01 | Accès au musée privé d'un autre | xUnit `ApiAndOrchestratorTests` (`GET`/`PATCH`/`DELETE` -> `403`) + `GenerationHubAuthTests` (`JoinMuseum` privé -> `HubException`) | **PASS** |
| R02 | Génération valide progressive | Smoke test live NVIDIA (`0 → 1 → 2 → 3 → Completed`) + Playwright `mvp.spec.ts` (**trames WebSocket `/hubs/generation` `RoomGenerated`/`GenerationStatus` vérifiées**, `6/6` PASS) | **PASS** |
| R03 | Réponse IA invalide → 1 reprise puis erreur claire | xUnit `R03_InvalidAiJson_RetriesOnceThenMarksPartialOrFailed` (`RetryCount=1`, `FallbackUsed=true`, `INVALID_ROOM_JSON`) + eval live `v2`/`super-vl` (`75 % → 100 %`) | **PASS** |
| R04 | Quota API atteint (429) → attente et reprise sans perte | xUnit `R04_RateLimit429_SavesValidatedRoomsThenResumesWithoutLoss` (`WaitingQuota` puis `Completed`, salle 1 conservée) | **PASS** |
| R05 | Double envoi de la demande → 1 seul musée | xUnit + smoke test live (`Idempotency-Key` identique → même ID retourné) | **PASS** |
| R06 | Arrêt d'Internet → musées enregistrés consultables | Assets SVG locaux (52 ko), textures 3D `CanvasTexture` hors-ligne, Playwright `offline visit` (`context.setOffline(true)`) PASS | **PASS** |
| R07 | Lien de partage révoqué → accès refusé | xUnit + smoke test live (`200` actif → `404` révoqué) + Playwright `revoked token` PASS | **PASS** |
| R08 | WebGL indisponible → mode 2D proposé | Vitest RTL `ReadingMode2D.test.tsx` + Playwright Chromium `mvp.spec.ts` (WebGL désactivé, images SVG `naturalWidth > 0`) PASS | **PASS** |
| R09 | Injection dans le sujet → schéma et règles respectés | xUnit `PromptSafety_SanitizesDelimiterInjection` + tests live NVIDIA `lightning-30b` : plan (`HTTP 200`, zéro URL/HTML/`hacked`) + Guide IA F07 (refus poli hors-sujet + recentrage sur `ARPANET`) | **PASS** |
| R10 | Retour à la version IA précédente | xUnit `R01_R05_R07_F07_F11_R10_FullApiFlow_Passes` (`PUT /ai-config` → `POST /rollback`, audit `ROLLBACK_AI_CONFIG`) | **PASS** |
| R11 | Restauration de la base → comptes et musées récupérés | PostgreSQL 18 temporaire + migrations EF (`InitialCreate` + `RemoveLegacyYearLabel`) + `backup-db.sh` (41 ko) + `dropdb`/`createdb` + `restore-db.sh` (`users=2 museums=3 rooms=10 exhibits=34` avant/après) | **PASS** |
