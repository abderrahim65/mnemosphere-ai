# Documentation des endpoints — Mnemosphere API

Toutes les routes préfixées `/api` acceptent et retournent du JSON.
Les requêtes authentifiées modifiant l'état (`POST`, `PUT`, `PATCH`, `DELETE`, hors `/api/auth/login` et `/api/auth/register`) exigent l'en-tête **`X-CSRF-TOKEN`** obtenu via `GET /api/auth/csrf`.

## Santé & catalogue local
| Méthode | Endpoint | Accès | Rôle |
|---|---|---|---|
| `GET` | `/api/health` | Public | État API, mode IA (`Nvidia`/`Demo`), fournisseur DB, modèle actif |
| `GET` | `/api/assets` | Public | Liste des 12 ressources graphiques locales et leurs licences |

## Authentification (F01)
| Méthode | Endpoint | Accès | Limitation | Rôle |
|---|---|---|---|---|
| `GET` | `/api/auth/csrf` | Public | — | Jeton anti-CSRF (`mnemosphere.csrf`, HttpOnly) |
| `POST` | `/api/auth/register` | Public | 30 req/min | Inscription (`User`), cookie `HttpOnly` |
| `POST` | `/api/auth/login` | Public | 30 req/min + lockout | Connexion par e-mail / mot de passe |
| `POST` | `/api/auth/logout` | Auth | — | Déconnexion |
| `GET` | `/api/auth/me` | Auth | — | Profil, rôles, quota quotidien et usage du jour |

## Musées & partage (F02–F06, F08–F09)
| Méthode | Endpoint | Accès | Rôle |
|---|---|---|---|
| `GET` | `/api/museums/public` | Public | Liste des expositions publiques terminées |
| `GET` | `/api/museums` | Auth | Liste des musées de l'utilisateur courant |
| `POST` | `/api/museums` | Auth (15/min) | Crée et enfile une génération (en-tête `Idempotency-Key`, quota quotidien) |
| `GET` | `/api/museums/{id}` | Propriétaire / Admin / Public | Détail complet (salles, objets, mention IA) |
| `PATCH` | `/api/museums/{id}` | Propriétaire / Admin | Renommer un musée (3–120 car.) |
| `DELETE` | `/api/museums/{id}` | Propriétaire / Admin | Supprimer un musée |
| `POST` | `/api/museums/{id}/resume` | Propriétaire / Admin | Reprendre une génération `Partial`/`Failed`/`WaitingQuota` sans perdre les salles validées |
| `POST` | `/api/museums/{id}/share` | Propriétaire / Admin | Activer le partage et générer un `shareToken` |
| `DELETE` | `/api/museums/{id}/share` | Propriétaire / Admin | Révoquer le lien (passe en `Private`) |
| `GET` | `/api/shared/{token}` | Public | Consultation lecture seule ; `404` si révoqué |

## Guide IA & retours (F07, F11)
| Méthode | Endpoint | Accès | Rôle |
|---|---|---|---|
| `GET` | `/api/exhibits/{id}/questions` | Propriétaire / Admin / Public | Historique des questions posées sur l'objet |
| `POST` | `/api/exhibits/{id}/questions` | Auth (20/min/user) | Interroger le guide IA strictement dans le contexte du musée/objet |
| `POST` | `/api/feedback` | Auth | Envoyer un avis « utile / pas utile » ou un signalement |

## Administration & Pilotage IA (F12 — rôle `Admin`)
| Méthode | Endpoint | Rôle |
|---|---|---|
| `GET` | `/api/admin/ai-status` | Métriques (% JSON 1er essai, % après reprise, latence médiane, taux utile), runs récents, journal d'audit |
| `PUT` | `/api/admin/ai-config` | Modifier modèle actif, modèle de repli et version de prompt (tracé) |
| `POST` | `/api/admin/ai-config/rollback` | Retour arrière vers la configuration précédente (tracé) |
| `GET` | `/api/admin/users` | Liste des comptes et quotas |
| `PATCH` | `/api/admin/users/{id}` | Activer/suspendre un compte ou ajuster `dailyQuota` (tracé) |
| `GET` | `/api/admin/feedback` | Liste des retours et signalements |
| `PATCH` | `/api/admin/feedback/{id}` | Mettre à jour le statut (`Open`, `Reviewed`, `Resolved`) (tracé) |

## Hub SignalR : `/hubs/generation`
- Authentification requise (`[Authorize]`).
- Méthodes serveur : `JoinMuseum(museumId)` (vérifie propriété, rôle admin ou visibilité publique), `LeaveMuseum(museumId)`.
- Événements poussés : `PlanReady`, `RoomGenerated`, `GenerationStatus`.
