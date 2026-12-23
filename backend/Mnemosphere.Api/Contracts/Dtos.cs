namespace Mnemosphere.Api.Contracts;

public sealed record RegisterRequest(string Email, string Password, string DisplayName);
public sealed record LoginRequest(string Email, string Password);

public sealed record UserDto(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    int DailyQuota,
    int UsedToday,
    bool IsActive
);

public sealed record CreateMuseumRequest(
    string Topic,
    int RoomCount = 4,
    string? IdempotencyKey = null
);

public sealed record RenameMuseumRequest(string Title);

public sealed record MuseumSummaryDto(
    Guid Id,
    string Topic,
    string Title,
    string Summary,
    int TargetRoomCount,
    int GeneratedRoomCount,
    string Status,
    string Visibility,
    string? ShareToken,
    string ModelUsed,
    string PromptVersion,
    string SchemaVersion,
    bool IsDemoSample,
    string? LastErrorCode,
    string? LastErrorMessage,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);

public sealed record ExhibitDto(
    Guid Id,
    int OrderIndex,
    string Type,
    string Title,
    string Text,
    string? AssetId
);

public sealed record RoomDto(
    Guid Id,
    int OrderIndex,
    string Title,
    string Mood,
    string Layout,
    string Narration,
    IReadOnlyList<ExhibitDto> Exhibits
);

public sealed record MuseumDetailDto(
    Guid Id,
    Guid OwnerId,
    string OwnerDisplayName,
    string Topic,
    string Title,
    string Summary,
    int TargetRoomCount,
    string Status,
    string Visibility,
    string? ShareToken,
    string ModelUsed,
    string PromptVersion,
    string SchemaVersion,
    bool IsDemoSample,
    string? LastErrorCode,
    string? LastErrorMessage,
    string AiDisclaimer,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<RoomDto> Rooms
);

public sealed record ShareLinkResponse(string ShareToken, string SharePath, string Visibility);

public sealed record GuideQuestionRequest(string Question);

public sealed record GuideMessageDto(
    Guid Id,
    Guid ExhibitId,
    string Question,
    string Answer,
    string ModelUsed,
    string PromptVersion,
    string AiDisclaimer,
    DateTimeOffset CreatedAt
);

public sealed record FeedbackRequest(
    Guid MuseumId,
    Guid? ExhibitId,
    bool IsHelpful,
    string? Reason,
    string? Comment
);

public sealed record FeedbackDto(
    Guid Id,
    Guid MuseumId,
    string MuseumTitle,
    Guid? ExhibitId,
    string? ExhibitTitle,
    string UserEmail,
    bool IsHelpful,
    string? Reason,
    string? Comment,
    string Status,
    DateTimeOffset CreatedAt
);

public sealed record UpdateFeedbackStatusRequest(string Status);

public sealed record UpdateAiConfigRequest(string ActiveModel, string? FallbackModel, string ActivePromptVersion);

public sealed record UpdateAdminUserRequest(bool? IsActive, int? DailyQuota);

public sealed record AdminUserDto(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    bool IsActive,
    int DailyQuota,
    int MuseumCount,
    int UsedToday,
    DateTimeOffset CreatedAt
);

public sealed record GenerationRunDto(
    Guid Id,
    Guid MuseumId,
    string MuseumTitle,
    string Model,
    bool FallbackUsed,
    string PromptVersion,
    string SchemaVersion,
    int RoomsAttempted,
    int RoomsValidFirstTry,
    int RoomsValidAfterRetry,
    int RetryCount,
    long DurationMs,
    long? FirstRoomLatencyMs,
    string Status,
    string? ErrorCode,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt
);

public sealed record AdminAuditLogDto(
    Guid Id,
    string AdminEmail,
    string Action,
    string Target,
    string Details,
    DateTimeOffset CreatedAt
);

public sealed record AiStatusDto(
    string ProviderMode,
    bool LiveApiConfigured,
    string ActiveModel,
    string FallbackModel,
    string ActivePromptVersion,
    string SchemaVersion,
    string? PreviousModel,
    string? PreviousPromptVersion,
    IReadOnlyList<string> AvailableModels,
    IReadOnlyList<string> AvailablePromptVersions,
    int TotalRuns,
    double FirstTryValidRatePct,
    double AfterRetryValidRatePct,
    double? MedianFirstRoomLatencyMs,
    int HelpfulFeedbackCount,
    int UnhelpfulFeedbackCount,
    double? HelpfulRatePct,
    int OpenFeedbackCount,
    IReadOnlyList<GenerationRunDto> RecentRuns,
    IReadOnlyList<AdminAuditLogDto> RecentAuditLogs
);

// AI JSON Schema contracts
public sealed record PlanRoomItem(
    int Order,
    string Title,
    string Focus,
    string Mood,
    string Layout
);

public sealed record MuseumPlanPayload(
    string Title,
    string Summary,
    List<PlanRoomItem> Rooms
);

public sealed record ExhibitPayload(
    string Type,
    string Title,
    string Text,
    string? AssetId = null
);

public sealed record MuseumRoomPayload(
    string Title,
    string Mood,
    string Layout,
    List<ExhibitPayload> Exhibits,
    string? Narration = null
);
