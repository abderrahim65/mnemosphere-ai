using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Mnemosphere.Api.Services;

// Usage:
//   dotnet run --project backend/Mnemosphere.Eval -- --mode demo --split dev --prompt v1
//   dotnet run --project backend/Mnemosphere.Eval -- --mode nvidia --split dev --prompt v1 --limit 3
// Reads AI:ApiKey from .NET user-secrets (shared UserSecretsId with Mnemosphere.Api) or NVIDIA_API_KEY env var.

var mode = GetArg(args, "--mode", "demo");
var split = GetArg(args, "--split", "dev");
var promptVersion = GetArg(args, "--prompt", "v1");
var limit = int.TryParse(GetArg(args, "--limit", "0"), out var parsedLimit) ? parsedLimit : 0;
var model = GetArg(args, "--model", "nvidia/nemotron-3.5-super-vl-120b-a12b");
var baseUrl = GetArg(args, "--base-url", "https://integrate.api.nvidia.com/v1");

var repoRoot = FindRepoRoot();
var topicsPath = Path.Combine(repoRoot, "ai", "eval", "topics.json");
var promptDir = Path.Combine(repoRoot, "ai", "prompts", promptVersion);
var reportsDir = Path.Combine(repoRoot, "ai", "eval", "reports");

var config = new ConfigurationBuilder()
    .AddUserSecrets("mnemosphere-api-7e3a91c4-2d10-4b88-9f51-6e2b7a12d901")
    .AddEnvironmentVariables()
    .Build();

