using System.Text.RegularExpressions;
using CleanSweep.Core.Models;
using CleanSweep.Core.Safety;

namespace CleanSweep.Core.Discovery;

public sealed record LeftoverQuery(
    string? ExactInstallLocation,
    IReadOnlyList<string> HighConfidenceNames,
    IReadOnlyList<string> MediumConfidenceNames,
    string? PublisherName,
    string? RegistryUninstallKey);

/// <summary>
/// Builds conservative, high-precision matching tokens and evaluates leftover candidates against SafetyGuard.
/// </summary>
public static partial class LeftoverQueryBuilder
{
    [GeneratedRegex(@"\s*(\([^)]*\)|\[[^\]]*\]|v?\d+(\.\d+)+|x64|x86|64-bit|32-bit)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex VersionSuffixRegex();

    [GeneratedRegex(@"[^\p{L}\p{N}\s\.\-_]+")]
    private static partial Regex SpecialCharsRegex();

    public static LeftoverQuery Build(InstalledEntry entry)
    {
        var highNames = new List<string>();
        var mediumNames = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddHigh(string? value)
        {
            var v = value?.Trim();
            if (SafetyGuard.IsMeaningfulToken(v) && seen.Add(v!))
                highNames.Add(v!);
        }

        void AddMedium(string? value)
        {
            var v = value?.Trim();
            if (SafetyGuard.IsMeaningfulToken(v) && seen.Add(v!))
                mediumNames.Add(v!);
        }

        var cleanDisplay = CleanAppName(entry.DisplayName);
        AddHigh(entry.DisplayName.Trim());
        AddHigh(cleanDisplay);

        if (!string.IsNullOrWhiteSpace(entry.InstallLocation))
        {
            var normalizedInstall = SafetyGuard.NormalizeFilePath(entry.InstallLocation);
            var folderName = Path.GetFileName(normalizedInstall);
            AddHigh(folderName);
        }

        // Compact forms without spaces (often used in AppData/My Games, e.g. "Cyberpunk 2077" -> "Cyberpunk2077")
        if (!string.IsNullOrWhiteSpace(cleanDisplay) && cleanDisplay.Contains(' '))
        {
            AddMedium(cleanDisplay.Replace(" ", string.Empty));
        }

        // Publisher is only scanned as a container or medium-confidence signal if meaningful and not generic
        var cleanPublisher = CleanPublisherName(entry.Publisher);
        if (!SafetyGuard.IsMeaningfulToken(cleanPublisher))
            cleanPublisher = null;

        return new LeftoverQuery(
            ExactInstallLocation: SafetyGuard.IsSafeFileSystemTarget(entry.InstallLocation)
                ? SafetyGuard.NormalizeFilePath(entry.InstallLocation)
                : null,
            HighConfidenceNames: highNames,
            MediumConfidenceNames: mediumNames,
            PublisherName: cleanPublisher,
            RegistryUninstallKey: SafetyGuard.IsSafeRegistryTarget(entry.RegistryKeyPath)
                ? entry.RegistryKeyPath
                : null);
    }

    public static LeftoverConfidence? EvaluateFolderName(string folderName, LeftoverQuery query)
    {
        if (!SafetyGuard.IsMeaningfulToken(folderName))
            return null;

        foreach (var high in query.HighConfidenceNames)
        {
            if (string.Equals(folderName, high, StringComparison.OrdinalIgnoreCase))
                return LeftoverConfidence.High;
        }

        foreach (var med in query.MediumConfidenceNames)
        {
            if (string.Equals(folderName, med, StringComparison.OrdinalIgnoreCase))
                return LeftoverConfidence.Medium;
        }

        // Prefix match only for sufficiently long specific app names (>= 6 chars)
        foreach (var high in query.HighConfidenceNames)
        {
            if (high.Length >= 6 &&
                (folderName.StartsWith(high + " ", StringComparison.OrdinalIgnoreCase) ||
                 folderName.StartsWith(high + "_", StringComparison.OrdinalIgnoreCase) ||
                 folderName.StartsWith(high + "-", StringComparison.OrdinalIgnoreCase)))
            {
                return LeftoverConfidence.Medium;
            }
        }

        return null;
    }

    public static string CleanAppName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            return string.Empty;

        var result = displayName.Trim();
        for (var i = 0; i < 3; i++)
        {
            var next = VersionSuffixRegex().Replace(result, string.Empty).Trim();
            if (next == result)
                break;
            result = next;
        }

        result = SpecialCharsRegex().Replace(result, " ").Trim();
        return Regex.Replace(result, @"\s{2,}", " ");
    }

    public static string CleanPublisherName(string? publisher)
    {
        if (string.IsNullOrWhiteSpace(publisher))
            return string.Empty;

        var cleaned = publisher.Trim();
        cleaned = Regex.Replace(cleaned, @",?\s*\b(Inc\.?|LLC|Ltd\.?|Corp\.?|Corporation|GmbH|Co\.?|S\.A\.|AB|Oy)\b\.?$", string.Empty, RegexOptions.IgnoreCase).Trim();
        return cleaned;
    }
}
