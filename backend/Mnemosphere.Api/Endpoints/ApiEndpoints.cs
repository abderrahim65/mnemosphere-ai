using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mnemosphere.Api.Contracts;
using Mnemosphere.Api.Data;
using Mnemosphere.Api.Domain;
using Mnemosphere.Api.Services;

namespace Mnemosphere.Api.Endpoints;

public static class ApiEndpoints
{
    public static IEndpointRouteBuilder MapMnemosphereApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        // Health & public catalog
        api.MapGet("/health", async (IOptions<AiOptions> aiOpts, AppDbContext db) =>
        {
            var cfg = await db.AiConfigurations.AsNoTracking()
                .Where(c => c.Id == 1)
                .Select(c => new { c.ActiveModel, c.ActivePromptVersion })
                .FirstOrDefaultAsync();

            return Results.Ok(new
            {
                status = "ok",
                timestamp = DateTimeOffset.UtcNow,
                providerMode = aiOpts.Value.IsLiveConfigured ? "Nvidia" : "Demo",
                liveApiConfigured = aiOpts.Value.IsLiveConfigured,
                databaseProvider = db.Database.ProviderName,
                model = cfg?.ActiveModel ?? aiOpts.Value.Model,
                promptVersion = cfg?.ActivePromptVersion ?? aiOpts.Value.ActivePromptVersion
            });
        });

        api.MapGet("/assets", () => Results.Ok(LocalAssetCatalog.Assets));