var apiKey = config["AI:ApiKey"] ?? Environment.GetEnvironmentVariable("NVIDIA_API_KEY");
if (string.Equals(mode, "nvidia", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(apiKey))
{
    Console.Error.WriteLine("ERROR: AI:ApiKey (user-secrets) or NVIDIA_API_KEY env var is required for --mode nvidia.");
    return 2;
}

var planSystem = await File.ReadAllTextAsync(Path.Combine(promptDir, "plan.system.txt"));
var roomSystem = await File.ReadAllTextAsync(Path.Combine(promptDir, "room.system.txt"));

using var topicsDoc = JsonDocument.Parse(await File.ReadAllTextAsync(topicsPath));
var topics = topicsDoc.RootElement.GetProperty("topics").EnumerateArray()
    .Select(el => new TopicEntry(
        el.GetProperty("id").GetString()!,
        el.GetProperty("split").GetString()!,
        el.GetProperty("domain").GetString()!,
        el.GetProperty("topic").GetString()!,
        el.GetProperty("rooms").GetInt32()))
    .Where(t => split == "all" || string.Equals(t.Split, split, StringComparison.OrdinalIgnoreCase))
    .ToList();

if (limit > 0) topics = topics.Take(limit).ToList();

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
var jsonOpts = new JsonSerializerOptions(JsonSerializerDefaults.Web);

var totalRooms = 0;
var validFirstTry = 0;
var validAfterRetry = 0;
var firstRoomLatencies = new List<double>();
var details = new List<object>();

foreach (var topic in topics)
{
    var sw = Stopwatch.StartNew();
    var planUser = PromptSafety.WrapPlanUserPrompt(topic.Topic, topic.Rooms);

    string rawPlan;
    try
    {
        rawPlan = await CompleteAsync(mode, http, baseUrl, apiKey, model, planSystem, planUser, "plan", topic.Topic, topic.Rooms, 1, jsonOpts);
    }
    catch (Exception ex)
    {
        details.Add(new { topic.Id, topic.Topic, planError = ex.Message, rooms = Array.Empty<object>() });
        continue;
    }

    var planValidation = MuseumJsonValidator.ValidatePlan(rawPlan, topic.Rooms);
    if (!planValidation.IsValid || planValidation.Value is null)
    {
        details.Add(new { topic.Id, topic.Topic, planError = string.Join("; ", planValidation.Errors), rooms = Array.Empty<object>() });
        continue;
    }

    var roomDetails = new List<object>();
    var firstRoom = true;
    var usedTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var usedAssets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var coveredSummaries = new List<string>();
    var minTextLen = string.Equals(promptVersion, "v3", StringComparison.OrdinalIgnoreCase) ? 80 : 10;

    foreach (var roomPlan in planValidation.Value.Rooms.OrderBy(r => r.Order))
    {
        totalRooms++;
        var priorContext = coveredSummaries.Count == 0
            ? null
            : $"Salles et objets déjà couverts (ne pas répéter) : {string.Join(" | ", coveredSummaries)}. assetId déjà utilisés : {string.Join(", ", usedAssets.OrderBy(x => x))}.";
        var roomUser = PromptSafety.WrapRoomUserPrompt(topic.Topic, JsonSerializer.Serialize(roomPlan, jsonOpts), priorRoomsContext: priorContext);
        var ok1 = false;
        var ok2 = false;
        var errs = new List<string>();
        var titleSnapshot = new HashSet<string>(usedTitles, StringComparer.OrdinalIgnoreCase);

        try
        {
            var rawRoom = await CompleteAsync(mode, http, baseUrl, apiKey, model, roomSystem, roomUser, "room", topic.Topic, topic.Rooms, roomPlan.Order, jsonOpts);
            if (firstRoom)
            {
                firstRoomLatencies.Add(sw.Elapsed.TotalMilliseconds);
                firstRoom = false;
            }
            var rv = MuseumJsonValidator.ValidateRoom(rawRoom, titleSnapshot, minTextLen);
            ok1 = rv.IsValid;
            ok2 = rv.IsValid;
            errs.AddRange(rv.Errors);
            if (rv.IsValid && rv.Value is not null)
            {
                foreach (var ex in rv.Value.Exhibits)
                {
                    usedTitles.Add(ex.Title.Trim());
                    if (!string.IsNullOrWhiteSpace(ex.AssetId)) usedAssets.Add(ex.AssetId);
                }
                coveredSummaries.Add($"Salle {roomPlan.Order} « {rv.Value.Title} » : {string.Join(", ", rv.Value.Exhibits.Select(e => e.Title))}");
            }
        }
        catch (Exception ex)
        {
            errs.Add(ex.Message);
        }

        if (!ok1)
        {
            try
            {
                var retryUser = PromptSafety.WrapRoomUserPrompt(topic.Topic, JsonSerializer.Serialize(roomPlan, jsonOpts), string.Join("; ", errs), priorContext);
                var rawRetry = await CompleteAsync(mode, http, baseUrl, apiKey, model, roomSystem, retryUser, "room", topic.Topic, topic.Rooms, roomPlan.Order, jsonOpts);
                var rv2 = MuseumJsonValidator.ValidateRoom(rawRetry, titleSnapshot, minTextLen);
                ok2 = rv2.IsValid;
                errs = rv2.Errors.ToList();
                if (rv2.IsValid && rv2.Value is not null)
                {
                    foreach (var ex in rv2.Value.Exhibits)
                    {
                        usedTitles.Add(ex.Title.Trim());
                        if (!string.IsNullOrWhiteSpace(ex.AssetId)) usedAssets.Add(ex.AssetId);
                    }
                    coveredSummaries.Add($"Salle {roomPlan.Order} « {rv2.Value.Title} » : {string.Join(", ", rv2.Value.Exhibits.Select(e => e.Title))}");
                }
            }
            catch (Exception ex)
            {
                errs = [ex.Message];
            }
        }

        if (ok1) validFirstTry++;
        if (ok2) validAfterRetry++;
        roomDetails.Add(new { order = roomPlan.Order, validFirstTry = ok1, validAfterRetry = ok2, errors = errs });
    }

    details.Add(new { topic.Id, topic.Topic, planError = (string?)null, rooms = roomDetails });
}

var pct1 = totalRooms == 0 ? 0 : Math.Round(validFirstTry * 100.0 / totalRooms, 2);
var pct2 = totalRooms == 0 ? 0 : Math.Round(validAfterRetry * 100.0 / totalRooms, 2);
firstRoomLatencies.Sort();
double? medianMs = firstRoomLatencies.Count == 0
    ? null
    : firstRoomLatencies.Count % 2 == 1
        ? Math.Round(firstRoomLatencies[firstRoomLatencies.Count / 2], 1)
        : Math.Round((firstRoomLatencies[firstRoomLatencies.Count / 2 - 1] + firstRoomLatencies[firstRoomLatencies.Count / 2]) / 2.0, 1);

Directory.CreateDirectory(reportsDir);
var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
var report = new
{
    generatedAtUtc = DateTime.UtcNow.ToString("O"),
    mode,
    split,
    promptVersion,
    model = mode == "nvidia" ? model : "demo-local-generator",
    topicsEvaluated = topics.Count,
    roomsEvaluated = totalRooms,
    firstTryValidPct = pct1,
    afterRetryValidPct = pct2,
    medianFirstRoomLatencyMs = medianMs,
    targets = new { firstTryValidPct = 90.0, afterRetryValidPct = 98.0, medianFirstRoomLatencyMs = 15000.0 },
    details
};

var jsonPath = Path.Combine(reportsDir, $"eval-{mode}-{split}-{promptVersion}-{stamp}.json");
await File.WriteAllTextAsync(jsonPath, JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));

