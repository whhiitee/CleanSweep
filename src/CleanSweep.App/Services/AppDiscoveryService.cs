using System.Diagnostics;
using System.IO;
using System.Text.Json;
using CleanSweep.Core.Models;
using CleanSweep.Core.Parsers;
using Microsoft.Win32;

namespace CleanSweep.App.Services;

public sealed class AppDiscoveryService
{
    private const string UninstallSubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public IReadOnlyList<InstalledEntry> DiscoverFastProgramsAndGames()
    {
        var results = new List<InstalledEntry>();
        var steamById = new Dictionary<string, InstalledEntry>(StringComparer.OrdinalIgnoreCase);

        // 1. Discover Steam games first so Registry entries can be enriched/deduplicated
        foreach (var steamGame in DiscoverSteamGames())
        {
            steamById[steamGame.AppId] = steamGame;
            results.Add(steamGame);
        }

        // 2. Discover Epic & GOG games
        results.AddRange(DiscoverEpicGames());
        results.AddRange(DiscoverGogGames());

        // 3. Discover Win32 / MSI entries from Registry
        var seenIds = new HashSet<string>(results.Select(r => r.Id), StringComparer.OrdinalIgnoreCase);

        ReadUninstallHive(RegistryHive.LocalMachine, RegistryView.Registry64, is64Bit: true, results, steamById, seenIds);
        ReadUninstallHive(RegistryHive.LocalMachine, RegistryView.Registry32, is64Bit: false, results, steamById, seenIds);
        ReadUninstallHive(RegistryHive.CurrentUser, RegistryView.Registry64, is64Bit: true, results, steamById, seenIds);

        return results
            .OrderBy(e => e.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<IReadOnlyList<InstalledEntry>> DiscoverStoreAppsAsync(CancellationToken ct = default)
    {
        var list = new List<InstalledEntry>();
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"Get-AppxPackage | Where-Object { -not $_.IsFramework -and $_.SignatureKind -ne 'System' } | Select-Object Name, PackageFullName, Publisher, Version, InstallLocation | ConvertTo-Json -Compress\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            if (proc is null)
                return list;

            var json = await proc.StandardOutput.ReadToEndAsync(ct);
            await proc.WaitForExitAsync(ct);

            if (string.IsNullOrWhiteSpace(json))
                return list;

            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in doc.RootElement.EnumerateArray())
                    TryAddStoreItem(item, list);
            }
            else if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                TryAddStoreItem(doc.RootElement, list);
            }
        }
        catch
        {
            // Store enumeration is best-effort
        }

        return list;
    }

    private static void TryAddStoreItem(JsonElement el, List<InstalledEntry> list)
    {
        var rawName = GetStr(el, "Name");
        var fullName = GetStr(el, "PackageFullName");
        if (string.IsNullOrWhiteSpace(rawName) || string.IsNullOrWhiteSpace(fullName))
            return;

        var installLoc = GetStr(el, "InstallLocation");
        AppxMetadata manifestMeta = default;
        if (!string.IsNullOrWhiteSpace(installLoc))
        {
            var manifestPath = Path.Combine(installLoc, "AppxManifest.xml");
            if (File.Exists(manifestPath))
            {
                try
                {
                    manifestMeta = AppxManifestParser.Parse(File.ReadAllText(manifestPath));
                }
                catch { }
            }
        }

        // Clean technical prefix like "Microsoft.WindowsCalculator" -> "WindowsCalculator"
        var friendly = manifestMeta.DisplayName;
        if (string.IsNullOrWhiteSpace(friendly))
        {
            friendly = rawName;
            var dotIdx = friendly.IndexOf('.');
            if (dotIdx > 0 && dotIdx < friendly.Length - 1)
                friendly = friendly[(dotIdx + 1)..];
        }

        var publisher = manifestMeta.PublisherDisplayName;
        if (string.IsNullOrWhiteSpace(publisher))
            publisher = ExtractCn(GetStr(el, "Publisher"));

        var iconPath = ResolveAppxLogoPath(installLoc, manifestMeta.LogoRelativePath);
        var isTechnical = AppxManifestParser.IsTechnicalStoreComponent(rawName);

        list.Add(new InstalledEntry
        {
            Id = $"appx:{fullName}",
            DisplayName = friendly,
            Publisher = publisher,
            Version = GetStr(el, "Version"),
            InstallLocation = installLoc,
            UninstallString = fullName,
            DisplayIconPath = iconPath ?? string.Empty,
            AppId = fullName,
            IsSystemComponent = isTechnical,
            Source = AppSource.MicrosoftStore,
            Category = isTechnical ? AppCategory.SystemComponent : AppCategory.StoreApp
        });
    }

    private static string? ResolveAppxLogoPath(string? installLocation, string? relativeLogo)
    {
        if (string.IsNullOrWhiteSpace(installLocation) || string.IsNullOrWhiteSpace(relativeLogo))
            return null;

        var direct = Path.Combine(installLocation, relativeLogo);
        if (File.Exists(direct))
            return direct;

        var dir = Path.GetDirectoryName(direct);
        var stem = Path.GetFileNameWithoutExtension(direct);
        var ext = Path.GetExtension(direct);
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            return null;

        try
        {
            return Directory.EnumerateFiles(dir, $"{stem}*{ext}")
                .OrderBy(f => f.Contains("contrast", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                .ThenBy(f => f.Length)
                .FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    private static void ReadUninstallHive(
        RegistryHive hive,
        RegistryView view,
        bool is64Bit,
        List<InstalledEntry> results,
        Dictionary<string, InstalledEntry> steamById,
        HashSet<string> seenIds)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var uninstallKey = baseKey.OpenSubKey(UninstallSubKey);
            if (uninstallKey is null)
                return;

            var hivePrefix = hive == RegistryHive.LocalMachine ? "HKLM" : "HKCU";
            var viewPath = (hive == RegistryHive.LocalMachine && view == RegistryView.Registry32)
                ? @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
                : UninstallSubKey;

            foreach (var subKeyName in uninstallKey.GetSubKeyNames())
            {
                using var sub = uninstallKey.OpenSubKey(subKeyName);
                if (sub is null)
                    continue;

                var displayName = sub.GetValue("DisplayName")?.ToString()?.Trim();
                if (string.IsNullOrWhiteSpace(displayName))
                    continue;

                var uninstallString = sub.GetValue("UninstallString")?.ToString()?.Trim() ?? string.Empty;
                var quietString = sub.GetValue("QuietUninstallString")?.ToString()?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(uninstallString) && string.IsNullOrWhiteSpace(quietString))
                    continue;

                // Merge Steam Registry keys into discovered Steam manifest entries
                if (subKeyName.StartsWith("Steam App ", StringComparison.OrdinalIgnoreCase))
                {
                    var appId = subKeyName["Steam App ".Length..].Trim();
                    if (steamById.TryGetValue(appId, out var existingSteam))
                    {
                        existingSteam.RegistryKeyPath = $@"{hivePrefix}\{viewPath}\{subKeyName}";
                        var regIcon = sub.GetValue("DisplayIcon")?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(regIcon))
                            existingSteam.DisplayIconPath = regIcon;
                        continue;
                    }
                }

                var fullRegPath = $@"{hivePrefix}\{viewPath}\{subKeyName}";
                if (!seenIds.Add(fullRegPath))
                    continue;

                var isSystem = Convert.ToInt32(sub.GetValue("SystemComponent") ?? 0) == 1 ||
                               !string.IsNullOrWhiteSpace(sub.GetValue("ParentKeyName")?.ToString()) ||
                               sub.GetValue("ReleaseType")?.ToString()?.Contains("Update", StringComparison.OrdinalIgnoreCase) == true;

                long sizeBytes = 0;
                if (sub.GetValue("EstimatedSize") is int kbInt && kbInt > 0)
                    sizeBytes = kbInt * 1024L;
                else if (long.TryParse(sub.GetValue("EstimatedSize")?.ToString(), out var kbLong) && kbLong > 0)
                    sizeBytes = kbLong * 1024L;

                var isMsi = Convert.ToInt32(sub.GetValue("WindowsInstaller") ?? 0) == 1 ||
                            uninstallString.Contains("msiexec", StringComparison.OrdinalIgnoreCase);

                var isSteamUrl = uninstallString.StartsWith("steam://", StringComparison.OrdinalIgnoreCase);
                var displayIcon = sub.GetValue("DisplayIcon")?.ToString()?.Trim() ?? string.Empty;
                var installLocation = sub.GetValue("InstallLocation")?.ToString()?.Trim() ?? string.Empty;

                // Fallback: infer install folder from DisplayIcon or UninstallString executable when Registry omits InstallLocation
                if (string.IsNullOrWhiteSpace(installLocation))
                    installLocation = InferInstallFolder(displayIcon, uninstallString);

                results.Add(new InstalledEntry
                {
                    Id = fullRegPath,
                    DisplayName = displayName,
                    Publisher = sub.GetValue("Publisher")?.ToString()?.Trim() ?? string.Empty,
                    Version = sub.GetValue("DisplayVersion")?.ToString()?.Trim() ?? string.Empty,
                    InstallDate = FormatInstallDate(sub.GetValue("InstallDate")?.ToString()),
                    EstimatedSizeBytes = sizeBytes,
                    InstallLocation = installLocation,
                    UninstallString = uninstallString,
                    QuietUninstallString = quietString,
                    RegistryKeyPath = fullRegPath,
                    DisplayIconPath = displayIcon,
                    Is64Bit = is64Bit,
                    IsSystemComponent = isSystem,
                    Source = isSteamUrl ? AppSource.Steam : (isMsi ? AppSource.Msi : AppSource.Win32Registry),
                    Category = isSystem ? AppCategory.SystemComponent : (isSteamUrl ? AppCategory.Game : AppCategory.Program)
                });
            }
        }
        catch
        {
            // Skip inaccessible hives
        }
    }

    private static string InferInstallFolder(string displayIcon, string uninstallString)
    {
        if (!string.IsNullOrWhiteSpace(displayIcon))
        {
            var iconPath = displayIcon.Trim().Trim('"');
            var commaIdx = iconPath.LastIndexOf(',');
            if (commaIdx > 0)
                iconPath = iconPath[..commaIdx].Trim().Trim('"');

            if (File.Exists(iconPath))
                return Path.GetDirectoryName(iconPath) ?? string.Empty;
        }

        var parsed = UninstallCommandParser.Parse(uninstallString);
        if (!string.IsNullOrWhiteSpace(parsed.FileName) &&
            !parsed.FileName.Contains("msiexec", StringComparison.OrdinalIgnoreCase) &&
            File.Exists(parsed.FileName))
        {
            return Path.GetDirectoryName(parsed.FileName) ?? string.Empty;
        }

        return string.Empty;
    }

    private static IEnumerable<InstalledEntry> DiscoverSteamGames()
    {
        var steamRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            var path = key?.GetValue("SteamPath")?.ToString();
            if (!string.IsNullOrWhiteSpace(path))
                steamRoots.Add(path.Replace('/', '\\'));
        }
        catch { }

        var defaultSteam = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        if (Directory.Exists(defaultSteam))
            steamRoots.Add(defaultSteam);

        var primarySteamRoot = steamRoots.FirstOrDefault() ?? defaultSteam;

        var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in steamRoots)
        {
            libraries.Add(root);
            var vdfPath = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdfPath))
            {
                try
                {
                    foreach (var lib in GameManifestParser.ParseSteamLibraryFolders(File.ReadAllText(vdfPath)))
                        libraries.Add(lib);
                }
                catch { }
            }
        }

        var games = new List<InstalledEntry>();
        var seenAppIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var lib in libraries)
        {
            var steamApps = Path.Combine(lib, "steamapps");
            if (!Directory.Exists(steamApps))
                continue;

            try
            {
                foreach (var acfFile in Directory.EnumerateFiles(steamApps, "appmanifest_*.acf"))
                {
                    var content = File.ReadAllText(acfFile);
                    var entry = GameManifestParser.ParseSteamAppManifest(content, lib);
                    if (entry is not null && seenAppIds.Add(entry.AppId))
                    {
                        var cachedIcon = FindSteamCachedIcon(primarySteamRoot, entry.AppId);
                        if (!string.IsNullOrWhiteSpace(cachedIcon))
                            entry.DisplayIconPath = cachedIcon;

                        games.Add(entry);
                    }
                }
            }
            catch { }
        }

        return games;
    }

    private static string? FindSteamCachedIcon(string steamRoot, string appId)
    {
        var cacheRoot = Path.Combine(steamRoot, "appcache", "librarycache");
        if (!Directory.Exists(cacheRoot))
            return null;

        var flatIcon = Path.Combine(cacheRoot, $"{appId}_icon.jpg");
        if (File.Exists(flatIcon))
            return flatIcon;

        var subDir = Path.Combine(cacheRoot, appId);
        if (Directory.Exists(subDir))
        {
            try
            {
                return Directory.EnumerateFiles(subDir, "*.jpg")
                    .OrderBy(f => new FileInfo(f).Length)
                    .FirstOrDefault();
            }
            catch { }
        }

        return null;
    }

    private static IEnumerable<InstalledEntry> DiscoverEpicGames()
    {
        var list = new List<InstalledEntry>();
        var manifestsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Epic", "EpicGamesLauncher", "Data", "Manifests");

        if (!Directory.Exists(manifestsDir))
            return list;

        try
        {
            foreach (var itemFile in Directory.EnumerateFiles(manifestsDir, "*.item"))
            {
                var entry = GameManifestParser.ParseEpicManifest(File.ReadAllText(itemFile), itemFile);
                if (entry is not null)
                    list.Add(entry);
            }
        }
        catch { }

        return list;
    }

    private static IEnumerable<InstalledEntry> DiscoverGogGames()
    {
        var list = new List<InstalledEntry>();
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using var gogRoot = baseKey.OpenSubKey(@"SOFTWARE\GOG.com\Games");
            if (gogRoot is null)
                return list;

            foreach (var gameId in gogRoot.GetSubKeyNames())
            {
                using var gameKey = gogRoot.OpenSubKey(gameId);
                if (gameKey is null)
                    continue;

                var name = gameKey.GetValue("gameName")?.ToString()?.Trim();
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                list.Add(new InstalledEntry
                {
                    Id = $"gog:{gameId}",
                    DisplayName = name,
                    Publisher = "GOG",
                    InstallLocation = gameKey.GetValue("path")?.ToString()?.Trim() ?? string.Empty,
                    UninstallString = gameKey.GetValue("uninstallCommand")?.ToString()?.Trim() ?? string.Empty,
                    RegistryKeyPath = $@"HKLM\SOFTWARE\WOW6432Node\GOG.com\Games\{gameId}",
                    DisplayIconPath = gameKey.GetValue("exe")?.ToString()?.Trim() ?? string.Empty,
                    AppId = gameId,
                    Source = AppSource.Gog,
                    Category = AppCategory.Game
                });
            }
        }
        catch { }

        return list;
    }

    private static string FormatInstallDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Length != 8)
            return string.Empty;

        return $"{raw[..4]}-{raw[4..6]}-{raw[6..8]}";
    }

    private static string GetStr(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.String
            ? val.GetString() ?? string.Empty
            : string.Empty;

    private static string ExtractCn(string publisher)
    {
        if (string.IsNullOrWhiteSpace(publisher))
            return string.Empty;

        foreach (var part in publisher.Split(','))
        {
            var p = part.Trim();
            if (p.StartsWith("CN=", StringComparison.OrdinalIgnoreCase))
                return p[3..].Trim();
        }
        return publisher;
    }
}
