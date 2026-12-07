using System.Text.Json;
using System.Text.RegularExpressions;
using CleanSweep.Core.Models;

namespace CleanSweep.Core.Parsers;

/// <summary>
/// Parses Steam VDF/ACF manifests and Epic Games .item manifests without external dependencies.
/// </summary>
public static partial class GameManifestParser
{
    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex VdfPathRegex();

    [GeneratedRegex("\"([^\"]+)\"\\s+\"([^\"]*)\"")]
    private static partial Regex AcfKeyValueRegex();

    public static IReadOnlyList<string> ParseSteamLibraryFolders(string vdfContent)
    {
        if (string.IsNullOrWhiteSpace(vdfContent))
            return [];

        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in VdfPathRegex().Matches(vdfContent))
        {
            var raw = match.Groups[1].Value.Replace(@"\\", @"\").Trim();
            if (!string.IsNullOrWhiteSpace(raw) && seen.Add(raw))
                paths.Add(raw);
        }

        return paths;
    }

    public static InstalledEntry? ParseSteamAppManifest(string acfContent, string libraryRoot)
    {
        if (string.IsNullOrWhiteSpace(acfContent) || string.IsNullOrWhiteSpace(libraryRoot))
            return null;

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in AcfKeyValueRegex().Matches(acfContent))
        {
            var key = m.Groups[1].Value;
            var val = m.Groups[2].Value;
            fields.TryAdd(key, val);
        }

        if (!fields.TryGetValue("appid", out var appId) || string.IsNullOrWhiteSpace(appId))
            return null;

        if (!fields.TryGetValue("name", out var name) || string.IsNullOrWhiteSpace(name))
            return null;

        // Skip Steamworks Common Redistributables (ID 228980) unless explicitly needed
        if (appId == "228980")
            return null;

        fields.TryGetValue("installdir", out var installDir);
        long.TryParse(fields.GetValueOrDefault("SizeOnDisk"), out var sizeBytes);

        var installDate = string.Empty;
        if (long.TryParse(fields.GetValueOrDefault("LastUpdated"), out var unixSeconds) && unixSeconds > 0)
        {
            installDate = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).LocalDateTime.ToString("yyyy-MM-dd");
        }

        var fullInstallLocation = !string.IsNullOrWhiteSpace(installDir)
            ? Path.Combine(libraryRoot, "steamapps", "common", installDir.Replace('/', '\\'))
            : string.Empty;

        return new InstalledEntry
        {
            Id = $"steam:{appId}",
            DisplayName = name.Trim(),
            Publisher = "Steam",
            InstallDate = installDate,
            EstimatedSizeBytes = sizeBytes,
            InstallLocation = fullInstallLocation,
            UninstallString = $"steam://uninstall/{appId}",
            AppId = appId,
            Source = AppSource.Steam,
            Category = AppCategory.Game
        };
    }

    public static InstalledEntry? ParseEpicManifest(string jsonContent, string manifestFilePath)
    {
        if (string.IsNullOrWhiteSpace(jsonContent))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(jsonContent);
            var root = doc.RootElement;

            var displayName = GetJsonString(root, "DisplayName");
            var appName = GetJsonString(root, "AppName");
            var mainGameAppName = GetJsonString(root, "MainGameAppName");
            var installLocation = GetJsonString(root, "InstallLocation").Replace('/', '\\');
            var launchExecutable = GetJsonString(root, "LaunchExecutable");

            if (string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(appName))
                return null;

            // Skip DLC-only manifests that belong to another main game entry
            if (!string.IsNullOrWhiteSpace(mainGameAppName) &&
                !string.Equals(appName, mainGameAppName, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            long sizeBytes = 0;
            if (root.TryGetProperty("InstallSize", out var sizeProp) && sizeProp.TryGetInt64(out var parsedSize))
                sizeBytes = parsedSize;

            var iconPath = !string.IsNullOrWhiteSpace(installLocation) && !string.IsNullOrWhiteSpace(launchExecutable)
                ? Path.Combine(installLocation, launchExecutable.Replace('/', '\\'))
                : string.Empty;

            return new InstalledEntry
            {
                Id = $"epic:{appName}",
                DisplayName = displayName.Trim(),
                Publisher = "Epic Games",
                Version = GetJsonString(root, "AppVersionString"),
                EstimatedSizeBytes = sizeBytes,
                InstallLocation = installLocation,
                UninstallString = manifestFilePath,
                DisplayIconPath = iconPath,
                AppId = appName,
                Source = AppSource.EpicGames,
                Category = AppCategory.Game
            };
        }
        catch
        {
            return null;
        }
    }

    private static string GetJsonString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString() ?? string.Empty
            : string.Empty;
}
