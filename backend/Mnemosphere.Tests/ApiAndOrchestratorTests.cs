using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Mnemosphere.Api.Contracts;
using Mnemosphere.Api.Data;
using Mnemosphere.Api.Domain;
using Mnemosphere.Api.Services;
using Xunit;

namespace Mnemosphere.Tests;

public sealed class MnemosphereWebFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"mnemo-test-{Guid.NewGuid():N}.db");

    public IAiCompletionClient? OverrideAiClient { get; set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        Environment.SetEnvironmentVariable("DB_PROVIDER", "Sqlite");
        Environment.SetEnvironmentVariable("CONNECTION_STRING", $"Data Source={_dbPath}");
        Environment.SetEnvironmentVariable("AI_PROVIDER", "Demo");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(opts => opts.UseSqlite($"Data Source={_dbPath}", o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));

            services.PostConfigure<AiOptions>(opts =>
            {
                opts.Provider = "Demo";
                opts.RateLimitDelayMs = 0;
            });

            if (OverrideAiClient is not null)
            {
                services.RemoveAll<IAiCompletionClient>();
                services.AddSingleton(OverrideAiClient);
            }
        });
    }

    public new void Dispose()
    {
        base.Dispose();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
            if (File.Exists(_dbPath + "-shm")) File.Delete(_dbPath + "-shm");
            if (File.Exists(_dbPath + "-wal")) File.Delete(_dbPath + "-wal");
        }
        catch { /* ignore cleanup race */ }
    }
}

public sealed class ScriptedAiClient(Func<AiCompletionRequest, int, Task<string>> handler) : IAiCompletionClient
{
    private int _callCount;
    public int CallCount => _callCount;

    public Task<string> CompleteAsync(AiCompletionRequest request, CancellationToken ct)
    {
        var idx = Interlocked.Increment(ref _callCount);
        return handler(request, idx);
    }
}

public sealed class ApiAndOrchestratorTests
{
    private static async Task<string> GetCsrfTokenAsync(HttpClient client)
    {
        var resp = await client.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        return resp.GetProperty("token").GetString()!;
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        var resp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return await GetCsrfTokenAsync(client);
    }

