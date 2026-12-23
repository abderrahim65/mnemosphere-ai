# Support de soutenance & protocole d'entretiens — Mnemosphere

## 1. Plan de démonstration de 8 minutes (§16)

| Minute | Séquence | Actions concrètes à montrer |
|---|---|---|
| 0:00 – 1:00 | **Problème & concept** | Présenter le besoin (long texte vs visite structurée) et le principe clé : l'IA ne génère aucun modèle 3D, uniquement du JSON validé assemblé avec des éléments préfabriqués locaux. |
| 1:00 – 4:00 | **Génération progressive & visite 3D** | Connexion sur `/auth`, saisie d'un sujet sur `/generate` (3–6 salles), affichage progressif SignalR (R02), ouverture de la scène 3D (couloir, cercle, galerie ouverte, illustrations SVG locales + objets flottants). Navigation par défilement et touches `←` / `→`. |
| 4:00 – 6:00 | **Guide IA, retours & partage** | Clic sur un objet exposé, question au guide IA contextuel (F07), bouton « Utile / Signaler » (F11), création puis révocation d'un lien public (F09 / R07). |
| 6:00 – 8:00 | **Évaluation, versionnement & mode dégradé** | Passage sur `/admin` (Pilotage IA F12 : taux JSON, latence, rollback R10, journal d'audit), présentation des rapports `ai/eval/reports/`, bascule en **Mode 2D** (WebGL off / R08) et rappel de la mention « Contenu généré par IA, à vérifier ». |

### Plan de secours hors-ligne (en cas de coupure réseau le jour J)
- Démarrer l'API avec `AI_PROVIDER=Demo` et les deux musées pré-amorcés (`demo-internet-2026`, `demo-imprimerie-2026`).
- Tous les assets SVG (52 ko) et textures 3D (`CanvasTexture`) sont 100 % locaux.

---

## 2. Grille d'entretiens utilisateurs (§1.2 — à remplir par l'équipe)

> Aucune donnée fictive n'est inscrite ici. Compléter après au moins 5 entretiens avec étudiants / enseignants.

| # | Profil (étudiant / enseignant) | Date | Hypothèse 1 : texte long difficile à retenir | Hypothèse 2 : visite 3D manuelle trop coûteuse | Hypothèse 3 : chatbot peu structuré / partageable | Observations clés & citation |
|---|---|---|---|---|---|---|
| 1 | | | /5 | /5 | /5 | |
| 2 | | | /5 | /5 | /5 | |
| 3 | | | /5 | /5 | /5 | |
| 4 | | | /5 | /5 | /5 | |
| 5 | | | /5 | /5 | /5 | |