var mdPath = Path.Combine(reportsDir, $"eval-{mode}-{split}-{promptVersion}-{stamp}.md");
var md = $"""
    # Rapport d'évaluation IA — Mnemosphere

    - **Date (UTC)** : {report.generatedAtUtc}
    - **Mode** : `{mode}` (`{report.model}`)
    - **Jeu de sujets** : `{split}` ({topics.Count} sujets, {totalRooms} salles)
    - **Version de prompt** : `{promptVersion}`

    | Métrique | Résultat | Objectif (§7.2) |
    |---|---|---|
    | JSON valide au 1er essai | **{pct1}%** | ≥ 90 % |
    | JSON valide après 1 reprise | **{pct2}%** | ≥ 98 % |
    | Latence médiane 1re salle | **{(medianMs.HasValue ? $"{medianMs:0.0} ms" : "n/a")}** | < 15 000 ms |
    """;
await File.WriteAllTextAsync(mdPath, md);

Console.WriteLine($"Report JSON: {jsonPath}");
Console.WriteLine($"Report MD:   {mdPath}");
Console.WriteLine($"Topics: {topics.Count} | Rooms: {totalRooms} | 1st try: {pct1}% | After retry: {pct2}% | Median 1st room: {(medianMs.HasValue ? $"{medianMs:0.0} ms" : "n/a")}");
return pct2 >= 98.0 || totalRooms == 0 ? 0 : 1;

static async Task<string> CompleteAsync(
    string mode,
    HttpClient http,
    string baseUrl,
    string? apiKey,
    string model,
    string systemPrompt,
    string userPrompt,
    string kind,
    string topic,
    int roomCount,
    int roomOrder,
    JsonSerializerOptions jsonOpts)
{
    if (!string.Equals(mode, "nvidia", StringComparison.OrdinalIgnoreCase))
        return DemoAiGenerator.Generate(new AiCompletionRequest("demo", systemPrompt, userPrompt, true, kind, topic, roomCount, roomOrder));

    var payload = new Dictionary<string, object?>
    {
        ["model"] = model,
        ["temperature"] = 0.2,
        ["max_tokens"] = 1800,
        ["response_format"] = new { type = "json_object" },
        ["chat_template_kwargs"] = new Dictionary<string, object> { ["enable_thinking"] = false },
        ["messages"] = new object[]
        {
            new { role = "system", content = systemPrompt },
            new { role = "user", content = userPrompt }
        }
    };

    using var req = new HttpRequestMessage(HttpMethod.Post, baseUrl.TrimEnd('/') + "/chat/completions")
    {
        Content = new StringContent(JsonSerializer.Serialize(payload, jsonOpts), Encoding.UTF8, "application/json")
    };
    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

    using var resp = await http.SendAsync(req);
    var body = await resp.Content.ReadAsStringAsync();
    if (!resp.IsSuccessStatusCode)
        throw new InvalidOperationException($"HTTP {(int)resp.StatusCode} from provider.");

    using var doc = JsonDocument.Parse(body);
    return doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
}

static string GetArg(string[] args, string flag, string fallback)
{
    for (var i = 0; i < args.Length - 1; i++)
        if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
            return args[i + 1];
    return fallback;
}

static string FindRepoRoot()
{
    var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (dir is not null)
    {
        if (File.Exists(Path.Combine(dir.FullName, "Mnemosphere.sln")))
            return dir.FullName;
        dir = dir.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate Mnemosphere.sln");
}

sealed record TopicEntry(string Id, string Split, string Domain, string Topic, int Rooms);
