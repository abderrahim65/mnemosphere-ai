# Architecture et diagrammes UML — Mnemosphere

## 1. Diagramme de déploiement
```mermaid
flowchart LR
  Browser["Navigateur (React + Vite + R3F + SignalR)"]
  API["API ASP.NET Core (.NET 10)\nIdentity + SignalR + GenerationWorker"]
  DB[("PostgreSQL 18\n(Repli SQLite en dev hors-ligne)")]
  NVIDIA["build.nvidia.com\nAPI compatible OpenAI (HTTPS)"]

  Browser -- "REST /api + Cookies HttpOnly + CSRF" --> API
  Browser -- "WebSocket /hubs/generation" --> API
  API -- "EF Core (Npgsql)" --> DB
  API -- "HTTPS + Bearer (user-secrets)" --> NVIDIA
```

## 2. Diagramme de cas d'utilisation
```mermaid
flowchart LR
  Visiteur((Visiteur))
  Utilisateur((Utilisateur))
  Admin((Administrateur))

  UC1["Consulter musées publics / partagés"]
  UC2["S'inscrire / se connecter (F01)"]
  UC3["Générer un musée 3-6 salles (F02-F04)"]
  UC4["Visiter en 3D ou mode 2D (F05, F06, F10)"]
  UC5["Interroger le guide IA (F07)"]
  UC6["Gérer sa bibliothèque et partage (F08-F09)"]
  UC7["Envoyer un avis / signalement (F11)"]
  UC8["Piloter modèles, prompts et rollback (F12)"]
  UC9["Gérer comptes, quotas et signalements"]

  Visiteur --> UC1
  Visiteur --> UC4
  Visiteur --> UC2

  Utilisateur --> UC1
  Utilisateur --> UC3
  Utilisateur --> UC4
  Utilisateur --> UC5
  Utilisateur --> UC6
  Utilisateur --> UC7

  Admin --> UC8
  Admin --> UC9
  Admin --> UC1
```

## 3. Diagramme de classes (modèle de données §9)
```mermaid
classDiagram
  class ApplicationUser {
    +Guid Id
    +string Email
    +string DisplayName
    +bool IsActive
    +int DailyQuota
  }
  class Museum {
    +Guid Id
    +string Topic
    +string Title
    +string Summary
    +int TargetRoomCount
    +MuseumStatus Status
    +MuseumVisibility Visibility
    +string ShareToken
    +string IdempotencyKey
    +string ModelUsed
    +string PromptVersion
    +string SchemaVersion
  }
  class Room {
    +Guid Id
    +int OrderIndex
    +string Title
    +string Mood
    +string Layout
    +string Narration
  }
  class Exhibit {
    +Guid Id
    +int OrderIndex
    +string Type
    +string Title
    +string Text
    +string AssetRef
  }
  class GuideMessage {
    +Guid Id
    +string Question
    +string Answer
    +string ModelUsed
    +string PromptVersion
  }
  class GenerationRun {
    +Guid Id
    +string Model
    +bool FallbackUsed
    +int RoomsAttempted
    +int RoomsValidFirstTry
    +int RoomsValidAfterRetry
    +long DurationMs
    +long FirstRoomLatencyMs
    +GenerationRunStatus Status
  }
  class Feedback {
    +Guid Id
    +bool IsHelpful
    +string Reason
    +string Comment
    +FeedbackStatus Status
  }
  class AiConfiguration {
    +int Id
    +string ActiveModel
    +string FallbackModel
    +string ActivePromptVersion
    +string PreviousModel
    +string PreviousPromptVersion
  }

  ApplicationUser "1" --> "*" Museum : possède
  Museum "1" --> "*" Room : contient
  Room "1" --> "*" Exhibit : expose
  Museum "1" --> "*" GenerationRun : trace
  Exhibit "1" --> "*" GuideMessage : reçoit
  ApplicationUser "1" --> "*" GuideMessage : pose
  Museum "1" --> "*" Feedback : évalue
  Exhibit "0..1" --> "*" Feedback : cible
```

## 4. Diagramme de séquence — Génération progressive d'un musée (F03–F04)
```mermaid
sequenceDiagram
  actor U as Utilisateur
  participant FE as React (GeneratePage)
  participant API as ASP.NET Core API
  participant Q as GenerationWorker
  participant AI as build.nvidia.com
  participant DB as PostgreSQL
  participant Hub as SignalR Hub

  U->>FE: Saisit sujet + 3-6 salles
  FE->>API: POST /api/museums (Idempotency-Key + X-CSRF-TOKEN)
  API->>DB: Vérifie idempotence & quota, crée Museum (Queued)
  API-->>FE: 202 Accepted (museumId)
  FE->>Hub: JoinMuseum(museumId)
  API->>Q: Enqueue(GenerationJob)
  Q->>AI: Prompt plan (JSON strict)
  AI-->>Q: Plan JSON
  Q->>DB: Valide & enregistre PlanJson
  Q->>Hub: PlanReady
  loop Pour chaque salle restante
    Q->>AI: Prompt salle (JSON strict)
    AI-->>Q: Salle JSON
    Q->>Q: MuseumJsonValidator.ValidateRoom()
    alt JSON invalide (1 seul retry)
      Q->>AI: Retry avec FallbackModel + erreurs
    end
    Q->>DB: Sauvegarde Room + Exhibits
    Q->>Hub: RoomGenerated (streaming)
    Hub-->>FE: Affiche la salle immédiatement
  end
  Q->>DB: Museum.Status = Completed, ferme GenerationRun
  Q->>Hub: GenerationStatus(Completed)
```

## 5. Décision d'architecture IA : `HttpClient` vs `Microsoft.Extensions.AI`
Le cahier des charges (§8) mentionne `Microsoft.Extensions.AI` avec le client OpenAI. L'implémentation actuelle utilise un `HttpClient` typé (`RoutedAiCompletionClient`) ciblant l'endpoint compatible OpenAI de `build.nvidia.com` (`/v1/chat/completions`) pour deux raisons techniques vérifiées en réel :
- Les modèles Nemotron 3.5 actifs (`nvidia/nemotron-3.5-super-vl-120b-a12b`, `nvidia/nemotron-3.5-lightning-30b-a3b`) exigent le paramètre spécifique NVIDIA `chat_template_kwargs: { "enable_thinking": false }` afin d'émettre du JSON directement dans `message.content` plutôt que dans `reasoning_content`.
- Aucune dépendance externe hors cache NuGet local n'est ajoutée, et la gestion des codes HTTP `429` (`Retry-After`), du repli modèle (`FallbackModel`) et de la validation stricte (`MuseumJsonValidator`) reste entièrement maîtrisée côté serveur.
