namespace Mnemosphere.Api.Services;

public sealed class AiOptions
{
    public const string SectionName = "AI";
    public const string DisclaimerText = "Contenu généré par IA, à vérifier auprès de sources fiables.";

    public string Provider { get; set; } = "Demo";
    public string BaseUrl { get; set; } = "https://integrate.api.nvidia.com/v1";
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "nvidia/nemotron-3.5-lightning-30b-a3b";
    public string FallbackModel { get; set; } = "nvidia/nemotron-3.5-super-vl-120b-a12b";
    public List<string> AvailableModels { get; set; } =
    [
        "nvidia/nemotron-3.5-lightning-30b-a3b",
        "nvidia/nemotron-3.5-super-vl-120b-a12b"
    ];
    public string ActivePromptVersion { get; set; } = "v3";
    public string SchemaVersion { get; set; } = "v1";
    public string PromptsRootPath { get; set; } = "../../ai/prompts";
    public int RequestTimeoutSeconds { get; set; } = 60;
    public int RateLimitDelayMs { get; set; } = 250;
    public int MaxConcurrentJobs { get; set; } = 2;

    public string? ResolveApiKey()
    {
        if (!string.IsNullOrWhiteSpace(ApiKey))
            return ApiKey;
        return Environment.GetEnvironmentVariable("NVIDIA_API_KEY");
    }

    public bool IsLiveConfigured =>
        string.Equals(Provider, "Nvidia", StringComparison.OrdinalIgnoreCase) &&
        !string.IsNullOrWhiteSpace(ResolveApiKey());
}

public sealed class QuotaOptions
{
    public const string SectionName = "Quotas";
    public int DefaultDailyGenerations { get; set; } = 10;
    public int AdminDailyGenerations { get; set; } = 100;
    public int GuideRequestsPerMinute { get; set; } = 20;
}

public sealed class SeedOptions
{
    public const string SectionName = "Seed";
    public bool Enabled { get; set; } = true;
    public string AdminEmail { get; set; } = "admin@mnemosphere.local";
    public string AdminDisplayName { get; set; } = "Administrateur Démo";
    public string UserEmail { get; set; } = "etudiant@mnemosphere.local";
    public string UserDisplayName { get; set; } = "Camille Étudiante";
}
