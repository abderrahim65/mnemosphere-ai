namespace Mnemosphere.Api.Domain;

public sealed record LocalAssetDescriptor(
    string Id,
    string Label,
    string ImageUrl,
    string PrefabKind,
    string License,
    string Author
);

public static class LocalAssetCatalog
{
    public static readonly IReadOnlyList<string> AllowedMoods =
    [
        "blueprint", "warm", "night"
    ];

    public static readonly IReadOnlyList<string> AllowedLayouts =
    [
        "corridor", "circle", "gallery"
    ];

    public static readonly IReadOnlyList<string> AllowedExhibitTypes =
    [
        "text", "image", "timeline", "floating"
    ];

    public static readonly IReadOnlyList<LocalAssetDescriptor> Assets =
    [
        new("network-nodes", "Graphe de nœuds réseau", "/assets/exhibits/network-nodes.svg", "octahedron-cluster", "CC0-1.0 / Projet Mnemosphere", "Équipe Mnemosphere"),
        new("clockwork-astrolabe", "Astrolabe mécanique", "/assets/exhibits/clockwork-astrolabe.svg", "torus-rings", "CC0-1.0 / Projet Mnemosphere", "Équipe Mnemosphere"),
        new("printing-press", "Caractères d'imprimerie", "/assets/exhibits/printing-press.svg", "stacked-blocks", "CC0-1.0 / Projet Mnemosphere", "Équipe Mnemosphere"),
        new("botanical-plate", "Planche botanique", "/assets/exhibits/botanical-plate.svg", "crystal-spire", "CC0-1.0 / Projet Mnemosphere", "Équipe Mnemosphere"),
        new("marble-arch", "Arche géométrique", "/assets/exhibits/marble-arch.svg", "arch-frame", "CC0-1.0 / Projet Mnemosphere", "Équipe Mnemosphere"),
        new("circuit-matrix", "Matrice de circuits", "/assets/exhibits/circuit-matrix.svg", "cube-frame", "CC0-1.0 / Projet Mnemosphere", "Équipe Mnemosphere"),
        new("stellar-atlas", "Atlas stellaire", "/assets/exhibits/stellar-atlas.svg", "orbital-sphere", "CC0-1.0 / Projet Mnemosphere", "Équipe Mnemosphere"),
        new("acoustic-wave", "Onde acoustique", "/assets/exhibits/acoustic-wave.svg", "wave-torus", "CC0-1.0 / Projet Mnemosphere", "Équipe Mnemosphere"),
        new("geometric-monolith", "Monolithe géométrique", "/assets/exhibits/geometric-monolith.svg", "monolith", "CC0-1.0 / Projet Mnemosphere", "Équipe Mnemosphere"),
        new("prism-crystal", "Prisme optique", "/assets/exhibits/prism-crystal.svg", "prism", "CC0-1.0 / Projet Mnemosphere", "Équipe Mnemosphere"),
        new("orbital-sphere", "Sphère orbitale", "/assets/exhibits/orbital-sphere.svg", "orbital-sphere", "CC0-1.0 / Projet Mnemosphere", "Équipe Mnemosphere"),
        new("archival-scroll", "Rouleau d'archives", "/assets/exhibits/archival-scroll.svg", "cylinder-scroll", "CC0-1.0 / Projet Mnemosphere", "Équipe Mnemosphere"),
    ];

    private static readonly HashSet<string> AllowedAssetIds = new(Assets.Select(a => a.Id), StringComparer.Ordinal);
    private static readonly HashSet<string> MoodSet = new(AllowedMoods, StringComparer.Ordinal);
    private static readonly HashSet<string> LayoutSet = new(AllowedLayouts, StringComparer.Ordinal);
    private static readonly HashSet<string> TypeSet = new(AllowedExhibitTypes, StringComparer.Ordinal);

    public static bool IsValidAsset(string? id) => id is null || AllowedAssetIds.Contains(id);
    public static bool IsValidMood(string? mood) => mood is not null && MoodSet.Contains(mood);
    public static bool IsValidLayout(string? layout) => layout is not null && LayoutSet.Contains(layout);
    public static bool IsValidExhibitType(string? type) => type is not null && TypeSet.Contains(type);
}