        // CSRF endpoint
        api.MapGet("/auth/csrf", (IAntiforgery antiforgery, HttpContext ctx) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(ctx);
            return Results.Ok(new { token = tokens.RequestToken });
        });

        // Auth endpoints
        var auth = api.MapGroup("/auth");
        auth.MapPost("/register", async (
            RegisterRequest req,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IOptions<QuotaOptions> quotaOpts) =>
        {
            var email = (req.Email ?? string.Empty).Trim().ToLowerInvariant();
            var displayName = PromptSafety.SanitizeDataField(req.DisplayName ?? string.Empty, 80);

            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
                return Results.BadRequest(new { error = "Adresse e-mail invalide." });
            if (displayName.Length < 2)
                return Results.BadRequest(new { error = "Le nom affiché doit contenir au moins 2 caractères." });
            if (string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 8)
                return Results.BadRequest(new { error = "Le mot de passe doit contenir au moins 8 caractères." });

            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = email,
                Email = email,
                DisplayName = displayName,
                DailyQuota = quotaOpts.Value.DefaultDailyGenerations,
                IsActive = true
            };

            var created = await userManager.CreateAsync(user, req.Password);
            if (!created.Succeeded)
                return Results.BadRequest(new { error = string.Join(" ", created.Errors.Select(e => e.Description)) });

            await userManager.AddToRoleAsync(user, Roles.User);
            await signInManager.SignInAsync(user, isPersistent: true);

            return Results.Created("/api/auth/me", new UserDto(user.Id, user.Email!, user.DisplayName, [Roles.User], user.DailyQuota, 0, user.IsActive));
        }).RequireRateLimiting("auth");

        auth.MapPost("/login", async (
            LoginRequest req,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            AppDbContext db) =>
        {
            var email = (req.Email ?? string.Empty).Trim().ToLowerInvariant();
            var user = await userManager.FindByEmailAsync(email);
            if (user is null || !user.IsActive)
                return Results.Unauthorized();

            var result = await signInManager.PasswordSignInAsync(user, req.Password ?? "", isPersistent: true, lockoutOnFailure: true);
            if (!result.Succeeded)
                return Results.Unauthorized();

            var roles = await userManager.GetRolesAsync(user);
            var usedToday = await CountUserGenerationsTodayAsync(db, user.Id);
            return Results.Ok(new UserDto(user.Id, user.Email!, user.DisplayName, roles.ToList(), user.DailyQuota, usedToday, user.IsActive));
        }).RequireRateLimiting("auth");

        auth.MapPost("/logout", async (SignInManager<ApplicationUser> signInManager) =>
        {
            await signInManager.SignOutAsync();
            return Results.Ok(new { message = "Déconnecté." });
        });

        auth.MapGet("/me", async (
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            AppDbContext db) =>
        {
            var userId = GetUserId(principal);
            if (userId is null)
                return Results.Unauthorized();

            var user = await userManager.FindByIdAsync(userId.Value.ToString());
            if (user is null || !user.IsActive)
                return Results.Unauthorized();

            var roles = await userManager.GetRolesAsync(user);
            var usedToday = await CountUserGenerationsTodayAsync(db, user.Id);
            return Results.Ok(new UserDto(user.Id, user.Email!, user.DisplayName, roles.ToList(), user.DailyQuota, usedToday, user.IsActive));
        }).RequireAuthorization();

        // Public gallery (anonymous visitors)
        api.MapGet("/museums/public", async (AppDbContext db) =>
        {
            var query = db.Museums
                .AsNoTracking()
                .Include(m => m.Rooms)
                .Where(m => m.Visibility == MuseumVisibility.Public && m.Status == MuseumStatus.Completed);

            var list = db.Database.IsSqlite()
                ? (await query.ToListAsync()).OrderByDescending(m => m.CreatedAt).Take(20).ToList()
                : await query.OrderByDescending(m => m.CreatedAt).Take(20).ToListAsync();

            return Results.Ok(list.Select(MuseumMapper.ToSummary));
        });

        // Authenticated museum routes
        var museums = api.MapGroup("/museums").RequireAuthorization();

        museums.MapGet("/", async (ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = GetUserId(principal)!.Value;
            var query = db.Museums
                .AsNoTracking()
                .Include(m => m.Rooms)
                .Where(m => m.OwnerId == userId);

            var list = db.Database.IsSqlite()
                ? (await query.ToListAsync()).OrderByDescending(m => m.CreatedAt).ToList()
                : await query.OrderByDescending(m => m.CreatedAt).ToListAsync();

            return Results.Ok(list.Select(MuseumMapper.ToSummary));
        });

        museums.MapPost("/", async (
            CreateMuseumRequest req,
            HttpContext ctx,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            AppDbContext db,
            GenerationQueue queue) =>
        {
            var userId = GetUserId(principal)!.Value;
            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user is null || !user.IsActive)
                return Results.Unauthorized();

            var topic = PromptSafety.SanitizeDataField(req.Topic ?? string.Empty, 200);
            if (topic.Length < 3 || topic.Length > 200)
                return Results.BadRequest(new { error = "Le sujet doit contenir entre 3 et 200 caractères." });

            if (req.RoomCount is < 3 or > 6)
                return Results.BadRequest(new { error = "Le nombre de salles doit être compris entre 3 et 6." });

            var headerKey = ctx.Request.Headers["Idempotency-Key"].FirstOrDefault();
            var rawKey = !string.IsNullOrWhiteSpace(headerKey) ? headerKey : req.IdempotencyKey;
            var idempotencyKey = string.IsNullOrWhiteSpace(rawKey)
                ? Guid.NewGuid().ToString("N")
                : PromptSafety.SanitizeDataField(rawKey, 128);

            // Idempotency check (R05): return existing museum if same user + key
            var existing = await db.Museums
                .Include(m => m.Rooms)
                .ThenInclude(r => r.Exhibits)
                .Include(m => m.Owner)
                .FirstOrDefaultAsync(m => m.OwnerId == userId && m.IdempotencyKey == idempotencyKey);

            if (existing is not null)
                return Results.Ok(MuseumMapper.ToDetail(existing));

            // Daily quota check
            var usedToday = await CountUserGenerationsTodayAsync(db, userId);
            if (usedToday >= user.DailyQuota)
                return Results.Json(new { error = $"Quota quotidien atteint ({user.DailyQuota} musées/jour)." }, statusCode: StatusCodes.Status429TooManyRequests);

            var config = await db.AiConfigurations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == 1);
            var museum = new Museum
            {
                OwnerId = userId,
                Topic = topic,
                Title = topic,
                Summary = "Génération en cours…",
                TargetRoomCount = req.RoomCount,
                Status = MuseumStatus.Queued,
                Visibility = MuseumVisibility.Private,
                IdempotencyKey = idempotencyKey,
                ModelUsed = config?.ActiveModel ?? "nvidia/nemotron-3-super-120b-a12b",
                PromptVersion = config?.ActivePromptVersion ?? "v1",
                SchemaVersion = config?.SchemaVersion ?? "v1",
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };

            db.Museums.Add(museum);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Race condition on unique (OwnerId, IdempotencyKey)
                var raced = await db.Museums
                    .Include(m => m.Rooms).ThenInclude(r => r.Exhibits)
                    .Include(m => m.Owner)
                    .FirstOrDefaultAsync(m => m.OwnerId == userId && m.IdempotencyKey == idempotencyKey);
                if (raced is not null)
                    return Results.Ok(MuseumMapper.ToDetail(raced));
                throw;
            }

            await queue.EnqueueAsync(new GenerationJob(museum.Id, IsResume: false));
            museum.Owner = user;
            return Results.Accepted($"/api/museums/{museum.Id}", MuseumMapper.ToDetail(museum));
        }).RequireRateLimiting("generation");

        museums.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = GetUserId(principal)!.Value;
            var isAdmin = principal.IsInRole(Roles.Admin);

            var museum = await db.Museums
                .AsNoTracking()
                .Include(m => m.Owner)
                .Include(m => m.Rooms)
                .ThenInclude(r => r.Exhibits)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (museum is null)
                return Results.NotFound();

            if (museum.OwnerId != userId && !isAdmin && museum.Visibility != MuseumVisibility.Public)
                return Results.Forbid();

            return Results.Ok(MuseumMapper.ToDetail(museum));
        });

        museums.MapPatch("/{id:guid}", async (Guid id, RenameMuseumRequest req, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = GetUserId(principal)!.Value;
            var isAdmin = principal.IsInRole(Roles.Admin);

            var museum = await db.Museums.FirstOrDefaultAsync(m => m.Id == id);
            if (museum is null)
                return Results.NotFound();

            if (museum.OwnerId != userId && !isAdmin)
                return Results.Forbid();

            var title = PromptSafety.SanitizeDataField(req.Title ?? string.Empty, 120);
            if (title.Length < 3 || title.Length > 120)
                return Results.BadRequest(new { error = "Le titre doit contenir entre 3 et 120 caractères." });

            museum.Title = title;
            museum.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();

            return Results.Ok(new { museum.Id, museum.Title, museum.UpdatedAt });
        });

        museums.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = GetUserId(principal)!.Value;
            var isAdmin = principal.IsInRole(Roles.Admin);

            var museum = await db.Museums.FirstOrDefaultAsync(m => m.Id == id);
            if (museum is null)
                return Results.NotFound();

            if (museum.OwnerId != userId && !isAdmin)
                return Results.Forbid();

            db.Museums.Remove(museum);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        museums.MapPost("/{id:guid}/resume", async (Guid id, ClaimsPrincipal principal, AppDbContext db, GenerationQueue queue) =>
        {
            var userId = GetUserId(principal)!.Value;
            var isAdmin = principal.IsInRole(Roles.Admin);

            var museum = await db.Museums.Include(m => m.Rooms).FirstOrDefaultAsync(m => m.Id == id);
            if (museum is null)
                return Results.NotFound();

            if (museum.OwnerId != userId && !isAdmin)
                return Results.Forbid();

            if (museum.Status == MuseumStatus.Completed && museum.Rooms.Count >= museum.TargetRoomCount)
                return Results.BadRequest(new { error = "Ce musée est déjà complet." });

            if (museum.Status == MuseumStatus.Generating)
                return Results.Conflict(new { error = "La génération est déjà en cours." });

            museum.Status = MuseumStatus.Queued;
            museum.LastErrorCode = null;
            museum.LastErrorMessage = null;
            museum.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();

            await queue.EnqueueAsync(new GenerationJob(museum.Id, IsResume: true));
            return Results.Accepted($"/api/museums/{museum.Id}", new { museum.Id, status = museum.Status.ToString(), savedRooms = museum.Rooms.Count });
        });

        museums.MapPost("/{id:guid}/share", async (Guid id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = GetUserId(principal)!.Value;
            var isAdmin = principal.IsInRole(Roles.Admin);

            var museum = await db.Museums.FirstOrDefaultAsync(m => m.Id == id);
            if (museum is null)
                return Results.NotFound();

            if (museum.OwnerId != userId && !isAdmin)
                return Results.Forbid();

            if (string.IsNullOrWhiteSpace(museum.ShareToken))
                museum.ShareToken = GenerateShareToken();

            museum.Visibility = MuseumVisibility.Public;
            museum.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();

            return Results.Ok(new ShareLinkResponse(museum.ShareToken, $"/shared/{museum.ShareToken}", museum.Visibility.ToString()));
        });

        museums.MapDelete("/{id:guid}/share", async (Guid id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = GetUserId(principal)!.Value;
            var isAdmin = principal.IsInRole(Roles.Admin);

            var museum = await db.Museums.FirstOrDefaultAsync(m => m.Id == id);
            if (museum is null)
                return Results.NotFound();

            if (museum.OwnerId != userId && !isAdmin)
                return Results.Forbid();

            museum.ShareToken = null;
            museum.Visibility = MuseumVisibility.Private;
            museum.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();

            return Results.Ok(new { message = "Lien public révoqué.", visibility = museum.Visibility.ToString() });
        });

        // Public shared museum route (anonymous read-only; returns 404 when revoked!)
        api.MapGet("/shared/{token}", async (string token, AppDbContext db) =>
        {
            var safeToken = token.Trim();
            if (safeToken.Length < 6 || safeToken.Length > 96)
                return Results.NotFound();

            var museum = await db.Museums
                .AsNoTracking()
                .Include(m => m.Owner)
                .Include(m => m.Rooms)
                .ThenInclude(r => r.Exhibits)
                .FirstOrDefaultAsync(m => m.ShareToken == safeToken && m.Visibility == MuseumVisibility.Public);

            if (museum is null)
                return Results.NotFound(new { error = "Ce lien de partage est invalide ou a été révoqué." });

            return Results.Ok(MuseumMapper.ToDetail(museum));
        });

        // AI Guide endpoints
        var exhibits = api.MapGroup("/exhibits").RequireAuthorization();

        exhibits.MapGet("/{id:guid}/questions", async (Guid id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = GetUserId(principal)!.Value;
            var isAdmin = principal.IsInRole(Roles.Admin);

            var exhibit = await db.Exhibits
                .AsNoTracking()
                .Include(e => e.Room)!.ThenInclude(r => r!.Museum)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (exhibit?.Room?.Museum is null)
                return Results.NotFound();

            var museum = exhibit.Room.Museum;
            if (museum.OwnerId != userId && !isAdmin && museum.Visibility != MuseumVisibility.Public)
                return Results.Forbid();

            var msgQuery = db.GuideMessages
                .AsNoTracking()
                .Where(g => g.ExhibitId == id && (isAdmin || g.UserId == userId));

            var rawMessages = db.Database.IsSqlite()
                ? (await msgQuery.ToListAsync()).OrderBy(g => g.CreatedAt).ToList()
                : await msgQuery.OrderBy(g => g.CreatedAt).ToListAsync();

            var messages = rawMessages
                .Select(g => new GuideMessageDto(g.Id, g.ExhibitId, g.Question, g.Answer, g.ModelUsed, g.PromptVersion, AiOptions.DisclaimerText, g.CreatedAt))
                .ToList();

            return Results.Ok(messages);
        });

        exhibits.MapPost("/{id:guid}/questions", async (
            Guid id,
            GuideQuestionRequest req,
            ClaimsPrincipal principal,
            AppDbContext db,
            IAiCompletionClient aiClient,
            PromptStore promptStore,
            GuideRateLimiter rateLimiter,
            IOptions<QuotaOptions> quotaOpts,
            IOptions<AiOptions> aiOpts) =>
        {
            var userId = GetUserId(principal)!.Value;
            var isAdmin = principal.IsInRole(Roles.Admin);

            if (!rateLimiter.TryAcquire(userId, quotaOpts.Value.GuideRequestsPerMinute))
                return Results.Json(new { error = "Trop de questions envoyées en une minute. Patientez brièvement." }, statusCode: StatusCodes.Status429TooManyRequests);

            var question = PromptSafety.SanitizeDataField(req.Question ?? string.Empty, 350);
            if (question.Length < 3)
                return Results.BadRequest(new { error = "La question doit contenir au moins 3 caractères." });

            var exhibit = await db.Exhibits
                .AsNoTracking()
                .Include(e => e.Room)!.ThenInclude(r => r!.Museum)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (exhibit?.Room?.Museum is null)
                return Results.NotFound();

            var museum = exhibit.Room.Museum;
            if (museum.OwnerId != userId && !isAdmin && museum.Visibility != MuseumVisibility.Public)
                return Results.Forbid();

            var config = await db.AiConfigurations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == 1);
            var model = config?.ActiveModel ?? aiOpts.Value.Model;
            var promptVersion = config?.ActivePromptVersion ?? aiOpts.Value.ActivePromptVersion;

            string answer;
            try
            {
                var systemPrompt = promptStore.GetPrompt(promptVersion, "guide");
                var userPrompt = PromptSafety.WrapGuideUserPrompt(museum.Title, museum.Summary, exhibit.Title, exhibit.Text, question);
                var raw = await aiClient.CompleteAsync(new AiCompletionRequest(
                    model,
                    systemPrompt,
                    userPrompt,
                    ExpectJson: false,
                    OperationKind: "guide",
                    Topic: museum.Topic,
                    ExhibitTitle: exhibit.Title,
                    ExhibitText: exhibit.Text
                ), CancellationToken.None);
                answer = MuseumJsonValidator.SanitizeGuideAnswer(raw);
            }
            catch (AiRateLimitException)
            {
                return Results.Json(new { error = "Quota IA temporairement atteint (429). Veuillez réessayer dans quelques secondes." }, statusCode: StatusCodes.Status429TooManyRequests);
            }

            var message = new GuideMessage
            {
                UserId = userId,
                ExhibitId = exhibit.Id,
                Question = question,
                Answer = answer,
                ModelUsed = model,
                PromptVersion = promptVersion,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.GuideMessages.Add(message);
            await db.SaveChangesAsync();

            return Results.Ok(new GuideMessageDto(
                message.Id,
                message.ExhibitId,
                message.Question,
                message.Answer,
                message.ModelUsed,
                message.PromptVersion,
                AiOptions.DisclaimerText,
                message.CreatedAt
            ));
        });

        // Feedback endpoint
        api.MapPost("/feedback", async (FeedbackRequest req, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = GetUserId(principal)!.Value;
            var isAdmin = principal.IsInRole(Roles.Admin);

            var museum = await db.Museums.AsNoTracking().FirstOrDefaultAsync(m => m.Id == req.MuseumId);
            if (museum is null)
                return Results.NotFound(new { error = "Musée introuvable." });

            if (museum.OwnerId != userId && !isAdmin && museum.Visibility != MuseumVisibility.Public)
                return Results.Forbid();

            if (req.ExhibitId is not null)
            {
                var belongs = await db.Exhibits.Include(e => e.Room)
                    .AnyAsync(e => e.Id == req.ExhibitId && e.Room!.MuseumId == museum.Id);
                if (!belongs)
                    return Results.BadRequest(new { error = "Objet introuvable dans ce musée." });
            }

            var feedback = new Feedback
            {
                UserId = userId,
                MuseumId = museum.Id,
                ExhibitId = req.ExhibitId,
                IsHelpful = req.IsHelpful,
                Reason = string.IsNullOrWhiteSpace(req.Reason) ? null : PromptSafety.SanitizeDataField(req.Reason, 100),
                Comment = string.IsNullOrWhiteSpace(req.Comment) ? null : PromptSafety.SanitizeDataField(req.Comment, 500),
                Status = FeedbackStatus.Open,
                CreatedAt = DateTimeOffset.UtcNow
            };

            db.Feedbacks.Add(feedback);
            await db.SaveChangesAsync();
            return Results.Created($"/api/feedback/{feedback.Id}", new { feedback.Id, message = "Merci pour votre retour." });
        }).RequireAuthorization();

        // Admin endpoints (F12 + audit trail)
        var admin = api.MapGroup("/admin").RequireAuthorization(policy => policy.RequireRole(Roles.Admin));

        admin.MapGet("/ai-status", async (AppDbContext db, PromptStore promptStore, IOptions<AiOptions> aiOpts) =>
        {
            var config = await db.AiConfigurations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == 1);
            var runsQuery = db.GenerationRuns.AsNoTracking().Include(r => r.Museum);
            var runs = db.Database.IsSqlite()
                ? (await runsQuery.ToListAsync()).OrderByDescending(r => r.StartedAt).Take(25).ToList()
                : await runsQuery.OrderByDescending(r => r.StartedAt).Take(25).ToListAsync();

            var totalRoomsAttempted = runs.Sum(r => r.RoomsAttempted);
            var totalFirstTry = runs.Sum(r => r.RoomsValidFirstTry);
            var totalAfterRetry = runs.Sum(r => r.RoomsValidAfterRetry);
            var latencies = runs.Where(r => r.FirstRoomLatencyMs.HasValue).Select(r => (double)r.FirstRoomLatencyMs!.Value).OrderBy(v => v).ToList();
            double? medianLatency = latencies.Count == 0
                ? null
                : latencies.Count % 2 == 1
                    ? latencies[latencies.Count / 2]
                    : (latencies[latencies.Count / 2 - 1] + latencies[latencies.Count / 2]) / 2.0;

            var helpfulCount = await db.Feedbacks.CountAsync(f => f.IsHelpful);
            var unhelpfulCount = await db.Feedbacks.CountAsync(f => !f.IsHelpful);
            var openFeedbackCount = await db.Feedbacks.CountAsync(f => f.Status == FeedbackStatus.Open);
            var totalFeedback = helpfulCount + unhelpfulCount;

            var logsQuery = db.AdminAuditLogs.AsNoTracking();
            var logs = db.Database.IsSqlite()
                ? (await logsQuery.ToListAsync()).OrderByDescending(l => l.CreatedAt).Take(20).ToList()
                : await logsQuery.OrderByDescending(l => l.CreatedAt).Take(20).ToListAsync();

            return Results.Ok(new AiStatusDto(
                aiOpts.Value.IsLiveConfigured ? "Nvidia" : "Demo",
                aiOpts.Value.IsLiveConfigured,
                config?.ActiveModel ?? aiOpts.Value.Model,
                config?.FallbackModel ?? aiOpts.Value.FallbackModel,
                config?.ActivePromptVersion ?? aiOpts.Value.ActivePromptVersion,
                config?.SchemaVersion ?? aiOpts.Value.SchemaVersion,
                config?.PreviousModel,
                config?.PreviousPromptVersion,
                aiOpts.Value.AvailableModels,
                promptStore.ListVersions(),
                runs.Count,
                totalRoomsAttempted == 0 ? 0 : Math.Round(totalFirstTry * 100.0 / totalRoomsAttempted, 1),
                totalRoomsAttempted == 0 ? 0 : Math.Round(totalAfterRetry * 100.0 / totalRoomsAttempted, 1),
                medianLatency is null ? null : Math.Round(medianLatency.Value, 0),
                helpfulCount,
                unhelpfulCount,
                totalFeedback == 0 ? null : Math.Round(helpfulCount * 100.0 / totalFeedback, 1),
                openFeedbackCount,
                runs.Select(r => new GenerationRunDto(
                    r.Id, r.MuseumId, r.Museum?.Title ?? "Musée", r.Model, r.FallbackUsed,
                    r.PromptVersion, r.SchemaVersion, r.RoomsAttempted, r.RoomsValidFirstTry,
                    r.RoomsValidAfterRetry, r.RetryCount, r.DurationMs, r.FirstRoomLatencyMs,
                    r.Status.ToString(), r.ErrorCode, r.StartedAt, r.CompletedAt
                )).ToList(),
                logs.Select(l => new AdminAuditLogDto(l.Id, l.AdminEmail, l.Action, l.Target, l.Details, l.CreatedAt)).ToList()
            ));
        });

        admin.MapPut("/ai-config", async (
            UpdateAiConfigRequest req,
            ClaimsPrincipal principal,
            AppDbContext db,
            PromptStore promptStore,
            IOptions<AiOptions> aiOpts) =>
        {
            var availableModels = aiOpts.Value.AvailableModels;
            var availablePrompts = promptStore.ListVersions();

            if (!availableModels.Contains(req.ActiveModel))
                return Results.BadRequest(new { error = "Modèle actif non autorisé dans la configuration." });
            if (!availablePrompts.Contains(req.ActivePromptVersion))
                return Results.BadRequest(new { error = "Version de prompt inconnue." });

            var config = await db.AiConfigurations.FirstOrDefaultAsync(c => c.Id == 1);
            if (config is null)
            {
                config = new AiConfiguration { Id = 1 };
                db.AiConfigurations.Add(config);
            }

            config.PreviousModel = config.ActiveModel;
            config.PreviousPromptVersion = config.ActivePromptVersion;
            config.ActiveModel = req.ActiveModel;
            if (!string.IsNullOrWhiteSpace(req.FallbackModel) && availableModels.Contains(req.FallbackModel))
                config.FallbackModel = req.FallbackModel;
            config.ActivePromptVersion = req.ActivePromptVersion;
            config.UpdatedBy = principal.Identity?.Name ?? "admin";
            config.UpdatedAt = DateTimeOffset.UtcNow;

            db.AdminAuditLogs.Add(new AdminAuditLog
            {
                AdminUserId = GetUserId(principal)!.Value,
                AdminEmail = principal.FindFirstValue(ClaimTypes.Email) ?? principal.Identity?.Name ?? "admin",
                Action = "UPDATE_AI_CONFIG",
                Target = "AiConfiguration#1",
                Details = $"Modèle={config.ActiveModel}, Prompt={config.ActivePromptVersion} (précédent: {config.PreviousModel}/{config.PreviousPromptVersion})"
            });

            await db.SaveChangesAsync();
            return Results.Ok(config);
        });

        admin.MapPost("/ai-config/rollback", async (ClaimsPrincipal principal, AppDbContext db) =>
        {
            var config = await db.AiConfigurations.FirstOrDefaultAsync(c => c.Id == 1);
            if (config is null || (string.IsNullOrWhiteSpace(config.PreviousModel) && string.IsNullOrWhiteSpace(config.PreviousPromptVersion)))
                return Results.BadRequest(new { error = "Aucune configuration précédente disponible pour le retour arrière." });

            var oldActiveModel = config.ActiveModel;
            var oldActivePrompt = config.ActivePromptVersion;
            config.ActiveModel = config.PreviousModel ?? config.ActiveModel;
            config.ActivePromptVersion = config.PreviousPromptVersion ?? config.ActivePromptVersion;
            config.PreviousModel = oldActiveModel;
            config.PreviousPromptVersion = oldActivePrompt;
            config.UpdatedBy = principal.Identity?.Name ?? "admin";
            config.UpdatedAt = DateTimeOffset.UtcNow;

            db.AdminAuditLogs.Add(new AdminAuditLog
            {
                AdminUserId = GetUserId(principal)!.Value,
                AdminEmail = principal.FindFirstValue(ClaimTypes.Email) ?? principal.Identity?.Name ?? "admin",
                Action = "ROLLBACK_AI_CONFIG",
                Target = "AiConfiguration#1",
                Details = $"Retour vers Modèle={config.ActiveModel}, Prompt={config.ActivePromptVersion}"
            });

            await db.SaveChangesAsync();
            return Results.Ok(config);
        });

        admin.MapGet("/users", async (AppDbContext db, UserManager<ApplicationUser> userManager) =>
        {
            var usersQuery = db.Users.AsNoTracking();
            var users = db.Database.IsSqlite()
                ? (await usersQuery.ToListAsync()).OrderBy(u => u.CreatedAt).ToList()
                : await usersQuery.OrderBy(u => u.CreatedAt).ToListAsync();
            var result = new List<AdminUserDto>(users.Count);
            foreach (var u in users)
            {
                var roles = await userManager.GetRolesAsync(u);
                var count = await db.Museums.CountAsync(m => m.OwnerId == u.Id);
                var usedToday = await CountUserGenerationsTodayAsync(db, u.Id);
                result.Add(new AdminUserDto(u.Id, u.Email!, u.DisplayName, roles.ToList(), u.IsActive, u.DailyQuota, count, usedToday, u.CreatedAt));
            }
            return Results.Ok(result);
        });

        admin.MapPatch("/users/{id:guid}", async (Guid id, UpdateAdminUserRequest req, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);
            if (user is null)
                return Results.NotFound();

            if (req.DailyQuota is not null)
            {
                if (req.DailyQuota is < 0 or > 500)
                    return Results.BadRequest(new { error = "Le quota doit être entre 0 et 500." });
                user.DailyQuota = req.DailyQuota.Value;
            }
            if (req.IsActive is not null)
                user.IsActive = req.IsActive.Value;

            db.AdminAuditLogs.Add(new AdminAuditLog
            {
                AdminUserId = GetUserId(principal)!.Value,
                AdminEmail = principal.FindFirstValue(ClaimTypes.Email) ?? principal.Identity?.Name ?? "admin",
                Action = "UPDATE_USER",
                Target = user.Email ?? user.Id.ToString(),
                Details = $"Active={user.IsActive}, Quota={user.DailyQuota}"
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { user.Id, user.IsActive, user.DailyQuota });
        });

        admin.MapGet("/feedback", async (AppDbContext db) =>
        {
            var fbQuery = db.Feedbacks.AsNoTracking()
                .Include(f => f.Museum)
                .Include(f => f.Exhibit)
                .Include(f => f.User);

            var rawItems = db.Database.IsSqlite()
                ? (await fbQuery.ToListAsync()).OrderByDescending(f => f.CreatedAt).Take(100).ToList()
                : await fbQuery.OrderByDescending(f => f.CreatedAt).Take(100).ToListAsync();

            var items = rawItems
                .Select(f => new FeedbackDto(
                    f.Id, f.MuseumId, f.Museum!.Title, f.ExhibitId, f.Exhibit != null ? f.Exhibit.Title : null,
                    f.User!.Email!, f.IsHelpful, f.Reason, f.Comment, f.Status.ToString(), f.CreatedAt
                ))
                .ToList();

            return Results.Ok(items);
        });

        admin.MapPatch("/feedback/{id:guid}", async (Guid id, UpdateFeedbackStatusRequest req, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var item = await db.Feedbacks.FirstOrDefaultAsync(f => f.Id == id);
            if (item is null)
                return Results.NotFound();

            if (!Enum.TryParse<FeedbackStatus>(req.Status, true, out var status))
                return Results.BadRequest(new { error = "Statut invalide (Open, Reviewed, Resolved)." });

            item.Status = status;
            db.AdminAuditLogs.Add(new AdminAuditLog
            {
                AdminUserId = GetUserId(principal)!.Value,
                AdminEmail = principal.FindFirstValue(ClaimTypes.Email) ?? principal.Identity?.Name ?? "admin",
                Action = "UPDATE_FEEDBACK",
                Target = id.ToString(),
                Details = $"Status={status}"
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { item.Id, status = item.Status.ToString() });
        });

        return app;
    }

    private static Guid? GetUserId(ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id) ? id : null;
    }

    private static async Task<int> CountUserGenerationsTodayAsync(AppDbContext db, Guid userId)
    {
        var startOfDay = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        if (db.Database.IsSqlite())
        {
            var dates = await db.Museums.AsNoTracking()
                .Where(m => m.OwnerId == userId && !m.IsDemoSample)
                .Select(m => m.CreatedAt)
                .ToListAsync();
            return dates.Count(d => d >= startOfDay);
        }

        return await db.Museums.CountAsync(m =>
            m.OwnerId == userId &&
            !m.IsDemoSample &&
            m.CreatedAt >= startOfDay);
    }

    private static string GenerateShareToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(24);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }
}
