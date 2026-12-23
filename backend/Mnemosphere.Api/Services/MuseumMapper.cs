using Mnemosphere.Api.Contracts;
using Mnemosphere.Api.Domain;

namespace Mnemosphere.Api.Services;

public static class MuseumMapper
{
    public static MuseumSummaryDto ToSummary(Museum m) => new(
        m.Id,
        m.Topic,
        string.IsNullOrWhiteSpace(m.Title) ? m.Topic : m.Title,
        m.Summary,
        m.TargetRoomCount,
        m.Rooms.Count,
        m.Status.ToString(),
        m.Visibility.ToString(),
        m.ShareToken,
        m.ModelUsed,
        m.PromptVersion,
        m.SchemaVersion,
        m.IsDemoSample,
        m.LastErrorCode,
        m.LastErrorMessage,
        m.CreatedAt,
        m.UpdatedAt
    );

    public static MuseumDetailDto ToDetail(Museum m) => new(
        m.Id,
        m.OwnerId,
        m.Owner?.DisplayName ?? "Conservateur",
        m.Topic,
        string.IsNullOrWhiteSpace(m.Title) ? m.Topic : m.Title,
        m.Summary,
        m.TargetRoomCount,
        m.Status.ToString(),
        m.Visibility.ToString(),
        m.ShareToken,
        m.ModelUsed,
        m.PromptVersion,
        m.SchemaVersion,
        m.IsDemoSample,
        m.LastErrorCode,
        m.LastErrorMessage,
        AiOptions.DisclaimerText,
        m.CreatedAt,
        m.UpdatedAt,
        m.Rooms
            .OrderBy(r => r.OrderIndex)
            .Select(r => new RoomDto(
                r.Id,
                r.OrderIndex,
                r.Title,
                r.Mood,
                r.Layout,
                r.Narration,
                r.Exhibits
                    .OrderBy(e => e.OrderIndex)
                    .Select(e => new ExhibitDto(
                        e.Id,
                        e.OrderIndex,
                        e.Type,
                        e.Title,
                        e.Text,
                        e.AssetRef
                    ))
                    .ToList()
            ))
            .ToList()
    );
}
