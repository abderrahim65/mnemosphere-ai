# Manuel utilisateur & Guide d'installation — Mnemosphere

## 1. Installation locale

### Prérequis
- .NET SDK 10.0
- Node.js 22+ et npm
- Docker (recommandé pour PostgreSQL 18) ou PostgreSQL local
- Clé gratuite `build.nvidia.com` (optionnelle : le mode `Demo` fonctionne hors-ligne)

### Configuration de la clé API (ne jamais la mettre dans Git)
```bash
dotnet user-secrets set "AI:Provider" "Nvidia" --project backend/Mnemosphere.Api/Mnemosphere.Api.csproj
dotnet user-secrets set "AI:ApiKey" "<VOTRE_CLE>" --project backend/Mnemosphere.Api/Mnemosphere.Api.csproj
```

### Lancement de la base PostgreSQL
```bash
docker compose up -d postgres
DB_PROVIDER=Postgres ~/.dotnet/tools/dotnet-ef database update --project backend/Mnemosphere.Api/Mnemosphere.Api.csproj
```

### Sauvegarde et restauration (R11)
```bash
./scripts/backup-db.sh backups/demo.dump
./scripts/restore-db.sh backups/demo.dump
```

### Démarrage de l'application
1. Backend : `cd backend/Mnemosphere.Api && dotnet run` (`http://localhost:5080`)
2. Frontend : `cd frontend && npm install && npm run dev` (`http://localhost:5173`)

### Comptes de démonstration (environnement `Development`)
- Étudiant : `etudiant@mnemosphere.local` / `Etudiant!Mnemo2026`
- Administrateur : `admin@mnemosphere.local` / `Admin!Mnemo2026`

---

## 2. Parcours utilisateur

1. **Découvrir (`/`)** : consulte les expositions publiques sans connexion.
2. **Connexion / Inscription (`/auth`)** : crée un compte fictif ou se connecte.
3. **Générer un musée (`/generate`)** :
   - Saisissez un sujet en français (3 à 200 caractères).
   - Choisissez entre 3 et 6 salles.
   - Cliquez sur **Lancer la génération** : les salles validées apparaissent progressivement.
   - Si une génération s'interrompt (erreur ou quota 429), les salles déjà validées sont conservées et peuvent être reprises via **Reprendre la génération**.
4. **Visiter une exposition (`/museums/:id` ou `/shared/:token`)** :
   - **Visite 3D** : faites défiler la page ou utilisez les touches `←` / `→` pour avancer de salle en salle (couloir, cercle, galerie ouverte). Les illustrations `image` et objets `floating` sont chargés localement.
   - **Mode lecture 2D** : basculez à tout moment via **Mode 2D**. Si WebGL n'est pas disponible, le mode 2D s'active automatiquement.
   - **Guide IA contextuel** : cliquez sur un objet pour ouvrir sa fiche et poser une question limitée à ce contexte.
   - **Partage** : un musée est privé par défaut. Cliquez sur **Partager** pour générer un lien public, et sur **Révoquer le lien** pour couper immédiatement l'accès.
   - **Retours** : utilisez les boutons « Utile / Pas utile » pour signaler une imprécision.
5. **Ma bibliothèque (`/library`)** : listez, renommez, reprenez ou supprimez vos musées.
6. **Pilotage IA (`/admin`, administrateur)** : suivez les taux de JSON valides, la latence médiane, la part d'avis utiles, changez le modèle/version de prompt actif, déclenchez un **retour arrière (rollback)**, modérez les signalements et consultez le journal d'audit.

> Rappel : tout contenu généré par IA est affiché avec la mention « **Contenu généré par IA, à vérifier auprès de sources fiables.** ».
