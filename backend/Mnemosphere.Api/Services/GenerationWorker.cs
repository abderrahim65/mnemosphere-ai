using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mnemosphere.Api.Contracts;
using Mnemosphere.Api.Data;
using Mnemosphere.Api.Domain;
using Mnemosphere.Api.Hubs;

namespace Mnemosphere.Api.Services;

public sealed record GenerationJob(Guid MuseumId, bool IsResume = false);

public sealed class GenerationQueue
{
    private readonly Channel<GenerationJob> _channel = Channel.CreateBounded<GenerationJob>(
        new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.Wait });

    public ValueTask EnqueueAsync(GenerationJob job, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(job, ct);

    public IAsyncEnumerable<GenerationJob> ReadAllAsync(CancellationToken ct) =>
        _channel.Reader.ReadAllAsync(ct);
}

public sealed class GenerationOrchestrator(
    AppDbContext db,
    IAiCompletionClient aiClient,
    PromptStore promptStore,
    IHubContext<GenerationHub> hubContext,
    IOptions<AiOptions> aiOptions,
    ILogger<GenerationOrchestrator> logger)
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public async Task ProcessJobAsync(GenerationJob job, CancellationToken ct)
    {
        var museum = await db.Museums
            .Include(m => m.Rooms)
            .ThenInclude(r => r.Exhibits)
            .FirstOrDefaultAsync(m => m.Id == job.MuseumId, ct);

        if (museum is null)
            return;

        var config = await db.AiConfigurations.FirstOrDefaultAsync(c => c.Id == 1, ct);
        var model = config?.ActiveModel ?? aiOptions.Value.Model;
        var fallbackModel = config?.FallbackModel ?? aiOptions.Value.FallbackModel;
        var promptVersion = config?.ActivePromptVersion ?? aiOptions.Value.ActivePromptVersion;
        var schemaVersion = config?.SchemaVersion ?? aiOptions.Value.SchemaVersion;

        museum.Status = MuseumStatus.Generating;
        museum.ModelUsed = model;
        museum.PromptVersion = promptVersion;
        museum.SchemaVersion = schemaVersion;
        museum.LastErrorCode = null;
        museum.LastErrorMessage = null;
        museum.UpdatedAt = DateTimeOffset.UtcNow;

        var run = new GenerationRun
        {
            MuseumId = museum.Id,
            Model = model,
            PromptVersion = promptVersion,
            SchemaVersion = schemaVersion,
            Status = GenerationRunStatus.Running,
            StartedAt = DateTimeOffset.UtcNow
        };
        db.GenerationRuns.Add(run);
        await db.SaveChangesAsync(ct);

        var sw = Stopwatch.StartNew();
        await NotifyStatusAsync(museum.Id, museum.Status, "Préparation du plan d'exposition…", museum.Rooms.Count, museum.TargetRoomCount, ct);

        try
        {
            // Step 1: Plan (reuse persisted plan when resuming!)
            MuseumPlanPayload? plan = null;
            if (!string.IsNullOrWhiteSpace(museum.PlanJson))
            {
                var existingPlan = MuseumJsonValidator.ValidatePlan(museum.PlanJson, museum.TargetRoomCount);
                if (existingPlan.IsValid)
                    plan = existingPlan.Value;
            }

            if (plan is null)
            {
                var planSystem = promptStore.GetPrompt(promptVersion, "plan");
                var planUser = PromptSafety.WrapPlanUserPrompt(museum.Topic, museum.TargetRoomCount);

                var planAttempt = await ExecuteValidatedAsync(
                    model,
                    fallbackModel,
                    planSystem,
                    planUser,
                    "plan",
                    museum.Topic,
                    museum.TargetRoomCount,
                    1,
                    raw => MuseumJsonValidator.ValidatePlan(raw, museum.TargetRoomCount),
                    run,
                    ct);

                if (!planAttempt.Success || planAttempt.Value is null)
                {
                    await FailRunAsync(museum, run, sw, "INVALID_PLAN_JSON", planAttempt.Error ?? "Le plan généré est invalide après une reprise.", ct);
                    return;
                }

                plan = planAttempt.Value;
                museum.Title = plan.Title.Trim();
                museum.Summary = plan.Summary.Trim();
                museum.PlanJson = JsonSerializer.Serialize(plan, SerializerOptions);
                museum.UpdatedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct);

                await hubContext.Clients.Group(GenerationHub.GroupName(museum.Id))
                    .SendAsync("PlanReady", new
                    {
                        museumId = museum.Id,
                        title = museum.Title,
                        summary = museum.Summary,
                        targetRoomCount = museum.TargetRoomCount
                    }, ct);
            }

            // Step 2: Generate remaining rooms one by one (keeping already validated rooms on resume!)
            var existingOrders = museum.Rooms.Select(r => r.OrderIndex).ToHashSet();
            var usedExhibitTitles = new HashSet<string>(
                museum.Rooms.SelectMany(r => r.Exhibits).Select(e => e.Title.Trim()),
                StringComparer.OrdinalIgnoreCase);
            var usedAssetIds = new HashSet<string>(
                museum.Rooms
                    .SelectMany(r => r.Exhibits)
                    .Where(e => (e.Type is "image" or "floating") && !string.IsNullOrWhiteSpace(e.AssetRef))
                    .Select(e => e.AssetRef!),
                StringComparer.OrdinalIgnoreCase);
            var coveredRoomSummaries = museum.Rooms
                .OrderBy(r => r.OrderIndex)
                .Select(r => $"Salle {r.OrderIndex} « {r.Title} » : {string.Join(", ", r.Exhibits.Select(e => e.Title))}")
                .ToList();
            var minTextLen = string.Equals(promptVersion, "v3", StringComparison.OrdinalIgnoreCase) ? 80 : 10;

            var roomSystem = promptStore.GetPrompt(promptVersion, "room");
            var delayMs = Math.Clamp(aiOptions.Value.RateLimitDelayMs, 0, 5000);

            foreach (var roomPlan in plan.Rooms.OrderBy(r => r.Order))
            {
                if (existingOrders.Contains(roomPlan.Order))
                    continue;

                if (delayMs > 0 && run.RoomsAttempted > 0)
                    await Task.Delay(delayMs, ct);

                run.RoomsAttempted++;
                var roomPlanJson = JsonSerializer.Serialize(roomPlan, SerializerOptions);
                var priorContext = BuildPriorRoomsContext(coveredRoomSummaries, usedAssetIds);
                var roomUser = PromptSafety.WrapRoomUserPrompt(museum.Topic, roomPlanJson, priorRoomsContext: priorContext);
                var titlesSnapshot = new HashSet<string>(usedExhibitTitles, StringComparer.OrdinalIgnoreCase);

                var roomAttempt = await ExecuteValidatedAsync(
                    model,
                    fallbackModel,
                    roomSystem,
                    roomUser,
                    "room",
                    museum.Topic,
                    museum.TargetRoomCount,
                    roomPlan.Order,
                    raw => MuseumJsonValidator.ValidateRoom(raw, titlesSnapshot, minTextLen),
                    run,
                    ct);

                if (roomAttempt.ValidFirstTry)
                    run.RoomsValidFirstTry++;
                if (roomAttempt.Success)
                    run.RoomsValidAfterRetry++;

                if (!roomAttempt.Success || roomAttempt.Value is null)
                {
                    var hasAnyRooms = museum.Rooms.Count > 0;
                    museum.Status = hasAnyRooms ? MuseumStatus.Partial : MuseumStatus.Failed;
                    museum.LastErrorCode = "INVALID_ROOM_JSON";
                    museum.LastErrorMessage = $"La salle {roomPlan.Order} n'a pas pu être validée après une nouvelle tentative. Les salles déjà validées sont conservées.";
                    museum.UpdatedAt = DateTimeOffset.UtcNow;

                    run.Status = hasAnyRooms ? GenerationRunStatus.Partial : GenerationRunStatus.Failed;
                    run.ErrorCode = "INVALID_ROOM_JSON";
                    run.ErrorMessage = roomAttempt.Error;
                    run.DurationMs = sw.ElapsedMilliseconds;
                    run.CompletedAt = DateTimeOffset.UtcNow;
                    await db.SaveChangesAsync(ct);

                    await NotifyStatusAsync(museum.Id, museum.Status, museum.LastErrorMessage, museum.Rooms.Count, museum.TargetRoomCount, ct);
                    return;
                }

                var rp = roomAttempt.Value;
                var roomEntity = new Room
                {
                    MuseumId = museum.Id,
                    OrderIndex = roomPlan.Order,
                    Title = rp.Title.Trim(),
                    Mood = rp.Mood,
                    Layout = rp.Layout,
                    Narration = rp.Narration?.Trim() ?? string.Empty,
                    Exhibits = rp.Exhibits.Select((ex, idx) => new Exhibit
                    {
                        OrderIndex = idx + 1,
                        Type = ex.Type,
                        Title = ex.Title.Trim(),
                        Text = ex.Text.Trim(),
                        AssetRef = ex.Type is "image" or "floating" ? ex.AssetId : null
                    }).ToList()
                };

                db.Rooms.Add(roomEntity);
                museum.UpdatedAt = DateTimeOffset.UtcNow;

                if (run.FirstRoomLatencyMs is null)
                    run.FirstRoomLatencyMs = sw.ElapsedMilliseconds;

                await db.SaveChangesAsync(ct);
                existingOrders.Add(roomPlan.Order);
                foreach (var ex in roomEntity.Exhibits)
                {
                    usedExhibitTitles.Add(ex.Title);
                    if ((ex.Type is "image" or "floating") && !string.IsNullOrWhiteSpace(ex.AssetRef))
                        usedAssetIds.Add(ex.AssetRef);
                }
                coveredRoomSummaries.Add($"Salle {roomEntity.OrderIndex} « {roomEntity.Title} » : {string.Join(", ", roomEntity.Exhibits.Select(e => e.Title))}");

                var roomDto = new RoomDto(
                    roomEntity.Id,
                    roomEntity.OrderIndex,
                    roomEntity.Title,
                    roomEntity.Mood,
                    roomEntity.Layout,
                    roomEntity.Narration,
                    roomEntity.Exhibits.OrderBy(e => e.OrderIndex)
                        .Select(e => new ExhibitDto(e.Id, e.OrderIndex, e.Type, e.Title, e.Text, e.AssetRef))
                        .ToList()
                );

                await hubContext.Clients.Group(GenerationHub.GroupName(museum.Id))
                    .SendAsync("RoomGenerated", new { museumId = museum.Id, room = roomDto, completed = existingOrders.Count, total = museum.TargetRoomCount }, ct);
            }

            museum.Status = MuseumStatus.Completed;
            museum.UpdatedAt = DateTimeOffset.UtcNow;
            run.Status = GenerationRunStatus.Completed;
            run.DurationMs = sw.ElapsedMilliseconds;
            run.CompletedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);

            await NotifyStatusAsync(museum.Id, MuseumStatus.Completed, "Exposition prête à être visitée.", existingOrders.Count, museum.TargetRoomCount, ct);
        }
        catch (AiRateLimitException ex)
        {
            var hasRooms = await db.Rooms.AnyAsync(r => r.MuseumId == museum.Id, ct);
            museum.Status = MuseumStatus.WaitingQuota;
            museum.LastErrorCode = "RATE_LIMITED_429";
            museum.LastErrorMessage = hasRooms
                ? "Quota API atteint (429). Les salles déjà validées sont sauvegardées ; vous pouvez reprendre la génération."
                : "Quota API atteint (429). Patientez quelques instants puis reprenez la génération.";
            museum.UpdatedAt = DateTimeOffset.UtcNow;

            run.Status = GenerationRunStatus.RateLimited;
            run.ErrorCode = "RATE_LIMITED_429";
            run.ErrorMessage = ex.Message;
            run.DurationMs = sw.ElapsedMilliseconds;
            run.CompletedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);

            var savedCount = await db.Rooms.CountAsync(r => r.MuseumId == museum.Id, ct);
            await NotifyStatusAsync(museum.Id, museum.Status, museum.LastErrorMessage, savedCount, museum.TargetRoomCount, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Museum generation failed for {MuseumId}", museum.Id);
            await FailRunAsync(museum, run, sw, "GENERATION_ERROR", "Une erreur est survenue lors de la génération. Les salles validées sont conservées.", ct);
        }
    }

    private static string? BuildPriorRoomsContext(List<string> coveredRoomSummaries, HashSet<string> usedAssetIds)
    {
        if (coveredRoomSummaries.Count == 0 && usedAssetIds.Count == 0)
            return null;

        var parts = new List<string>();
        if (coveredRoomSummaries.Count > 0)
            parts.Add($"Salles et objets déjà couverts (ne pas répéter les titres, dates pivots ou faits) : {string.Join(" | ", coveredRoomSummaries)}.");
        if (usedAssetIds.Count > 0)
        {
            var available = LocalAssetCatalog.Assets
                .Select(a => a.Id)
                .Where(id => !usedAssetIds.Contains(id))
                .ToList();
            parts.Add($"assetId déjà utilisés (à éviter) : {string.Join(", ", usedAssetIds.OrderBy(x => x))}.");
            if (available.Count > 0)
                parts.Add($"assetId encore inutilisés (à privilégier) : {string.Join(", ", available)}.");
        }
        return string.Join(" ", parts);
    }

    private sealed record AttemptOutcome<T>(bool Success, bool ValidFirstTry, T? Value, string? Error);

    private async Task<AttemptOutcome<T>> ExecuteValidatedAsync<T>(
        string model,
        string fallbackModel,
        string systemPrompt,
        string userPrompt,
        string operationKind,
        string topic,
        int roomCount,
        int roomOrder,
        Func<string, ValidationResult<T>> validator,
        GenerationRun run,
        CancellationToken ct)
    {
        string? lastError = null;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var promptToSend = attempt == 0 || string.IsNullOrWhiteSpace(lastError)
                ? userPrompt
                : $"{userPrompt}\nErreurs de validation précédentes : {PromptSafety.SanitizeDataField(lastError, 600)}";

            var selectedModel = attempt == 0 ? model : (string.IsNullOrWhiteSpace(fallbackModel) ? model : fallbackModel);
            if (attempt == 1)
            {
                run.RetryCount++;
                if (selectedModel != model)
                    run.FallbackUsed = true;
            }

            var raw = await aiClient.CompleteAsync(new AiCompletionRequest(
                selectedModel,
                systemPrompt,
                promptToSend,
                ExpectJson: true,
                OperationKind: operationKind,
                Topic: topic,
                RoomCount: roomCount,
                RoomOrder: roomOrder
            ), ct);

            var validation = validator(raw);
            if (validation.IsValid && validation.Value is not null)
                return new(true, attempt == 0, validation.Value, null);

            lastError = string.Join("; ", validation.Errors);
            logger.LogWarning("Validation failed on attempt {Attempt} for {Kind}: {Error}", attempt + 1, operationKind, lastError);
        }

        return new(false, false, default, lastError);
    }

    private async Task FailRunAsync(Museum museum, GenerationRun run, Stopwatch sw, string errorCode, string publicMessage, CancellationToken ct)
    {
        var savedCount = await db.Rooms.CountAsync(r => r.MuseumId == museum.Id, ct);
        museum.Status = savedCount > 0 ? MuseumStatus.Partial : MuseumStatus.Failed;
        museum.LastErrorCode = errorCode;
        museum.LastErrorMessage = publicMessage;
        museum.UpdatedAt = DateTimeOffset.UtcNow;

        run.Status = savedCount > 0 ? GenerationRunStatus.Partial : GenerationRunStatus.Failed;
        run.ErrorCode = errorCode;
        run.ErrorMessage = errorCode;
        run.DurationMs = sw.ElapsedMilliseconds;
        run.CompletedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        await NotifyStatusAsync(museum.Id, museum.Status, publicMessage, savedCount, museum.TargetRoomCount, ct);
    }

    private Task NotifyStatusAsync(Guid museumId, MuseumStatus status, string message, int completed, int total, CancellationToken ct) =>
        hubContext.Clients.Group(GenerationHub.GroupName(museumId))
            .SendAsync("GenerationStatus", new
            {
                museumId,
                status = status.ToString(),
                message,
                completed,
                total
            }, ct);
}

