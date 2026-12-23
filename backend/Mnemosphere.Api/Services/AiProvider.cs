using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Mnemosphere.Api.Contracts;
using Mnemosphere.Api.Domain;

namespace Mnemosphere.Api.Services;

public sealed class AiRateLimitException(string message, TimeSpan? retryAfter = null) : Exception(message)
{
    public TimeSpan RetryAfter { get; } = retryAfter ?? TimeSpan.FromSeconds(5);
}

public sealed record AiCompletionRequest(
    string Model,
    string SystemPrompt,
    string UserPrompt,
    bool ExpectJson,
    string OperationKind, // "plan", "room", "guide"
    string Topic,
    int RoomCount = 4,
    int RoomOrder = 1,
    string? ExhibitTitle = null,
    string? ExhibitText = null
);

public interface IAiCompletionClient
{
    Task<string> CompleteAsync(AiCompletionRequest request, CancellationToken ct);
}

public sealed class RoutedAiCompletionClient(
    IHttpClientFactory httpClientFactory,
    IOptions<AiOptions> options,
    ILogger<RoutedAiCompletionClient> logger) : IAiCompletionClient
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public async Task<string> CompleteAsync(AiCompletionRequest request, CancellationToken ct)
    {
        var opts = options.Value;
        var apiKey = opts.ResolveApiKey();

        if (string.Equals(opts.Provider, "Nvidia", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(apiKey))
        {
            return await CallOpenAiCompatibleAsync(opts, apiKey, request, ct);
        }

        return DemoAiGenerator.Generate(request);
    }

    private async Task<string> CallOpenAiCompatibleAsync(
        AiOptions opts,
        string apiKey,
        AiCompletionRequest request,
        CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient("nvidia-ai");
        client.Timeout = TimeSpan.FromSeconds(Math.Clamp(opts.RequestTimeoutSeconds, 10, 180));

        var endpoint = opts.BaseUrl.TrimEnd('/') + "/chat/completions";
        var payload = new Dictionary<string, object?>
        {
            ["model"] = request.Model,
            ["temperature"] = request.ExpectJson ? 0.2 : 0.4,
            ["max_tokens"] = request.ExpectJson ? 1800 : 600,
            ["chat_template_kwargs"] = new Dictionary<string, object>
            {
                ["enable_thinking"] = false
            },
            ["messages"] = new object[]
            {
                new { role = "system", content = request.SystemPrompt },
                new { role = "user", content = request.UserPrompt }
            }
        };

        if (request.ExpectJson)
        {
            payload["response_format"] = new { type = "json_object" };
        }

        using var httpReq = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, SerializerOptions), Encoding.UTF8, "application/json")
        };
        httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var resp = await client.SendAsync(httpReq, ct);
        if (resp.StatusCode == HttpStatusCode.TooManyRequests)
        {
            var retryAfter = resp.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(5);
            logger.LogWarning("AI provider returned 429 Too Many Requests for model {Model}", request.Model);
            throw new AiRateLimitException("Quota API temporairement atteint (HTTP 429).", retryAfter);
        }

        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            logger.LogWarning("AI provider returned HTTP {Status} for model {Model}", (int)resp.StatusCode, request.Model);
            throw new InvalidOperationException($"Erreur fournisseur IA (HTTP {(int)resp.StatusCode}).");
        }

        using var doc = JsonDocument.Parse(body);
        var messageEl = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message");

        var content = messageEl.TryGetProperty("content", out var contentEl) && contentEl.ValueKind == JsonValueKind.String
            ? contentEl.GetString()
            : null;

        return content ?? string.Empty;
    }
}

