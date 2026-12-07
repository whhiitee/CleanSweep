using System.IO;
using CleanSweep.Core.Discovery;
using CleanSweep.Core.Models;
using CleanSweep.Core.Safety;
using Microsoft.Win32;

namespace CleanSweep.App.Services;

public static class LeftoverScannerService
{
    public static Task<IReadOnlyList<LeftoverItem>> ScanAsync(InstalledEntry entry, string lang, CancellationToken ct = default)
    {
        return Task.Run(() => ScanInternal(entry, lang, ct), ct);
    }

    private static IReadOnlyList<LeftoverItem> ScanInternal(InstalledEntry entry, string lang, CancellationToken ct)
    {
        var items = new List<LeftoverItem>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var query = LeftoverQueryBuilder.Build(entry);

        void AddItem(LeftoverKind kind, string path, long size, LeftoverConfidence confidence, string reason)
        {
            if (kind == LeftoverKind.RegistryKey)
            {
                if (!SafetyGuard.IsSafeRegistryTarget(path) || !seenPaths.Add(path))
                    return;
            }
            else
            {
                var norm = SafetyGuard.NormalizeFilePath(path);
                if (!SafetyGuard.IsSafeFileSystemTarget(norm) || !seenPaths.Add(norm))
                    return;
                path = norm;
            }

            items.Add(new LeftoverItem
            {
                Kind = kind,
                Path = path,
                SizeBytes = size,
                Confidence = confidence,
                Reason = reason,
                IsSelected = confidence == LeftoverConfidence.High
            });
        }

        // 1. Exact InstallLocation
        if (!string.IsNullOrWhiteSpace(query.ExactInstallLocation) && Directory.Exists(query.ExactInstallLocation))
        {
            AddItem(
                LeftoverKind.Directory,
                query.ExactInstallLocation,
                ComputeDirectorySize(query.ExactInstallLocation, ct),
                LeftoverConfidence.High,
                lang == "ru" ? "Папка установки" : "Install folder");
        }

        // 2. Epic Games manifest file (.item)
        if (entry.Source == AppSource.EpicGames &&
            entry.UninstallString.EndsWith(".item", StringComparison.OrdinalIgnoreCase) &&
            File.Exists(entry.UninstallString))
        {
            AddItem(
                LeftoverKind.File,
                entry.UninstallString,
                new FileInfo(entry.UninstallString).Length,
                LeftoverConfidence.High,
                lang == "ru" ? "Манифест Epic Games" : "Epic Games manifest");
        }

        // 3. Common Program & Game User Data Folders
        var searchRoots = new (string Path, string Label)[]
        {
            (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Program Files"),
            (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Program Files (x86)"),
            (Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ProgramData"),
            (Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AppData\\Local"),
            (Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow"), "AppData\\LocalLow"),
            (Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppData\\Roaming"),
            (Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games"), "Documents\\My Games"),
            (Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Saved Games"), "Saved Games")
        };

        foreach (var (rootPath, label) in searchRoots)
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
                continue;

            ScanDirectoryLevel(rootPath, label, query, AddItem, ct);

            // Check inside Publisher folder if applicable (e.g. AppData\Local\<Publisher>\<App>)
            if (!string.IsNullOrWhiteSpace(query.PublisherName))
            {
                var pubDir = Path.Combine(rootPath, query.PublisherName);
                if (Directory.Exists(pubDir))
                    ScanDirectoryLevel(pubDir, $"{label}\\{query.PublisherName}", query, AddItem, ct);
            }
        }

        // 4. Desktop & Start Menu Shortcuts (.lnk)
        var shortcutRoots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)
        };

        foreach (var scRoot in shortcutRoots)
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(scRoot) || !Directory.Exists(scRoot))
                continue;

            try
            {
                foreach (var lnk in Directory.EnumerateFiles(scRoot, "*.lnk", SearchOption.AllDirectories))
                {
                    var nameNoExt = Path.GetFileNameWithoutExtension(lnk);
                    var conf = LeftoverQueryBuilder.EvaluateFolderName(nameNoExt, query);
                    if (conf is { } c)
                    {
                        AddItem(LeftoverKind.Shortcut, lnk, new FileInfo(lnk).Length, c,
                            lang == "ru" ? "Ярлык" : "Shortcut");
                    }
                }
            }
            catch { }
        }

        // 5. Registry Uninstall Entry (if still exists) + HKCU/HKLM Software subkeys
        if (!string.IsNullOrWhiteSpace(query.RegistryUninstallKey) && RegistryKeyExists(query.RegistryUninstallKey))
        {
            AddItem(
                LeftoverKind.RegistryKey,
                query.RegistryUninstallKey,
                0,
                LeftoverConfidence.High,
                lang == "ru" ? "Запись о программе в реестре" : "Uninstall registry entry");
        }

        ScanRegistrySoftwareHive(RegistryHive.CurrentUser, RegistryView.Registry64, "HKCU", @"Software", query, AddItem, lang);
        ScanRegistrySoftwareHive(RegistryHive.LocalMachine, RegistryView.Registry64, "HKLM", @"SOFTWARE", query, AddItem, lang);
        ScanRegistrySoftwareHive(RegistryHive.LocalMachine, RegistryView.Registry32, "HKLM", @"SOFTWARE\WOW6432Node", query, AddItem, lang);

        return items
            .OrderBy(i => i.Confidence)
            .ThenByDescending(i => i.SizeBytes)
            .ToList();
    }

    private static void ScanDirectoryLevel(
        string rootPath,
        string label,
        LeftoverQuery query,
        Action<LeftoverKind, string, long, LeftoverConfidence, string> addItem,
        CancellationToken ct)
    {
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(rootPath))
            {
                ct.ThrowIfCancellationRequested();
                var name = Path.GetFileName(dir);
                var conf = LeftoverQueryBuilder.EvaluateFolderName(name, query);
                if (conf is { } c)
                {
                    var size = ComputeDirectorySize(dir, ct);
                    addItem(LeftoverKind.Directory, dir, size, c, label);
                }
            }
        }
        catch { }
    }

    private static void ScanRegistrySoftwareHive(
        RegistryHive hive,
        RegistryView view,
        string hiveName,
        string displayPrefix,
        LeftoverQuery query,
        Action<LeftoverKind, string, long, LeftoverConfidence, string> addItem,
        string lang)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var swKey = baseKey.OpenSubKey("SOFTWARE");
            if (swKey is null)
                return;

            foreach (var subName in swKey.GetSubKeyNames())
            {
                var conf = LeftoverQueryBuilder.EvaluateFolderName(subName, query);
                if (conf is { } c)
                {
                    addItem(LeftoverKind.RegistryKey, $@"{hiveName}\{displayPrefix}\{subName}", 0, c,
                        lang == "ru" ? "Ключ настроек ПО" : "Software registry key");
                }
            }

            if (!string.IsNullOrWhiteSpace(query.PublisherName))
            {
                using var pubKey = swKey.OpenSubKey(query.PublisherName);
                if (pubKey is not null)
                {
                    foreach (var subName in pubKey.GetSubKeyNames())
                    {
                        var conf = LeftoverQueryBuilder.EvaluateFolderName(subName, query);
                        if (conf is { } c)
                        {
                            addItem(LeftoverKind.RegistryKey, $@"{hiveName}\{displayPrefix}\{query.PublisherName}\{subName}", 0, c,
                                lang == "ru" ? "Ключ ПО у издателя" : "Publisher software key");
                        }
                    }
                }
            }
        }
        catch { }
    }

    private static bool RegistryKeyExists(string fullPath)
    {
        try
        {
            var (hive, view, subPath) = ParseRegistryPath(fullPath);
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var sub = baseKey.OpenSubKey(subPath);
            return sub is not null;
        }
        catch
        {
            return false;
        }
    }

    public static (RegistryHive Hive, RegistryView View, string SubPath) ParseRegistryPath(string fullPath)
    {
        var idx = fullPath.IndexOf('\\');
        var hiveStr = fullPath[..idx].ToUpperInvariant();
        var subPath = fullPath[(idx + 1)..];

        var hive = hiveStr is "HKLM" or "HKEY_LOCAL_MACHINE"
            ? RegistryHive.LocalMachine
            : RegistryHive.CurrentUser;

        var view = RegistryView.Registry64;
        if (hive == RegistryHive.LocalMachine &&
            subPath.StartsWith(@"SOFTWARE\WOW6432Node\", StringComparison.OrdinalIgnoreCase))
        {
            view = RegistryView.Registry32;
            subPath = "SOFTWARE\\" + subPath[@"SOFTWARE\WOW6432Node\".Length..];
        }

        return (hive, view, subPath);
    }

    private static long ComputeDirectorySize(string dirPath, CancellationToken ct)
    {
        long total = 0;
        var stack = new Stack<string>();
        stack.Push(dirPath);

        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var current = stack.Pop();
            try
            {
                var attr = File.GetAttributes(current);
                if (attr.HasFlag(FileAttributes.ReparsePoint))
                    continue;

                foreach (var file in Directory.EnumerateFiles(current))
                {
                    try { total += new FileInfo(file).Length; } catch { }
                }

                foreach (var sub in Directory.EnumerateDirectories(current))
                    stack.Push(sub);
            }
            catch { }
        }

        return total;
    }
}