public sealed class GenerationWorker(
    GenerationQueue queue,
    IServiceScopeFactory scopeFactory,
    IOptions<AiOptions> options,
    IHttpClientFactory httpClientFactory,
    ILogger<GenerationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RecoverInterruptedJobsAsync(stoppingToken);
        _ = CheckNvidiaModelCatalogAsync(stoppingToken);

        var concurrency = Math.Clamp(options.Value.MaxConcurrentJobs, 1, 4);
        using var semaphore = new SemaphoreSlim(concurrency, concurrency);

        await foreach (var job in queue.ReadAllAsync(stoppingToken))
        {
            await semaphore.WaitAsync(stoppingToken);
            _ = Task.Run(async () =>
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var orchestrator = scope.ServiceProvider.GetRequiredService<GenerationOrchestrator>();
                    await orchestrator.ProcessJobAsync(job, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Unhandled error in background generation worker for museum {MuseumId}", job.MuseumId);
                }
                finally
                {
                    semaphore.Release();
                }
            }, stoppingToken);
        }
    }

    private async Task RecoverInterruptedJobsAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stale = await db.Museums
                .Include(m => m.Rooms)
                .Where(m => m.Status == MuseumStatus.Generating || m.Status == MuseumStatus.Queued)
                .ToListAsync(ct);

            if (stale.Count == 0)
                return;

            foreach (var m in stale)
            {
                var hasRooms = m.Rooms.Count > 0;
                m.Status = hasRooms ? MuseumStatus.Partial : MuseumStatus.Failed;
                m.LastErrorCode = "SERVER_RESTARTED";
                m.LastErrorMessage = hasRooms
                    ? "Génération interrompue par un redémarrage du serveur. Les salles validées sont conservées ; cliquez sur Reprendre."
                    : "Génération interrompue par un redémarrage du serveur. Vous pouvez relancer la génération.";
                m.UpdatedAt = DateTimeOffset.UtcNow;
            }

            await db.SaveChangesAsync(ct);
            logger.LogInformation("Recovered {Count} interrupted museum generation job(s) on startup.", stale.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Startup recovery check skipped due to database error.");
        }
    }

    private async Task CheckNvidiaModelCatalogAsync(CancellationToken ct)
    {
        var opts = options.Value;
        var apiKey = opts.ResolveApiKey();
        if (!string.Equals(opts.Provider, "Nvidia", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(apiKey))
        {
            logger.LogInformation("AI startup check: running in Demo mode (offline-safe).");
            return;
        }

        try
        {
            var client = httpClientFactory.CreateClient("nvidia-ai");
            client.Timeout = TimeSpan.FromSeconds(10);
            using var req = new HttpRequestMessage(HttpMethod.Get, opts.BaseUrl.TrimEnd('/') + "/models");
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
            using var resp = await client.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
            {
                logger.LogWarning("AI startup check: build.nvidia.com /models returned HTTP {Status}.", (int)resp.StatusCode);
                return;
            }

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var ids = doc.RootElement.TryGetProperty("data", out var dataEl) && dataEl.ValueKind == JsonValueKind.Array
                ? dataEl.EnumerateArray()
                    .Select(x => x.TryGetProperty("id", out var idEl) ? idEl.GetString() : null)
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .ToHashSet(StringComparer.Ordinal)
                : new HashSet<string?>(StringComparer.Ordinal);

            logger.LogInformation(
                "AI startup check: primary={Primary} ({PrimaryOk}), fallback={Fallback} ({FallbackOk}).",
                opts.Model, ids.Contains(opts.Model) ? "available" : "missing",
                opts.FallbackModel, ids.Contains(opts.FallbackModel) ? "available" : "missing");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("AI startup check unreachable (offline or timeout): {Message}", ex.Message);
        }
    }
}
