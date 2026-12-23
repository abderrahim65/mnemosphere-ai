using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mnemosphere.Api.Domain;
using Mnemosphere.Api.Services;

namespace Mnemosphere.Api.Data;

public static class SeedData
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("SeedData");
        var seedOpts = sp.GetRequiredService<IOptions<SeedOptions>>().Value;
        var aiOpts = sp.GetRequiredService<IOptions<AiOptions>>().Value;
        var quotaOpts = sp.GetRequiredService<IOptions<QuotaOptions>>().Value;

        if (db.Database.IsNpgsql())
        {
            var pending = await db.Database.GetPendingMigrationsAsync();
            if (pending.Any())
                await db.Database.MigrateAsync();
            else
                await db.Database.EnsureCreatedAsync();
        }
        else if (db.Database.IsRelational())
        {
            await db.Database.EnsureCreatedAsync();
        }

        if (!await db.AiConfigurations.AnyAsync(c => c.Id == 1))
        {
            db.AiConfigurations.Add(new AiConfiguration
            {
                Id = 1,
                ActiveModel = aiOpts.Model,
                FallbackModel = aiOpts.FallbackModel,
                ActivePromptVersion = aiOpts.ActivePromptVersion,
                SchemaVersion = aiOpts.SchemaVersion,
                PreviousModel = aiOpts.FallbackModel,
                PreviousPromptVersion = "v1",
                UpdatedBy = "system",
                UpdatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in new[] { Roles.User, Roles.Admin })
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole<Guid>(role));
        }

        if (!seedOpts.Enabled)
            return;

        var env = sp.GetRequiredService<IWebHostEnvironment>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var adminPassword = Environment.GetEnvironmentVariable("SEED_ADMIN_PASSWORD")
            ?? (env.IsDevelopment() || env.IsEnvironment("Testing") ? "Admin!Mnemo2026" : null);
        var userPassword = Environment.GetEnvironmentVariable("SEED_USER_PASSWORD")
            ?? (env.IsDevelopment() || env.IsEnvironment("Testing") ? "Etudiant!Mnemo2026" : null);

        if (string.IsNullOrWhiteSpace(adminPassword) || string.IsNullOrWhiteSpace(userPassword))
        {
            logger.LogWarning("Skipping demo user seeding outside Development because SEED_ADMIN_PASSWORD / SEED_USER_PASSWORD are not set.");
            return;
        }

        var admin = await EnsureUserAsync(userManager, seedOpts.AdminEmail, seedOpts.AdminDisplayName, adminPassword, quotaOpts.AdminDailyGenerations, [Roles.Admin, Roles.User], logger);
        var student = await EnsureUserAsync(userManager, seedOpts.UserEmail, seedOpts.UserDisplayName, userPassword, quotaOpts.DefaultDailyGenerations, [Roles.User], logger);

        if (student is null || admin is null)
            return;

        if (!await db.Museums.AnyAsync(m => m.IsDemoSample))
        {
            var internetMuseum = BuildInternetSample(student.Id, aiOpts.Model);
            var printingMuseum = BuildPrintingSample(student.Id, aiOpts.Model);
            db.Museums.AddRange(internetMuseum, printingMuseum);

            db.GenerationRuns.Add(new GenerationRun
            {
                MuseumId = internetMuseum.Id,
                Model = aiOpts.Model,
                PromptVersion = "v1",
                SchemaVersion = "v1",
                RoomsAttempted = 4,
                RoomsValidFirstTry = 4,
                RoomsValidAfterRetry = 4,
                RetryCount = 0,
                DurationMs = 4200,
                FirstRoomLatencyMs = 1150,
                Status = GenerationRunStatus.Completed,
                StartedAt = DateTimeOffset.UtcNow.AddDays(-2),
                CompletedAt = DateTimeOffset.UtcNow.AddDays(-2).AddSeconds(4.2)
            });

            db.GenerationRuns.Add(new GenerationRun
            {
                MuseumId = printingMuseum.Id,
                Model = aiOpts.Model,
                PromptVersion = "v2",
                SchemaVersion = "v1",
                RoomsAttempted = 3,
                RoomsValidFirstTry = 3,
                RoomsValidAfterRetry = 3,
                RetryCount = 0,
                DurationMs = 3100,
                FirstRoomLatencyMs = 980,
                Status = GenerationRunStatus.Completed,
                StartedAt = DateTimeOffset.UtcNow.AddDays(-1),
                CompletedAt = DateTimeOffset.UtcNow.AddDays(-1).AddSeconds(3.1)
            });

            db.Feedbacks.Add(new Feedback
            {
                UserId = student.Id,
                MuseumId = internetMuseum.Id,
                IsHelpful = true,
                Reason = "Clair et structuré",
                Comment = "Excellente progression entre ARPANET et la naissance du Web.",
                Status = FeedbackStatus.Reviewed,
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-12)
            });

            await db.SaveChangesAsync();
            logger.LogInformation("Seeded 2 public sample museums for offline demonstration.");
        }
    }

    private static async Task<ApplicationUser?> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string displayName,
        string password,
        int dailyQuota,
        string[] roles,
        ILogger logger)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is not null)
            return user;

        user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            DisplayName = displayName,
            DailyQuota = dailyQuota,
            IsActive = true
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            logger.LogError("Failed to seed user {Email}: {Errors}", email, string.Join(", ", result.Errors.Select(e => e.Description)));
            return null;
        }

        await userManager.AddToRolesAsync(user, roles);
        return user;
    }

    private static Museum BuildInternetSample(Guid ownerId, string model) => new()
    {
        OwnerId = ownerId,
        Topic = "L'histoire d'Internet",
        Title = "L'épopée d'Internet",
        Summary = "Des premiers paquets transmis sur ARPANET jusqu'aux câbles sous-marins et au chiffrement moderne du Web.",
        TargetRoomCount = 4,
        Status = MuseumStatus.Completed,
        Visibility = MuseumVisibility.Public,
        ShareToken = "demo-internet-2026",
        IdempotencyKey = "seed-internet-v1",
        ModelUsed = model,
        PromptVersion = "v1",
        SchemaVersion = "v1",
        IsDemoSample = true,
        CreatedAt = DateTimeOffset.UtcNow.AddDays(-2),
        UpdatedAt = DateTimeOffset.UtcNow.AddDays(-2),
        Rooms =
        [
            new Room
            {
                OrderIndex = 1,
                Title = "Les pionniers d'ARPANET",
                Mood = "blueprint",
                Layout = "corridor",
                Narration = "À la fin des années 1960, la commutation de paquets remplace progressivement les circuits dédiés pour relier des centres de recherche.",
                Exhibits =
                [
                    new Exhibit { OrderIndex = 1, Type = "timeline", Title = "ARPANET", Text = "1969 : les premiers nœuds sont connectés entre UCLA et le Stanford Research Institute." },
                    new Exhibit { OrderIndex = 2, Type = "image", Title = "Topologie en nœuds", Text = "Planche locale illustrant la redondance des routes entre machines interconnectées.", AssetRef = "network-nodes" },
                    new Exhibit { OrderIndex = 3, Type = "floating", Title = "Matrice de routage", Text = "Volume géométrique symbolisant les premiers commutateurs dédiés (IMP).", AssetRef = "circuit-matrix" },
                    new Exhibit { OrderIndex = 4, Type = "text", Title = "Commutation de paquets", Text = "Chaque message est découpé en paquets autonomes acheminés indépendamment puis réassemblés à destination." }
                ]
            },
            new Room
            {
                OrderIndex = 2,
                Title = "TCP/IP et l'architecture ouverte",
                Mood = "night",
                Layout = "circle",
                Narration = "Pour relier des réseaux hétérogènes, une suite de protocoles commune est adoptée et standardisée publiquement.",
                Exhibits =
                [
                    new Exhibit { OrderIndex = 1, Type = "timeline", Title = "Adoption officielle de TCP/IP", Text = "1983 : le 1er janvier, ARPANET bascule vers TCP/IP, permettant l'interconnexion durable de réseaux multiples." },
                    new Exhibit { OrderIndex = 2, Type = "floating", Title = "Sphère d'interconnexion", Text = "Représentation préfabriquée évoquant le dialogue entre réseaux autonomes.", AssetRef = "orbital-sphere" },
                    new Exhibit { OrderIndex = 3, Type = "text", Title = "Simplicité du cœur de réseau", Text = "Les protocoles privilégient un transport neutre au centre et confient l'intelligence applicative aux extrémités." }
                ]
            },
            new Room
            {
                OrderIndex = 3,
                Title = "La naissance du Web",
                Mood = "warm",
                Layout = "gallery",
                Narration = "Au CERN, l'invention de l'hypertexte sur Internet ouvre l'accès documentaire au grand public.",
                Exhibits =
                [
                    new Exhibit { OrderIndex = 1, Type = "timeline", Title = "HTTP, HTML et domaine public", Text = "1989–1993 : naissance des bases du World Wide Web, placées sous licence ouverte par le CERN." },
                    new Exhibit { OrderIndex = 2, Type = "image", Title = "Parchemin hypertexte", Text = "Métaphore graphique locale de la navigation non linéaire par liens.", AssetRef = "archival-scroll" },
                    new Exhibit { OrderIndex = 3, Type = "floating", Title = "Prisme documentaire", Text = "Objet flottant figurant la séparation entre transport, structure et rendu visuel.", AssetRef = "prism-crystal" }
                ]
            },
            new Room
            {
                OrderIndex = 4,
                Title = "Infrastructure mondiale et HTTPS",
                Mood = "night",
                Layout = "corridor",
                Narration = "Aujourd'hui, les échanges mondiaux s'appuient majoritairement sur des fibres sous-marines et un chiffrement généralisé.",
                Exhibits =
                [
                    new Exhibit { OrderIndex = 1, Type = "text", Title = "Fibre optique sous-marine", Text = "Des centaines de câbles posés au fond des océans assurent l'essentiel du débit intercontinental." },
                    new Exhibit { OrderIndex = 2, Type = "image", Title = "Atlas des échanges", Text = "Illustration locale symbolisant l'interdépendance des réseaux à l'échelle du globe.", AssetRef = "stellar-atlas" },
                    new Exhibit { OrderIndex = 3, Type = "timeline", Title = "Généralisation du TLS", Text = "2010–2020 : la transition vers HTTPS sécurise l'intégrité et la confidentialité des navigations quotidiennes." }
                ]
            }
        ]
    };

    private static Museum BuildPrintingSample(Guid ownerId, string model) => new()
    {
        OwnerId = ownerId,
        Topic = "La révolution de l'imprimerie",
        Title = "De l'atelier typographique au savoir partagé",
        Summary = "Comment les caractères mobiles et la presse ont accéléré la circulation des idées en Europe et au-delà.",
        TargetRoomCount = 3,
        Status = MuseumStatus.Completed,
        Visibility = MuseumVisibility.Public,
        ShareToken = "demo-imprimerie-2026",
        IdempotencyKey = "seed-printing-v1",
        ModelUsed = model,
        PromptVersion = "v2",
        SchemaVersion = "v1",
        IsDemoSample = true,
        CreatedAt = DateTimeOffset.UtcNow.AddDays(-1),
        UpdatedAt = DateTimeOffset.UtcNow.AddDays(-1),
        Rooms =
        [
            new Room
            {
                OrderIndex = 1,
                Title = "Manuscrits et xylographie",
                Mood = "warm",
                Layout = "corridor",
                Narration = "Avant l'atelier de Mayence, la copie manuscrite et la gravure sur bois formaient déjà des traditions riches en Asie et autour de la Méditerranée.",
                Exhibits =
                [
                    new Exhibit { OrderIndex = 1, Type = "image", Title = "Rouleau et codex", Text = "Illustration locale évoquant la transition vers les feuillets reliés facilitant la consultation.", AssetRef = "archival-scroll" },
                    new Exhibit { OrderIndex = 2, Type = "timeline", Title = "Premiers caractères en argile", Text = "XIe siècle : des sources historiques attribuent à Bi Sheng en Chine une technique de caractères mobiles." },
                    new Exhibit { OrderIndex = 3, Type = "text", Title = "Temps de copie", Text = "Reproduire un ouvrage complet à la main mobilisait parfois plusieurs mois de travail dans un scriptorium." }
                ]
            },
            new Room
            {
                OrderIndex = 2,
                Title = "La presse de Gutenberg",
                Mood = "blueprint",
                Layout = "circle",
                Narration = "Vers 1450, la combinaison de caractères métalliques réutilisables, d'une encre adaptée et d'une presse à vis abaisse fortement le coût du livre.",
                Exhibits =
                [
                    new Exhibit { OrderIndex = 1, Type = "floating", Title = "Casse typographique", Text = "Objet géométrique local évoquant la composition modulaire d'une page.", AssetRef = "printing-press" },
                    new Exhibit { OrderIndex = 2, Type = "timeline", Title = "Bible à 42 lignes", Text = "Vers 1455 : imprimée à Mayence, elle démontre la régularité visuelle de la typographie naissante." },
                    new Exhibit { OrderIndex = 3, Type = "text", Title = "Alliage métallique", Text = "Le mélange de plomb, d'étain et d'antimoine permet de fondre rapidement des lettres durables et homogènes." }
                ]
            },
            new Room
            {
                OrderIndex = 3,
                Title = "Diffusion et esprit critique",
                Mood = "night",
                Layout = "gallery",
                Narration = "L'essor du livre favorise les échanges scientifiques, mais soulève déjà la question de la fiabilité et de la correction des textes.",
                Exhibits =
                [
                    new Exhibit { OrderIndex = 1, Type = "image", Title = "Planches naturalistes", Text = "La reproductibilité des gravures rend possibles les premières encyclopédies botaniques comparées.", AssetRef = "botanical-plate" },
                    new Exhibit { OrderIndex = 2, Type = "text", Title = "Standardisation et errata", Text = "Les éditions imprimées permettent de diffuser plus largement les découvertes, ainsi que les corrections entre éditions." },
                    new Exhibit { OrderIndex = 3, Type = "floating", Title = "Arche éditoriale", Text = "Symbole du pont entre conservation patrimoniale et accès collectif à la connaissance.", AssetRef = "marble-arch" }
                ]
            }
        ]
    };
}
