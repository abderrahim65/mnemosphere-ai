# Mnemosphere
Spec: docs/Mnemosphere-Cahier-des-charges.pdf
Spec: api_nvidia.txt

## Rules
- Build the MVP only (F01-F12). No complementary features.
- Stack: React + TypeScript + Vite in /frontend, ASP.NET Core (.NET 10)
  in /backend, PostgreSQL with EF Core. No Python, no Angular.
- AI calls only from the backend. Model ID in config, API key in
  .NET user-secrets, never in code or Git.
- UI text in French.
- One small task at a time. Build and test it before the next one.
- Never say something works unless you ran it. Don't invent packages,
  APIs or model IDs: check them.
- If something is unclear, ask.

## Room JSON (validate on the server, reject anything else)
```json
{
  "title": "string",
  "mood": "blueprint | warm | night",
  "layout": "corridor | circle | gallery",
  "exhibits": [
    { "type": "text", "title": "string", "text": "string" },
    { "type": "image", "title": "string", "text": "string", "assetId": "string" },
    { "type": "timeline", "title": "string", "events": [{ "date": "string", "label": "string" }] },
    { "type": "floating", "title": "string", "text": "string", "assetId": "string" }
  ]
}
```
assetId must exist in the local asset list.

## Resuming
Read docs/PROGRESS.md before doing anything. Update it after every
finished task, and commit.