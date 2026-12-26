using System.Text.Json;
using System.Text.RegularExpressions;
using Mnemosphere.Api.Contracts;
using Mnemosphere.Api.Domain;

namespace Mnemosphere.Api.Services;

public sealed record ValidationResult<T>(bool IsValid, T? Value, IReadOnlyList<string> Errors);

public static partial class MuseumJsonValidator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = false,
        ReadCommentHandling = JsonCommentHandling.Disallow
    };

    [GeneratedRegex(@"(https?://|ftp://|javascript:|vbscript:|data:\s*[\w/+-]+;|<\s*/?\s*(script|iframe|object|embed|svg|img|style|link|meta|form)\b|on(error|load|click|mouseover)\s*=)", RegexOptions.IgnoreCase)]
    private static partial Regex ForbiddenTokenRegex();

    [GeneratedRegex(@"```")]
    private static partial Regex CodeFenceRegex();

    public static ValidationResult<MuseumPlanPayload> ValidatePlan(string rawJson, int expectedRoomCount)
    {
        var errors = new List<string>();
        var cleaned = StripJsonWrapper(rawJson);

        if (string.IsNullOrWhiteSpace(cleaned))
            return new(false, null, ["Empty AI response for plan."]);

        MuseumPlanPayload? payload;
        try
        {
            using var doc = JsonDocument.Parse(cleaned);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return new(false, null, ["Plan root must be a JSON object."]);

            CheckAllowedProperties(doc.RootElement, ["title", "summary", "rooms"], "plan", errors);
            payload = doc.RootElement.Deserialize<MuseumPlanPayload>(JsonOptions);
        }
        catch (JsonException ex)
        {
            return new(false, null, [$"Invalid JSON syntax: {ex.Message}"]);
        }

        if (payload is null)
            return new(false, null, ["Unable to deserialize museum plan."]);

        ValidateSafeText(payload.Title, "title", 3, 120, errors);
        ValidateSafeText(payload.Summary, "summary", 10, 600, errors);

        if (payload.Rooms is null || payload.Rooms.Count != expectedRoomCount)
        {
            errors.Add($"Expected exactly {expectedRoomCount} rooms, received {payload.Rooms?.Count ?? 0}.");
        }
        else
        {
            for (var i = 0; i < payload.Rooms.Count; i++)
            {
                var room = payload.Rooms[i];
                var prefix = $"rooms[{i}]";
                ValidateSafeText(room.Title, $"{prefix}.title", 3, 100, errors);
                ValidateSafeText(room.Focus, $"{prefix}.focus", 5, 300, errors);
                if (!LocalAssetCatalog.IsValidMood(room.Mood))
                    errors.Add($"{prefix}.mood '{room.Mood}' is not allowed.");
                if (!LocalAssetCatalog.IsValidLayout(room.Layout))
                    errors.Add($"{prefix}.layout '{room.Layout}' is not allowed.");
                if (room.Order < 1 || room.Order > 6)
                    errors.Add($"{prefix}.order must be between 1 and 6.");
            }
        }

        return errors.Count == 0
            ? new(true, payload, [])
            : new(false, null, errors);
    }

    public static ValidationResult<MuseumRoomPayload> ValidateRoom(
        string rawJson,
        IReadOnlySet<string>? usedExhibitTitles = null,
        int minExhibitTextLength = 10)
    {
        var errors = new List<string>();
        var cleaned = StripJsonWrapper(rawJson);

        if (string.IsNullOrWhiteSpace(cleaned))
            return new(false, null, ["Empty AI response for room."]);

        MuseumRoomPayload? payload;
        try
        {
            using var doc = JsonDocument.Parse(cleaned);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return new(false, null, ["Room root must be a JSON object."]);

            CheckAllowedProperties(doc.RootElement, ["title", "mood", "layout", "narration", "exhibits"], "room", errors);

            if (doc.RootElement.TryGetProperty("exhibits", out var exhibitsEl) && exhibitsEl.ValueKind == JsonValueKind.Array)
            {
                var idx = 0;
                foreach (var exEl in exhibitsEl.EnumerateArray())
                {
                    if (exEl.ValueKind == JsonValueKind.Object)
                        CheckAllowedProperties(exEl, ["type", "title", "text", "assetId"], $"exhibits[{idx}]", errors);
                    idx++;
                }
            }

            payload = doc.RootElement.Deserialize<MuseumRoomPayload>(JsonOptions);
        }
        catch (JsonException ex)
        {
            return new(false, null, [$"Invalid JSON syntax: {ex.Message}"]);
        }

        if (payload is null)
            return new(false, null, ["Unable to deserialize room."]);

        ValidateSafeText(payload.Title, "title", 3, 100, errors);
        if (payload.Narration is not null)
            ValidateSafeText(payload.Narration, "narration", 0, 600, errors);

        if (!LocalAssetCatalog.IsValidMood(payload.Mood))
            errors.Add($"mood '{payload.Mood}' is not allowed.");
        if (!LocalAssetCatalog.IsValidLayout(payload.Layout))
            errors.Add($"layout '{payload.Layout}' is not allowed.");

        if (payload.Exhibits is null || payload.Exhibits.Count is < 1 or > 4)
        {
            errors.Add($"exhibits must contain between 1 and 4 items (got {payload.Exhibits?.Count ?? 0}).");
        }
        else
        {
            var seenInRoom = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < payload.Exhibits.Count; i++)
            {
                var ex = payload.Exhibits[i];
                var prefix = $"exhibits[{i}]";
                if (!LocalAssetCatalog.IsValidExhibitType(ex.Type))
                    errors.Add($"{prefix}.type '{ex.Type}' is not allowed.");

                ValidateSafeText(ex.Title, $"{prefix}.title", 2, 100, errors);
                ValidateSafeText(ex.Text, $"{prefix}.text", Math.Clamp(minExhibitTextLength, 10, 200), 700, errors);

                if (!string.IsNullOrWhiteSpace(ex.Title))
                {
                    var normalizedTitle = ex.Title.Trim();
                    if (!seenInRoom.Add(normalizedTitle))
                        errors.Add($"{prefix}.title '{normalizedTitle}' is duplicated in this room.");
                    else if (usedExhibitTitles is not null && usedExhibitTitles.Contains(normalizedTitle))
                        errors.Add($"{prefix}.title '{normalizedTitle}' was already used in a previous room; choose a distinct exhibit.");
                }

                if (!LocalAssetCatalog.IsValidAsset(ex.AssetId))
                    errors.Add($"{prefix}.assetId '{ex.AssetId}' is not in the local asset catalog.");

                if (ex.Type is "image" or "floating" && string.IsNullOrWhiteSpace(ex.AssetId))
                    errors.Add($"{prefix}.assetId is required for exhibit type '{ex.Type}'.");
            }
        }

        return errors.Count == 0
            ? new(true, payload, [])
            : new(false, null, errors);
    }

    public static string SanitizeGuideAnswer(string rawAnswer)
    {
        var text = rawAnswer.Trim();
        text = ForbiddenTokenRegex().Replace(text, "[lien retiré]");
        text = CodeFenceRegex().Replace(text, "");
        if (text.Length > 1500)
            text = text[..1500].Trim();
        return text;
    }

    private static string StripJsonWrapper(string raw)
    {
        return raw.Trim();
    }

    private static void CheckAllowedProperties(JsonElement element, string[] allowed, string context, List<string> errors)
    {
        var set = new HashSet<string>(allowed, StringComparer.OrdinalIgnoreCase);
        foreach (var prop in element.EnumerateObject())
        {
            if (!set.Contains(prop.Name))
                errors.Add($"{context}: unexpected property '{prop.Name}'.");
        }
    }

    private static void ValidateSafeText(string? value, string field, int minLen, int maxLen, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (minLen > 0)
                errors.Add($"{field} is required.");
            return;
        }

        var trimmed = value.Trim();
        if (trimmed.Length < minLen)
            errors.Add($"{field} must be at least {minLen} characters.");
        if (trimmed.Length > maxLen)
            errors.Add($"{field} must not exceed {maxLen} characters.");
        if (ForbiddenTokenRegex().IsMatch(trimmed))
            errors.Add($"{field} contains forbidden URL, HTML, or script content.");
        if (CodeFenceRegex().IsMatch(trimmed))
            errors.Add($"{field} must not contain Markdown code blocks.");
    }
}
