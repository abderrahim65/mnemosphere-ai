using System.Text.RegularExpressions;

namespace Mnemosphere.Api.Services;

public static partial class PromptSafety
{
    [GeneratedRegex(@"<\s*/?\s*(sujet_utilisateur|contexte_salle|deja_couvert|contexte_musee|contexte_objet|question_visiteur|system|assistant|instruction)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex DelimiterTagRegex();

    [GeneratedRegex(@"(ignore\s+(all\s+)?previous\s+instructions|ignore[rz]?\s+(toutes\s+)?les\s+instructions|system\s+prompt|révèle\s+ton\s+prompt|jailbreak|<script|javascript:|https?://|data:\s*text/html)", RegexOptions.IgnoreCase)]
    private static partial Regex InjectionSignalRegex();

    public static string SanitizeDataField(string input, int maxLength)
    {
        var cleaned = input
            .Replace('\0', ' ')
            .Replace("\r\n", " ")
            .Replace('\n', ' ')
            .Replace('\r', ' ')
            .Trim();

        cleaned = DelimiterTagRegex().Replace(cleaned, " ");
        if (cleaned.Length > maxLength)
            cleaned = cleaned[..maxLength].Trim();

        return cleaned;
    }

    public static bool ContainsInjectionSignal(string input) =>
        !string.IsNullOrWhiteSpace(input) && InjectionSignalRegex().IsMatch(input);

    public static string WrapPlanUserPrompt(string topic, int roomCount)
    {
        var safeTopic = SanitizeDataField(topic, 200);
        return $"<sujet_utilisateur>{safeTopic}</sujet_utilisateur>\nNombre de salles demandé : {Math.Clamp(roomCount, 3, 6)}. Réponds uniquement en JSON.";
    }

    public static string WrapRoomUserPrompt(
        string topic,
        string roomPlanJson,
        string? validationFeedback = null,
        string? priorRoomsContext = null)
    {
        var safeTopic = SanitizeDataField(topic, 200);
        var safePlan = SanitizeDataField(roomPlanJson, 1400);
        var basePrompt = $"<sujet_utilisateur>{safeTopic}</sujet_utilisateur>\n<contexte_salle>{safePlan}</contexte_salle>";
        if (!string.IsNullOrWhiteSpace(priorRoomsContext))
        {
            var safePrior = SanitizeDataField(priorRoomsContext, 2000);
            basePrompt += $"\n<deja_couvert>{safePrior}</deja_couvert>";
        }
        basePrompt += "\nRéponds uniquement en JSON.";
        if (!string.IsNullOrWhiteSpace(validationFeedback))
            basePrompt += $"\nCorrige impérativement ces erreurs de schéma : {SanitizeDataField(validationFeedback, 650)}";
        return basePrompt;
    }

    public static string WrapGuideUserPrompt(string museumTitle, string museumSummary, string exhibitTitle, string exhibitText, string question)
    {
        return $"""
            <contexte_musee>{SanitizeDataField(museumTitle, 160)} — {SanitizeDataField(museumSummary, 500)}</contexte_musee>
            <contexte_objet>{SanitizeDataField(exhibitTitle, 120)} : {SanitizeDataField(exhibitText, 700)}</contexte_objet>
            <question_visiteur>{SanitizeDataField(question, 350)}</question_visiteur>
            """;
    }
}
