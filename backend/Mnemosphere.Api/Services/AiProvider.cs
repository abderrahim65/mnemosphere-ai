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
            ["max_tokens"] = request.ExpectJson ? 2200 : 700,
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
                new PlanRoomItem(1, "Les pionniers d'ARPANET", "Commutation de paquets, liaisons universitaires de 1969 et premiers commutateurs IMP.", "blueprint", "corridor"),
                new PlanRoomItem(2, "TCP/IP et l'architecture ouverte", "Adoption du protocole TCP/IP en 1983, interconnexion de réseaux hétérogènes et principe de bout en bout.", "night", "circle"),
                new PlanRoomItem(3, "La naissance du Web", "Hypertexte, HTTP, HTML au CERN et ouverture au grand public au début des années 1990.", "warm", "gallery"),
                new PlanRoomItem(4, "Infrastructure mondiale et HTTPS", "Câbles optiques sous-marins, démocratisation mobile et généralisation du chiffrement TLS.", "night", "corridor"),
                new PlanRoomItem(5, "Normes et gouvernance ouverte", "Processus RFC, consensus technique à l'IETF et recommandations du W3C depuis 1994.", "warm", "circle"),
                new PlanRoomItem(6, "Défis de sobriété et de confiance", "Impact énergétique des centres de données, archivage pérenne et vérification des sources.", "blueprint", "gallery")
            };
            var plan = new MuseumPlanPayload(
                "L'épopée d'Internet",
                "Un parcours progressif en salles distinctes, des premiers paquets d'ARPANET jusqu'aux infrastructures mondiales contemporaines (mode démonstration local).",
                preset.Take(Math.Clamp(roomCount, 3, 6)).ToList()
            );
            return JsonSerializer.Serialize(plan, SerializerOptions);
        }

        var count = Math.Clamp(roomCount, 3, 6);
        var moods = LocalAssetCatalog.AllowedMoods;
        var layouts = LocalAssetCatalog.AllowedLayouts;
        var stages = new[]
        {
            ("Origines et contexte", "Repères fondateurs, conditions historiques et questions initiales."),
            ("Principes essentiels", "Mécanismes clés, notions structurantes et acteurs déterminants."),
            ("Innovations et tournants", "Ruptures majeures qui ont transformé la discipline."),
            ("Applications et héritage", "Impacts concrets observables aujourd'hui et diffusion."),
            ("Approches comparées", "Regards croisés, variantes culturelles et débats d'analyse."),
            ("Synthèse critique", "Limites connues, sources à croiser et pistes de révision.")
        };

        var rooms = Enumerable.Range(0, count).Select(i =>
            new PlanRoomItem(i + 1, stages[i].Item1, $"{stages[i].Item2} ({topic})", moods[i % moods.Count], layouts[i % layouts.Count])
        ).ToList();

        return JsonSerializer.Serialize(new MuseumPlanPayload(
            $"Exposition : {topic}",
            $"Parcours pédagogique en {count} salles distinctes autour de « {topic} », généré localement en mode démonstration hors-ligne.",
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

        var stages = new (string Title, string Narration, string TextTitle, string TextBody, string TimelineTitle, string TimelineBody, string ImageTitle, string FloatingTitle)[]
        {
            ("Origines et contexte",
                $"Cette première salle pose le cadre historique et conceptuel de « {topic} » afin d'identifier les besoins initiaux et le contexte d'émergence.",
                "Conditions d'émergence",
                $"Avant la consolidation de « {topic} », plusieurs pratiques antérieures et contraintes matérielles préparent le terrain. Cette fiche met en évidence les facteurs sociaux, techniques ou géographiques qui rendent son apparition possible.",
                "Premier repère fondateur",
                $"Phase initiale : les premières traces documentées liées à « {topic} » marquent le passage d'initiatives isolées à une dynamique identifiable. Consultez des sources académiques pour préciser les dates exactes selon la région étudiée.",
                "Planche des fondations",
                "Balise des origines"),
            ("Principes essentiels",
                $"Cette deuxième salle détaille la logique interne de « {topic} » : ses notions de base, ses acteurs clés et les relations entre ses composantes.",
                "Mécanismes structurants",
                $"Comprendre « {topic} » suppose d'identifier comment ses éléments interagissent au quotidien. Cette diapositive synthétise les principes directeurs qui expliquent la stabilité et la diffusion du phénomène dans le temps.",
                "Formalisation des règles",
                $"Étape de structuration : à mesure que « {topic} » se développe, des méthodes communes, des normes ou des repères transmis d'une génération à l'autre viennent organiser les pratiques et faciliter leur apprentissage.",
                "Schéma des interactions",
                "Pivot conceptuel"),
            ("Innovations et tournants",
                $"Cette troisième salle examine les ruptures décisives qui ont fait évoluer « {topic} » vers de nouvelles formes et élargi sa portée.",
                "Rupture et accélération",
                $"Une série de transformations techniques, institutionnelles ou culturelles modifie profondément l'échelle de « {topic} ». Ces changements réduisent certaines limites anciennes tout en introduisant de nouveaux défis d'adaptation.",
                "Tournant majeur",
                $"Période charnière : l'adoption de nouvelles méthodes autour de « {topic} » bouleverse les équilibres établis et provoque une diffusion nettement plus rapide auprès d'un public élargi.",
                "Cartographie des mutations",
                "Prisme de transition"),
            ("Applications et héritage",
                $"Cette quatrième salle relie l'histoire de « {topic} » à ses usages contemporains et à son influence durable sur notre environnement.",
                "Présence dans le monde actuel",
                $"L'héritage de « {topic} » reste visible dans de nombreux domaines éducatifs, culturels ou techniques. Analyser cette continuité aide à distinguer les acquis pérennes des adaptations récentes.",
                "Diffusion contemporaine",
                $"Époque récente : « {topic} » continue de se transformer face aux usages numériques, aux enjeux de préservation et à la mondialisation des échanges. Ces évolutions appellent une mise à jour régulière des connaissances.",
                "Atlas des prolongements",
                "Monolithe d'héritage"),
            ("Approches comparées",
                $"Cette cinquième salle met en regard plusieurs interprétations et variantes régionales afin de nuancer l'étude de « {topic} ».",
                "Pluralité des regards",
                $"Un même sujet peut recevoir des éclairages distincts selon la discipline, la période ou le point de vue géographique. Comparer ces perspectives évite les simplifications excessives et enrichit l'analyse.",
                "Débats méthodologiques",
                $"Controverses et révisions : les chercheurs réexaminent périodiquement les récits établis autour de « {topic} » lorsque de nouvelles archives, mesures ou témoignages viennent nuancer les hypothèses antérieures.",
                "Tableau comparatif symbolique",
                "Écho des interprétations"),
            ("Synthèse critique",
                $"Cette dernière salle invite à prendre du recul sur « {topic} », en distinguant les faits établis des questions encore ouvertes.",
                "Esprit critique et vérification",
                $"Même lorsque les grandes lignes de « {topic} » paraissent consensuelles, les chiffres précis, attributions et causalités doivent toujours être recoupés auprès d'ouvrages de référence et de sources primaires.",
                "Bilan du parcours",
                $"Synthèse finale : ce parcours en mode démonstration offre une trame de révision structurée sur « {topic} ». Activez le fournisseur NVIDIA pour obtenir une rédaction historique spécifique à votre sujet.",
                "Planche de synthèse",
                "Mémoire du parcours")
        };

        var s = stages[idx % stages.Length];
        var payload = new MuseumRoomPayload(
            s.Title,
            mood,
            layout,
            [
                new ExhibitPayload("text", s.TextTitle, s.TextBody),
                new ExhibitPayload("timeline", s.TimelineTitle, s.TimelineBody),
                new ExhibitPayload("image", s.ImageTitle, $"Cette illustration symbolique locale ({assetA}, licence CC0-1.0) accompagne de manière métaphorique la salle « {s.Title} » pour le sujet « {topic} » (mode démonstration hors-ligne).", assetA),
                new ExhibitPayload("floating", s.FloatingTitle, $"Cet objet géométrique préfabriqué ({assetB}) représente un point d'ancrage visuel pour réviser la salle « {s.Title} ». Sélectionnez-le pour ouvrir la fiche complète et interroger le guide IA.", assetB)
            ],
            s.Narration
        );
        return JsonSerializer.Serialize(payload, SerializerOptions);
    }

    private static string GenerateInternetRoom(int order)
    {
        MuseumRoomPayload room = order switch
        {
            1 => new("Les pionniers d'ARPANET", "blueprint", "corridor",
                [
                    new("timeline", "Première liaison UCLA – SRI", "1969 : le 29 octobre, l'équipe de Leonard Kleinrock à UCLA envoie le premier message vers le Stanford Research Institute via ARPANET. La connexion s'interrompt après « LO » avant d'être rétablie pour transmettre « LOGIN »."),
                    new("image", "Topologie en nœuds redondants", "Cette illustration symbolique locale représente la commutation de paquets : chaque message est découpé en fragments indépendants capables de contourner une panne et d'être réassemblés à destination.", "network-nodes"),
                    new("floating", "Calculateurs de routage IMP", "Cet objet géométrique évoque les Interface Message Processors (IMP), mini-ordinateurs dédiés chargés d'acheminer les paquets et d'interconnecter des machines universitaires hétérogènes.", "circuit-matrix"),
                    new("text", "Pourquoi la commutation a tout changé", "En partageant dynamiquement la bande passante entre plusieurs utilisateurs au lieu de réserver un circuit téléphonique exclusif, la commutation de paquets réduit les coûts et fonde la résilience d'Internet.")
                ],
                "À la fin des années 1960, la commutation de paquets permet de relier des ordinateurs distants sans circuit téléphonique dédié."),
            2 => new("TCP/IP et l'architecture ouverte", "night", "circle",
                [
                    new("timeline", "Jour du drapeau TCP/IP", "1983 : le 1er janvier, ARPANET adopte officiellement la suite TCP/IP comme protocole standard. Cette transition coordonnée rend possible l'interconnexion durable de réseaux indépendants à travers le monde."),
                    new("floating", "Sphère d'interconnexion", "Cet objet symbolique figure le dialogue entre réseaux autonomes partageant une même grammaire logique pour échanger des datagrammes sans dépendre d'un constructeur unique.", "orbital-sphere"),
                    new("text", "Principe de bout en bout", "Dans l'architecture TCP/IP, le cœur du réseau reste relativement simple tandis que la fiabilité, le contrôle de congestion et l'interprétation des données sont gérés principalement par les machines aux extrémités."),
                    new("image", "Convergence des normes réseau", "Cette planche symbolique évoque l'emboîtement progressif des couches logiques qui autorisent des applications très variées à circuler sur les mêmes liaisons physiques.", "clockwork-astrolabe")
                ],
                "Dans les années 1970 et 1980, une pile de protocoles ouverte permet d'interconnecter des réseaux hétérogènes."),
            3 => new("La naissance du Web", "warm", "gallery",
                [
                    new("timeline", "Du projet CERN au domaine public", "1989–1993 : au CERN, Tim Berners-Lee formalise HTTP, HTML et les URI pour partager des documents scientifiques. En avril 1993, la mise dans le domaine public accélère l'adoption mondiale des navigateurs."),
                    new("image", "Parchemin vers l'hypertexte", "Cette illustration symbolique traduit le passage du texte strictement linéaire à la navigation associative par liens hypertextes reliant des ressources dispersées sur la planète.", "archival-scroll"),
                    new("floating", "Prisme documentaire", "Cet objet flottant symbolise la séparation claire entre le transport réseau (HTTP), la structure sémantique (HTML) et le rendu visuel interprété par le navigateur de l'utilisateur.", "prism-crystal"),
                    new("text", "Internet n'est pas le Web", "Internet désigne l'infrastructure mondiale qui transporte les paquets entre machines, tandis que le Web est l'un des services applicatifs fonctionnant au-dessus de cette infrastructure, au même titre que le courriel.")
                ],
                "Au CERN, Tim Berners-Lee imagine un système hypertexte reposant sur Internet pour partager les documents scientifiques."),
            4 => new("Infrastructure mondiale et HTTPS", "night", "corridor",
                [
                    new("text", "Les câbles optiques sous-marins", "La grande majorité du trafic intercontinental transite non pas par satellite mais par des centaines de câbles à fibre optique posés sur les fonds marins, capables d'acheminer des térabits par seconde."),
                    new("image", "Atlas planétaire des échanges", "Cette illustration symbolique met en lumière l'interdépendance géographique des continents reliés par des points d'atterrissement et des nœuds d'échange régionaux.", "stellar-atlas"),
                    new("timeline", "Généralisation du chiffrement TLS", "2010–2020 : l'essor des autorités de certification automatisées impose progressivement HTTPS comme norme par défaut, renforçant la confidentialité et l'intégrité des échanges quotidiens."),
                    new("floating", "Onde du signal optique", "Cet objet géométrique évoque la propagation lumineuse modulée dans les fibres optiques, qui remplace les signaux électriques sur les longues distances intercontinentales.", "acoustic-wave")
                ],
                "À partir des années 2000, Internet devient quotidien grâce à la fibre optique, au mobile et au chiffrement."),
            5 => new("Normes et gouvernance ouverte", "warm", "circle",
                [
                    new("text", "RFC et consensus technique", "Les spécifications d'Internet sont publiées sous forme de RFC (Request for Comments) discutées publiquement par des ingénieurs. Ce mode de travail ouvert favorise l'interopérabilité entre logiciels et matériels."),
                    new("floating", "Arche des standards communs", "Cet objet symbolique représente le pont bâti entre des acteurs concurrents qui acceptent néanmoins des règles techniques partagées pour préserver l'unité du réseau mondial.", "marble-arch"),
                    new("timeline", "Création du W3C", "1994 : fondation du World Wide Web Consortium afin de coordonner l'évolution des recommandations ouvertes du Web, comme HTML, CSS et les principes d'accessibilité numérique."),
                    new("image", "Diffusion typographique numérique", "Cette planche symbolique rappelle la continuité historique entre la standardisation de l'imprimerie et celle des formats documentaires ouverts sur le Web.", "printing-press")
                ],
                "La stabilité du réseau repose sur des standards ouverts discutés publiquement."),
            _ => new("Défis de sobriété et de confiance", "blueprint", "gallery",
                [
                    new("image", "Équilibre environnemental", "Cette illustration symbolique souligne la nécessité d'évaluer l'empreinte énergétique et matérielle des centres de données, des réseaux mobiles et des terminaux numériques.", "botanical-plate"),
                    new("text", "Esprit critique en ligne", "Face à la surabondance de contenus automatisés ou non vérifiés, croiser les sources primaires et distinguer faits datés et interprétations reste une compétence indispensable."),
                    new("floating", "Monolithe de mémoire pérenne", "Cet objet évoque le défi de l'archivage numérique sur plusieurs décennies, face à l'obsolescence rapide des formats, des logiciels et des supports physiques.", "geometric-monolith"),
                    new("timeline", "Vers un numérique soutenable", "Années 2020 : multiplication des référentiels d'écoconception web et des débats internationaux sur la gouvernance de l'intelligence artificielle et la protection des données.")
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
