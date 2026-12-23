using Microsoft.AspNetCore.Identity;

namespace Mnemosphere.Api.Domain;

public static class Roles
{
    public const string User = "User";
    public const string Admin = "Admin";
}

public enum MuseumStatus
{
    Queued = 0,
    Generating = 1,
    Completed = 2,
    Partial = 3,
    Failed = 4,
    WaitingQuota = 5
}

public enum MuseumVisibility
{
    Private = 0,
    Public = 1
}

public enum GenerationRunStatus
{
    Running = 0,
    Completed = 1,
    Partial = 2,
    Failed = 3,
    RateLimited = 4
}

public enum FeedbackStatus
{
    Open = 0,
    Reviewed = 1,
    Resolved = 2
}

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int DailyQuota { get; set; } = 10;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Museum> Museums { get; set; } = new List<Museum>();
    public ICollection<GuideMessage> GuideMessages { get; set; } = new List<GuideMessage>();
    public ICollection<Feedback> Feedbacks { get; set; } = new List<Feedback>();
}

public sealed class Museum
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public ApplicationUser? Owner { get; set; }

    public string Topic { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public int TargetRoomCount { get; set; } = 4;

    public MuseumStatus Status { get; set; } = MuseumStatus.Queued;
    public MuseumVisibility Visibility { get; set; } = MuseumVisibility.Private;
    public string? ShareToken { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;

    public string? PlanJson { get; set; }
    public string ModelUsed { get; set; } = string.Empty;
    public string PromptVersion { get; set; } = "v1";
    public string SchemaVersion { get; set; } = "v1";
    public string? LastErrorCode { get; set; }
    public string? LastErrorMessage { get; set; }
    public bool IsDemoSample { get; set; } = false;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Room> Rooms { get; set; } = new List<Room>();
    public ICollection<GenerationRun> GenerationRuns { get; set; } = new List<GenerationRun>();
    public ICollection<Feedback> Feedbacks { get; set; } = new List<Feedback>();
}

public sealed class Room
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MuseumId { get; set; }
    public Museum? Museum { get; set; }

    public int OrderIndex { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Mood { get; set; } = "blueprint";
    public string Layout { get; set; } = "corridor";
    public string Narration { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Exhibit> Exhibits { get; set; } = new List<Exhibit>();
}

public sealed class Exhibit
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RoomId { get; set; }
    public Room? Room { get; set; }

    public int OrderIndex { get; set; }
    public string Type { get; set; } = "text";
    public string Title { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string? AssetRef { get; set; }
    public string? YearLabel { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<GuideMessage> GuideMessages { get; set; } = new List<GuideMessage>();
    public ICollection<Feedback> Feedbacks { get; set; } = new List<Feedback>();
}

public sealed class GuideMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public ApplicationUser? User { get; set; }

    public Guid ExhibitId { get; set; }
    public Exhibit? Exhibit { get; set; }

    public string Question { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public string ModelUsed { get; set; } = string.Empty;
    public string PromptVersion { get; set; } = "v1";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class GenerationRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MuseumId { get; set; }
    public Museum? Museum { get; set; }

    public string Model { get; set; } = string.Empty;
    public bool FallbackUsed { get; set; }
    public string PromptVersion { get; set; } = "v1";
    public string SchemaVersion { get; set; } = "v1";

    public int RoomsAttempted { get; set; }
    public int RoomsValidFirstTry { get; set; }
    public int RoomsValidAfterRetry { get; set; }
    public int RetryCount { get; set; }

    public long DurationMs { get; set; }
    public long? FirstRoomLatencyMs { get; set; }
    public GenerationRunStatus Status { get; set; } = GenerationRunStatus.Running;
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }

    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class Feedback
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public ApplicationUser? User { get; set; }

    public Guid MuseumId { get; set; }
    public Museum? Museum { get; set; }

    public Guid? ExhibitId { get; set; }
    public Exhibit? Exhibit { get; set; }

    public bool IsHelpful { get; set; }
    public string? Reason { get; set; }
    public string? Comment { get; set; }
    public FeedbackStatus Status { get; set; } = FeedbackStatus.Open;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AiConfiguration
{
    public int Id { get; set; } = 1;
    public string ActiveModel { get; set; } = "nvidia/nemotron-3.5-super-vl-120b-a12b";
    public string FallbackModel { get; set; } = "nvidia/nemotron-3.5-lightning-30b-a3b";
    public string ActivePromptVersion { get; set; } = "v1";
    public string SchemaVersion { get; set; } = "v1";
    public string? PreviousModel { get; set; }
    public string? PreviousPromptVersion { get; set; }
    public string UpdatedBy { get; set; } = "system";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AdminAuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AdminUserId { get; set; }
    public string AdminEmail { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
