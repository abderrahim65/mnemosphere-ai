using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Mnemosphere.Api.Data;
using Mnemosphere.Api.Domain;
using Mnemosphere.Api.Hubs;
using Xunit;

namespace Mnemosphere.Tests;

public sealed class GenerationHubAuthTests
{
    private sealed class RecordingGroupManager : IGroupManager
    {
        public List<(string ConnectionId, string GroupName)> Added { get; } = [];
        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
        {
            Added.Add((connectionId, groupName));
            return Task.CompletedTask;
        }
        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class StubHubCallerContext(string connectionId, ClaimsPrincipal? user) : HubCallerContext
    {
        public override string ConnectionId => connectionId;
        public override string? UserIdentifier => user?.FindFirstValue(ClaimTypes.NameIdentifier);
        public override ClaimsPrincipal? User => user;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override Microsoft.AspNetCore.Http.Features.IFeatureCollection Features => throw new NotSupportedException();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() { }
    }

    private static ClaimsPrincipal MakeUser(Guid id, params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, id.ToString()) };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    [Fact]
    public async Task JoinMuseum_EnforcesOwnershipAdminAndPublicVisibility()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"mnemo-hub-{Guid.NewGuid():N}.db");
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite($"Data Source={dbPath}")
                .Options;

            await using var db = new AppDbContext(opts);
            await db.Database.EnsureCreatedAsync();

            var ownerId = Guid.NewGuid();
            var otherId = Guid.NewGuid();
            var adminId = Guid.NewGuid();
            db.Users.AddRange(
                new ApplicationUser { Id = ownerId, UserName = "owner@test.local", Email = "owner@test.local", DisplayName = "Owner" },
                new ApplicationUser { Id = otherId, UserName = "other@test.local", Email = "other@test.local", DisplayName = "Other" },
                new ApplicationUser { Id = adminId, UserName = "admin@test.local", Email = "admin@test.local", DisplayName = "Admin" }
            );

            var privateMuseum = new Museum
            {
                OwnerId = ownerId,
                Topic = "Privé",
                Title = "Musée privé",
                IdempotencyKey = "hub-priv",
                Visibility = MuseumVisibility.Private
            };
            var publicMuseum = new Museum
            {
                OwnerId = ownerId,
                Topic = "Public",
                Title = "Musée public",
                IdempotencyKey = "hub-pub",
                Visibility = MuseumVisibility.Public
            };
            db.Museums.AddRange(privateMuseum, publicMuseum);
            await db.SaveChangesAsync();

            // Other user CANNOT join owner's private museum stream
            var otherGroups = new RecordingGroupManager();
            var otherHub = new GenerationHub(db)
            {
                Context = new StubHubCallerContext("conn-other", MakeUser(otherId, Roles.User)),
                Groups = otherGroups
            };
            await Assert.ThrowsAsync<HubException>(() => otherHub.JoinMuseum(privateMuseum.Id.ToString()));
            Assert.Empty(otherGroups.Added);

            // Owner CAN join own private museum stream
            var ownerGroups = new RecordingGroupManager();
            var ownerHub = new GenerationHub(db)
            {
                Context = new StubHubCallerContext("conn-owner", MakeUser(ownerId, Roles.User)),
                Groups = ownerGroups
            };
            await ownerHub.JoinMuseum(privateMuseum.Id.ToString());
            Assert.Contains(ownerGroups.Added, g => g.GroupName == GenerationHub.GroupName(privateMuseum.Id));

            // Admin CAN join private museum stream
            var adminGroups = new RecordingGroupManager();
            var adminHub = new GenerationHub(db)
            {
                Context = new StubHubCallerContext("conn-admin", MakeUser(adminId, Roles.Admin)),
                Groups = adminGroups
            };
            await adminHub.JoinMuseum(privateMuseum.Id.ToString());
            Assert.Contains(adminGroups.Added, g => g.GroupName == GenerationHub.GroupName(privateMuseum.Id));

            // Other user CAN join public museum stream
            await otherHub.JoinMuseum(publicMuseum.Id.ToString());
            Assert.Contains(otherGroups.Added, g => g.GroupName == GenerationHub.GroupName(publicMuseum.Id));
        }
        finally
        {
            foreach (var suffix in new[] { "", "-shm", "-wal" })
            {
                if (File.Exists(dbPath + suffix)) File.Delete(dbPath + suffix);
            }
        }
    }
}
