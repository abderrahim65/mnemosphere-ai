using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Mnemosphere.Api.Data;
using Mnemosphere.Api.Domain;
using System.Security.Claims;

namespace Mnemosphere.Api.Hubs;

[Authorize]
public sealed class GenerationHub(AppDbContext db) : Hub
{
    public static string GroupName(Guid museumId) => $"museum:{museumId:D}";

    public async Task JoinMuseum(string museumId)
    {
        if (!Guid.TryParse(museumId, out var id))
            throw new HubException("Identifiant de musée invalide.");

        var userIdStr = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            throw new HubException("Authentification requise.");

        var isAdmin = Context.User?.IsInRole(Roles.Admin) ?? false;
        var museum = await db.Museums.AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => new { m.Id, m.OwnerId, m.Visibility })
            .FirstOrDefaultAsync();

        if (museum is null)
            throw new HubException("Musée introuvable.");

        if (museum.OwnerId != userId && !isAdmin && museum.Visibility != MuseumVisibility.Public)
            throw new HubException("Accès refusé à ce flux de génération.");

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(id));
    }

    public async Task LeaveMuseum(string museumId)
    {
        if (Guid.TryParse(museumId, out var id))
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(id));
    }
}