    private static async Task<string> RegisterAsync(HttpClient client, string email, string password, string displayName)
    {
        var resp = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, password, displayName));
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return await GetCsrfTokenAsync(client);
    }

    private static async Task<HttpResponseMessage> PostWithCsrfAsync<T>(HttpClient client, string url, T body, string csrf, string? idempotencyKey = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        req.Headers.Add("X-CSRF-TOKEN", csrf);
        if (idempotencyKey is not null) req.Headers.Add("Idempotency-Key", idempotencyKey);
        return await client.SendAsync(req);
    }

    private static async Task<HttpResponseMessage> SendWithCsrfAsync(HttpClient client, HttpMethod method, string url, object? body, string csrf)
    {
        using var req = new HttpRequestMessage(method, url);
        req.Headers.Add("X-CSRF-TOKEN", csrf);
        if (body is not null) req.Content = JsonContent.Create(body);
        return await client.SendAsync(req);
    }

    [Fact]
    public async Task R01_R05_R07_F07_F11_R10_FullApiFlow_Passes()
    {
        using var factory = new MnemosphereWebFactory();
        var clientA = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var clientB = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var adminClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        // Login seeded student (A) and register second user (B)
        var csrfA = await LoginAsync(clientA, "etudiant@mnemosphere.local", "Etudiant!Mnemo2026");
        var csrfB = await RegisterAsync(clientB, "autre@mnemosphere.local", "Autre!Mnemo2026", "Autre Utilisateur");
        var csrfAdmin = await LoginAsync(adminClient, "admin@mnemosphere.local", "Admin!Mnemo2026");

        // CSRF required on authenticated state-changing request
        var noCsrfResp = await clientA.PostAsJsonAsync("/api/museums", new CreateMuseumRequest("Histoire du cinéma", 3, "no-csrf"));
        Assert.Equal(HttpStatusCode.BadRequest, noCsrfResp.StatusCode);

        // R05: Idempotent create (double send -> same museum ID)
        var create1 = await PostWithCsrfAsync(clientA, "/api/museums", new CreateMuseumRequest("Histoire du cinéma", 3, "idem-r05"), csrfA, "idem-r05");
        Assert.Equal(HttpStatusCode.Accepted, create1.StatusCode);
        var m1 = await create1.Content.ReadFromJsonAsync<MuseumDetailDto>();
        Assert.NotNull(m1);

        var create2 = await PostWithCsrfAsync(clientA, "/api/museums", new CreateMuseumRequest("Histoire du cinéma", 3, "idem-r05"), csrfA, "idem-r05");
        Assert.Equal(HttpStatusCode.OK, create2.StatusCode);
        var m2 = await create2.Content.ReadFromJsonAsync<MuseumDetailDto>();
        Assert.Equal(m1.Id, m2!.Id);

        // Wait briefly for Demo background generation to complete
        MuseumDetailDto? detail = null;
        for (var i = 0; i < 30; i++)
        {
            detail = await clientA.GetFromJsonAsync<MuseumDetailDto>($"/api/museums/{m1.Id}");
            if (detail?.Status == "Completed") break;
            await Task.Delay(150);
        }
        Assert.NotNull(detail);
        Assert.Equal("Completed", detail.Status);
        Assert.Equal(3, detail.Rooms.Count);

        // R01: User B cannot read, rename, or delete User A's private museum
        Assert.Equal(HttpStatusCode.Forbidden, (await clientB.GetAsync($"/api/museums/{m1.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendWithCsrfAsync(clientB, HttpMethod.Patch, $"/api/museums/{m1.Id}", new RenameMuseumRequest("Piraté"), csrfB)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendWithCsrfAsync(clientB, HttpMethod.Delete, $"/api/museums/{m1.Id}", null, csrfB)).StatusCode);

        // R07: Share link -> 200 public -> revoke -> 404
        var shareResp = await SendWithCsrfAsync(clientA, HttpMethod.Post, $"/api/museums/{m1.Id}/share", null, csrfA);
        Assert.Equal(HttpStatusCode.OK, shareResp.StatusCode);
        var share = await shareResp.Content.ReadFromJsonAsync<ShareLinkResponse>();
        Assert.NotNull(share);

        var anonClient = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anonClient.GetAsync($"/api/shared/{share.ShareToken}")).StatusCode);

        var revokeResp = await SendWithCsrfAsync(clientA, HttpMethod.Delete, $"/api/museums/{m1.Id}/share", null, csrfA);
        Assert.Equal(HttpStatusCode.OK, revokeResp.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonClient.GetAsync($"/api/shared/{share.ShareToken}")).StatusCode);

        // F07: Contextual AI guide Q&A + history
        var firstExhibitId = detail.Rooms[0].Exhibits[0].Id;
        var guideResp = await PostWithCsrfAsync(clientA, $"/api/exhibits/{firstExhibitId}/questions", new GuideQuestionRequest("Peux-tu résumer cette fiche ?"), csrfA);
        Assert.Equal(HttpStatusCode.OK, guideResp.StatusCode);
        var msg = await guideResp.Content.ReadFromJsonAsync<GuideMessageDto>();
        Assert.NotNull(msg);
        Assert.False(string.IsNullOrWhiteSpace(msg.Answer));

        var history = await clientA.GetFromJsonAsync<List<GuideMessageDto>>($"/api/exhibits/{firstExhibitId}/questions");
        Assert.NotNull(history);
        Assert.Single(history);

        // F11: Feedback submit + admin moderation
        var fbResp = await PostWithCsrfAsync(clientA, "/api/feedback", new FeedbackRequest(m1.Id, firstExhibitId, false, "À vérifier", "Date imprécise"), csrfA);
        Assert.Equal(HttpStatusCode.Created, fbResp.StatusCode);
        var fbCreated = await fbResp.Content.ReadFromJsonAsync<JsonElement>();
        var fbId = fbCreated.GetProperty("id").GetGuid();

        var modResp = await SendWithCsrfAsync(adminClient, HttpMethod.Patch, $"/api/admin/feedback/{fbId}", new UpdateFeedbackStatusRequest("Resolved"), csrfAdmin);
        Assert.Equal(HttpStatusCode.OK, modResp.StatusCode);

        // R10: Admin config update -> rollback -> audit log
        var beforeStatus = await adminClient.GetFromJsonAsync<AiStatusDto>("/api/admin/ai-status");
        Assert.NotNull(beforeStatus);
        var originalPrompt = beforeStatus.ActivePromptVersion;

        var updResp = await SendWithCsrfAsync(adminClient, HttpMethod.Put, "/api/admin/ai-config",
            new UpdateAiConfigRequest(beforeStatus.ActiveModel, beforeStatus.FallbackModel, "v2"), csrfAdmin);
        Assert.Equal(HttpStatusCode.OK, updResp.StatusCode);

        var rbResp = await SendWithCsrfAsync(adminClient, HttpMethod.Post, "/api/admin/ai-config/rollback", null, csrfAdmin);
        Assert.Equal(HttpStatusCode.OK, rbResp.StatusCode);

        var afterStatus = await adminClient.GetFromJsonAsync<AiStatusDto>("/api/admin/ai-status");
        Assert.Equal(originalPrompt, afterStatus!.ActivePromptVersion);
        Assert.Contains(afterStatus.RecentAuditLogs, l => l.Action == "ROLLBACK_AI_CONFIG");
    }

    [Fact]
    public async Task R03_InvalidAiJson_RetriesOnceThenMarksPartialOrFailed()
    {
        var fakeAi = new ScriptedAiClient((req, _) =>
        {
            if (req.OperationKind == "plan")
                return Task.FromResult(DemoAiGenerator.Generate(req));
            // Always return invalid JSON for rooms -> should retry once then fail cleanly
            return Task.FromResult("{ invalid json }");
        });

        using var factory = new MnemosphereWebFactory { OverrideAiClient = fakeAi };
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orchestrator = scope.ServiceProvider.GetRequiredService<GenerationOrchestrator>();
        var owner = await db.Users.FirstAsync();

        var museum = new Museum
        {
            OwnerId = owner.Id,
            Topic = "Sujet test R03",
            TargetRoomCount = 3,
            IdempotencyKey = "r03-key",
            Status = MuseumStatus.Queued
        };
        db.Museums.Add(museum);
        await db.SaveChangesAsync();

        await orchestrator.ProcessJobAsync(new GenerationJob(museum.Id), CancellationToken.None);

        var updated = await db.Museums.AsNoTracking().FirstAsync(m => m.Id == museum.Id);
        var run = await db.GenerationRuns.AsNoTracking().FirstAsync(r => r.MuseumId == museum.Id);
        Assert.Equal(MuseumStatus.Failed, updated.Status);
        Assert.Equal("INVALID_ROOM_JSON", updated.LastErrorCode);
        Assert.Equal(1, run.RetryCount);
        Assert.True(run.FallbackUsed);
    }

    [Fact]
    public async Task R04_RateLimit429_SavesValidatedRoomsThenResumesWithoutLoss()
    {
        var throwOnceOnRoom2 = true;
        var fakeAi = new ScriptedAiClient((req, _) =>
        {
            if (req.OperationKind == "room" && req.RoomOrder == 2 && throwOnceOnRoom2)
            {
                throwOnceOnRoom2 = false;
                throw new AiRateLimitException("Simulated 429 quota limit");
            }
            return Task.FromResult(DemoAiGenerator.Generate(req));
        });

        using var factory = new MnemosphereWebFactory { OverrideAiClient = fakeAi };
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orchestrator = scope.ServiceProvider.GetRequiredService<GenerationOrchestrator>();
        var owner = await db.Users.FirstAsync();

        var museum = new Museum
        {
            OwnerId = owner.Id,
            Topic = "L'histoire d'Internet",
            TargetRoomCount = 3,
            IdempotencyKey = "r04-key",
            Status = MuseumStatus.Queued
        };
        db.Museums.Add(museum);
        await db.SaveChangesAsync();

        // First run hits 429 on room 2 -> room 1 must be preserved and status = WaitingQuota
        await orchestrator.ProcessJobAsync(new GenerationJob(museum.Id), CancellationToken.None);

        var paused = await db.Museums.AsNoTracking().Include(m => m.Rooms).FirstAsync(m => m.Id == museum.Id);
        Assert.Equal(MuseumStatus.WaitingQuota, paused.Status);
        Assert.Equal("RATE_LIMITED_429", paused.LastErrorCode);
        Assert.Single(paused.Rooms);
        var room1Id = paused.Rooms.First().Id;

        // Resume completes rooms 2 and 3 while keeping original room 1 intact
        await orchestrator.ProcessJobAsync(new GenerationJob(museum.Id, IsResume: true), CancellationToken.None);

        var finished = await db.Museums.AsNoTracking().Include(m => m.Rooms).FirstAsync(m => m.Id == museum.Id);
        Assert.Equal(MuseumStatus.Completed, finished.Status);
        Assert.Equal(3, finished.Rooms.Count);
        Assert.Contains(finished.Rooms, r => r.Id == room1Id);
    }

    [Fact]
    public async Task CrossRoomMemory_PassesDejaCouvertAndOnlyTracksVisualAssets()
    {
        var capturedRoomPrompts = new List<string>();
        var fakeAi = new ScriptedAiClient((req, _) =>
        {
            if (req.OperationKind == "plan")
                return Task.FromResult(DemoAiGenerator.Generate(req));

            capturedRoomPrompts.Add(req.UserPrompt);
            if (req.RoomOrder == 1)
            {
                // Include an extraneous assetId on timeline to verify it is NOT saved or marked used
                return Task.FromResult("""
                    {
                      "title": "Première salle",
                      "mood": "blueprint",
                      "layout": "corridor",
                      "narration": "Introduction détaillée de la première salle de test pour vérifier la mémoire inter-salles.",
                      "exhibits": [
                        {
                          "type": "timeline",
                          "title": "Repère Initial Unique",
                          "text": "1969 : événement fondateur détaillé avec suffisamment de caractères pour satisfaire le validateur v3.",
                          "assetId": "stellar-atlas"
                        },
                        {
                          "type": "image",
                          "title": "Planche Réseau Unique",
                          "text": "Cette illustration symbolique locale explique la structure maillée et redondante du réseau étudié.",
                          "assetId": "network-nodes"
                        }
                      ]
                    }
                    """);
            }
            return Task.FromResult(DemoAiGenerator.Generate(req));
        });

        using var factory = new MnemosphereWebFactory { OverrideAiClient = fakeAi };
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orchestrator = scope.ServiceProvider.GetRequiredService<GenerationOrchestrator>();
        var owner = await db.Users.FirstAsync();

        var museum = new Museum
        {
            OwnerId = owner.Id,
            Topic = "Sujet mémoire inter-salles",
            TargetRoomCount = 3,
            IdempotencyKey = "mem-check-1",
            Status = MuseumStatus.Queued
        };
        db.Museums.Add(museum);
        await db.SaveChangesAsync();

        await orchestrator.ProcessJobAsync(new GenerationJob(museum.Id), CancellationToken.None);

        Assert.True(capturedRoomPrompts.Count >= 2);
        var room2Prompt = capturedRoomPrompts[1];
        Assert.Contains("<deja_couvert>", room2Prompt);
        Assert.Contains("Repère Initial Unique", room2Prompt);
        Assert.Contains("Planche Réseau Unique", room2Prompt);
        Assert.Contains("network-nodes", room2Prompt);
        // Ensure non-visual timeline assetId wasn't marked as already used
        Assert.DoesNotContain("assetId déjà utilisés (à éviter) : network-nodes, stellar-atlas", room2Prompt);

        var room1Timeline = await db.Exhibits.AsNoTracking().FirstAsync(e => e.Title == "Repère Initial Unique");
        Assert.Null(room1Timeline.AssetRef);
    }
}