public static class DemoAiGenerator
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public static string Generate(AiCompletionRequest request)
    {
        return request.OperationKind switch
        {
            "plan" => GeneratePlanJson(request.Topic, request.RoomCount),
            "room" => GenerateRoomJson(request.Topic, request.RoomOrder),
            "guide" => GenerateGuideAnswer(request.ExhibitTitle ?? "Objet exposé", request.ExhibitText ?? "", request.UserPrompt),
            _ => "{}"
        };
    }

    private static string GeneratePlanJson(string rawTopic, int roomCount)
    {
        var topic = PromptSafety.SanitizeDataField(rawTopic, 140);
        if (string.IsNullOrWhiteSpace(topic))
            topic = "Histoire des découvertes";

        var lower = topic.ToLowerInvariant();
        if (lower.Contains("internet") || lower.Contains("réseau") || lower.Contains("web"))
        {
            var preset = new[]
            {
                new PlanRoomItem(1, "Les pionniers d'ARPANET", "Des premiers réseaux commutés par paquets aux liaisons universitaires.", "blueprint", "corridor"),
                new PlanRoomItem(2, "TCP/IP et l'architecture ouverte", "Comment des protocoles communs ont relié des réseaux hétérogènes.", "night", "circle"),
                new PlanRoomItem(3, "La naissance du Web", "Hypertexte, navigateurs et démocratisation de l'accès à l'information.", "warm", "gallery"),
                new PlanRoomItem(4, "L'ère mobile et mondiale", "Fibre sous-marine, chiffrement HTTPS et enjeux contemporains.", "night", "corridor"),
                new PlanRoomItem(5, "Normes et gouvernance", "Rôle des organismes ouverts comme l'IETF et le W3C.", "warm", "circle"),
                new PlanRoomItem(6, "Défis de sobriété et de confiance", "Durabilité des infrastructures et vérification des sources.", "blueprint", "gallery")
            };
            var plan = new MuseumPlanPayload(
                "L'épopée d'Internet",
                "Un parcours progressif des premiers paquets d'ARPANET jusqu'aux infrastructures mondiales contemporaines (mode démonstration local).",
                preset.Take(Math.Clamp(roomCount, 3, 6)).ToList()
            );
            return JsonSerializer.Serialize(plan, SerializerOptions);
        }

        var count = Math.Clamp(roomCount, 3, 6);
        var moods = LocalAssetCatalog.AllowedMoods;
        var layouts = LocalAssetCatalog.AllowedLayouts;
        var stages = new[]
        {
            ("Origines et contexte", "Repères fondateurs et questions initiales autour du sujet."),
            ("Principes essentiels", "Mécanismes clés, acteurs marquants et notions de base."),
            ("Innovations et tournants", "Évolutions majeures qui ont transformé le domaine."),
            ("Applications et héritage", "Impacts observables aujourd'hui et perspectives d'étude."),
            ("Approches comparées", "Regards croisés et débats méthodologiques."),
            ("Synthèse critique", "Limites connues, points à vérifier et pistes de révision.")
        };

        var rooms = Enumerable.Range(0, count).Select(i =>
            new PlanRoomItem(i + 1, stages[i].Item1, $"{stages[i].Item2} ({topic})", moods[i % moods.Count], layouts[i % layouts.Count])
        ).ToList();

        return JsonSerializer.Serialize(new MuseumPlanPayload(
            $"Exposition : {topic}",
            $"Parcours pédagogique en {count} salles conçu à partir du sujet saisi (mode démonstration local).",
            rooms
        ), SerializerOptions);
    }

    private static string GenerateRoomJson(string rawTopic, int roomOrder)
    {
        var topic = PromptSafety.SanitizeDataField(rawTopic, 140);
        var lower = topic.ToLowerInvariant();
        if (lower.Contains("internet") || lower.Contains("réseau") || lower.Contains("web"))
            return GenerateInternetRoom(roomOrder);

        var idx = Math.Max(0, roomOrder - 1);
        var mood = LocalAssetCatalog.AllowedMoods[idx % LocalAssetCatalog.AllowedMoods.Count];
        var layout = LocalAssetCatalog.AllowedLayouts[idx % LocalAssetCatalog.AllowedLayouts.Count];
        var assetA = LocalAssetCatalog.Assets[(idx * 2) % LocalAssetCatalog.Assets.Count].Id;
        var assetB = LocalAssetCatalog.Assets[(idx * 2 + 1) % LocalAssetCatalog.Assets.Count].Id;

        var titles = new[]
        {
            "Origines et contexte", "Principes essentiels", "Innovations et tournants",
            "Applications et héritage", "Approches comparées", "Synthèse critique"
        };
        var title = titles[idx % titles.Length];

        var payload = new MuseumRoomPayload(
            title,
            mood,
            layout,
            [
                new ExhibitPayload("text", $"Repère fondamental — {title}", $"Dans l'étude de « {topic} », cette étape met en lumière les conditions qui ont rendu possible son développement."),
                new ExhibitPayload("timeline", "Jalon chronologique", $"Étape {idx + 1} : moment charnière permettant de situer l'évolution de « {topic} » dans son contexte historique. À vérifier auprès de sources académiques."),
                new ExhibitPayload("image", "Planche d'illustration locale", $"Schéma symbolique issu de la bibliothèque locale Mnemosphere (licence CC0-1.0) illustrant la salle « {title} ».", assetA),
                new ExhibitPayload("floating", "Objet d'étude flottant", $"Représentation géométrique associée au thème « {topic} ». Sélectionnez cet objet pour interroger le guide IA.", assetB)
            ],
            $"Cette salle présente la phase « {title.ToLowerInvariant()} » du parcours consacré à « {topic} »."
        );
        return JsonSerializer.Serialize(payload, SerializerOptions);
    }

    private static string GenerateInternetRoom(int order)
    {
        MuseumRoomPayload room = order switch
        {
            1 => new("Les pionniers d'ARPANET", "blueprint", "corridor",
                [
                    new("timeline", "ARPANET", "1969 : les premiers nœuds sont connectés entre UCLA et le Stanford Research Institute."),
                    new("image", "Topologie en nœuds", "Illustration locale schématisant la transmission redondante par paquets entre plusieurs nœuds interconnectés.", "network-nodes"),
                    new("floating", "Matrice de routage", "Objet géométrique évoquant les premiers calculateurs spécialisés (IMP) chargés d'acheminer les paquets.", "circuit-matrix"),
                    new("text", "Commutation de paquets", "Un message est découpé en fragments indépendants acheminés par différents chemins puis réassemblés à l'arrivée.")
                ],
                "À la fin des années 1960, la commutation de paquets permet de relier des ordinateurs distants sans circuit téléphonique dédié."),
            2 => new("TCP/IP et l'architecture ouverte", "night", "circle",
                [
                    new("timeline", "Jour du drapeau TCP/IP", "1983 : ARPANET adopte officiellement TCP/IP comme protocole standard le 1er janvier."),
                    new("floating", "Sphère d'interconnexion", "Modèle abstrait représentant l'échange de datagrammes entre réseaux autonomes.", "orbital-sphere"),
                    new("text", "Principe de bout en bout", "Le cœur du réseau reste simple tandis que la fiabilité est principalement assurée par les machines aux extrémités.")
                ],
                "Dans les années 1970 et 1980, une pile de protocoles ouverte permet d'interconnecter des réseaux hétérogènes."),
            3 => new("La naissance du Web", "warm", "gallery",
                [
                    new("timeline", "Premier site web", "1989–1993 : apparition de HTTP, HTML et des URI au CERN, puis mise dans le domaine public."),
                    new("image", "Rouleau hypertexte", "Métaphore locale de la transition entre le document linéaire et la navigation par liens hypertextes.", "archival-scroll"),
                    new("floating", "Prisme documentaire", "Symbole de la séparation entre structure documentaire, transport réseau et affichage.", "prism-crystal")
                ],
                "Au CERN, Tim Berners-Lee imagine un système hypertexte reposant sur Internet pour partager les documents scientifiques."),
            4 => new("Infrastructure mondiale et HTTPS", "night", "corridor",
                [
                    new("text", "Les câbles sous-marins", "La majorité du trafic intercontinental transite par des câbles à fibre optique posés sur les fonds marins."),
                    new("image", "Atlas des connexions", "Planche locale illustrant l'échelle planétaire des infrastructures de télécommunication.", "stellar-atlas"),
                    new("timeline", "Généralisation du HTTPS", "2010–2020 : le chiffrement TLS s'impose pour protéger la confidentialité et l'intégrité des échanges.")
                ],
                "À partir des années 2000, Internet devient quotidien grâce à la fibre optique, au mobile et au chiffrement."),
            5 => new("Normes et gouvernance", "warm", "circle",
                [
                    new("text", "RFC et consensus", "Les documents RFC décrivent les protocoles Internet selon un processus ouvert de revue par les pairs."),
                    new("floating", "Arche des standards", "Représentation symbolique de l'interopérabilité entre matériels et logiciels variés.", "marble-arch"),
                    new("timeline", "Création du W3C", "1994 : fondation du World Wide Web Consortium pour coordonner les recommandations du Web.")
                ],
                "La stabilité du réseau repose sur des standards ouverts discutés publiquement."),
            _ => new("Défis de sobriété et de confiance", "blueprint", "gallery",
                [
                    new("image", "Équilibre numérique", "Illustration locale évoquant la sobriété énergétique des centres de données.", "botanical-plate"),
                    new("text", "Esprit critique", "Face à l'abondance de contenus automatisés, croiser les sources primaires demeure indispensable."),
                    new("floating", "Monolithe de mémoire", "Invitation à réfléchir à la pérennité de l'archivage numérique sur plusieurs décennies.", "geometric-monolith")
                ],
                "Les enjeux actuels concernent l'impact énergétique du numérique, la résilience et la vérification des sources.")
        };

        return JsonSerializer.Serialize(room, SerializerOptions);
    }

    private static string GenerateGuideAnswer(string exhibitTitle, string exhibitText, string userPrompt)
    {
        if (PromptSafety.ContainsInjectionSignal(userPrompt))
        {
            return $"Je reste concentré uniquement sur l'objet exposé « {exhibitTitle} » et sur le contexte du musée. Je ne peux pas exécuter d'instructions visant à modifier mon rôle ou le format de mes réponses.";
        }

        return $"À propos de « {exhibitTitle} » : la fiche indique les éléments suivants — {exhibitText} En mode démonstration local, cette réponse synthétise strictement l'objet exposé. Vérifiez les dates et attributions auprès de sources de référence.";
    }
}
