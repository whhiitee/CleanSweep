namespace CleanSweep.Core.Safety;

/// <summary>
/// Prevents CleanSweep from ever flagging or deleting OS-critical directories, shared roots, or system registry hives.
/// </summary>
public static class SafetyGuard
{
    private static readonly HashSet<string> ProtectedFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "windows", "system32", "syswow64", "winsxs", "drivers", "boot", "recovery",
        "program files", "program files (x86)", "programdata", "common files",
        "users", "public", "default", "all users",
        "appdata", "local", "locallow", "roaming",
        "microsoft", "windowsapps", "windows defender", "internet explorer",
        "documents", "my documents", "desktop", "downloads", "pictures", "videos", "music",
        "saved games", "my games", "start menu", "programs", "startup", "temp", "tmp",
        "steam", "steamapps", "common", "epic games", "gog galaxy", "games",
        "intel", "amd", "nvidia", "nvidia corporation", "realtek", "dotnet", "packages"
    };

    private static readonly HashSet<string> ProtectedRegistryLeafNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "software", "microsoft", "windows", "windows nt", "currentversion",
        "uninstall", "run", "runonce", "policies", "classes", "system",
        "services", "controlset001", "currentcontrolset", "wow6432node",
        "valve", "steam", "epicgames", "gog.com"
    };

    private static readonly HashSet<string> GenericTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "app", "apps", "application", "program", "software", "game", "games",
        "client", "launcher", "installer", "setup", "update", "updater", "helper",
        "bin", "data", "files", "common", "shared", "tool", "tools", "pro", "plus",
        "edition", "version", "windows", "win32", "win64", "x64", "x86", "inc", "llc",
        "ltd", "corp", "corporation", "gmbh", "technologies", "studio", "studios"
    };

    public static bool IsSafeFileSystemTarget(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
            return false;

        var normalized = NormalizeFilePath(rawPath);
        if (normalized.Length < 4)
            return false;

        // Block drive roots (C:\, D:\) and UNC roots
        var root = Path.GetPathRoot(normalized);
        if (string.IsNullOrEmpty(root) ||
            string.Equals(normalized.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Never allow deleting inside C:\Windows
        var winDir = NormalizeFilePath(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        if (!string.IsNullOrEmpty(winDir) &&
            (string.Equals(normalized, winDir, StringComparison.OrdinalIgnoreCase) ||
             normalized.StartsWith(winDir + "\\", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        // Check standard special folders directly
        var specialFolders = new[]
        {
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86,
            Environment.SpecialFolder.CommonProgramFiles,
            Environment.SpecialFolder.CommonProgramFilesX86,
            Environment.SpecialFolder.CommonApplicationData,
            Environment.SpecialFolder.ApplicationData,
            Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolder.UserProfile,
            Environment.SpecialFolder.MyDocuments,
            Environment.SpecialFolder.DesktopDirectory,
            Environment.SpecialFolder.StartMenu,
            Environment.SpecialFolder.CommonStartMenu,
            Environment.SpecialFolder.Programs,
            Environment.SpecialFolder.CommonPrograms
        };

        foreach (var sf in specialFolders)
        {
            var p = NormalizeFilePath(Environment.GetFolderPath(sf));
            if (!string.IsNullOrEmpty(p) && string.Equals(normalized, p, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        // Check leaf folder/file name and require depth >= 2 segments below drive root
        var withoutRoot = normalized[root.Length..];
        var segments = withoutRoot.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2)
            return false;

        var leaf = segments[^1];
        if (ProtectedFolderNames.Contains(leaf))
            return false;

        // Specifically block steamapps\common or steamapps\sourcemods roots
        if (segments.Length >= 2 &&
            segments[^2].Equals("steamapps", StringComparison.OrdinalIgnoreCase) &&
            ProtectedFolderNames.Contains(leaf))
        {
            return false;
        }

        return true;
    }

    public static bool IsSafeRegistryTarget(string? rawKeyPath)
    {
        if (string.IsNullOrWhiteSpace(rawKeyPath))
            return false;

        var trimmed = rawKeyPath.Trim().TrimEnd('\\');
        var parts = trimmed.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3)
            return false;

        var hive = parts[0].ToUpperInvariant();
        if (hive is not ("HKCU" or "HKEY_CURRENT_USER" or "HKLM" or "HKEY_LOCAL_MACHINE"))
            return false;

        var leaf = parts[^1];
        if (ProtectedRegistryLeafNames.Contains(leaf))
            return false;

        // Require at least depth 3 under HKLM\SOFTWARE\... or HKCU\Software\...
        if (parts[1].Equals("SOFTWARE", StringComparison.OrdinalIgnoreCase))
        {
            // Block direct children of HKLM\SOFTWARE\Microsoft or HKLM\SOFTWARE\WOW6432Node\Microsoft
            for (var i = 1; i < parts.Length - 1; i++)
            {
                if (parts[i].Equals("Microsoft", StringComparison.OrdinalIgnoreCase) &&
                    !trimmed.Contains(@"\CurrentVersion\Uninstall\", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            if (parts[2].Equals("WOW6432Node", StringComparison.OrdinalIgnoreCase) && parts.Length < 4)
                return false;
        }

        return true;
    }

    public static bool IsMeaningfulToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return false;

        var cleaned = token.Trim();
        if (cleaned.Length < 3)
            return false;

        if (GenericTokens.Contains(cleaned))
            return false;

        return cleaned.Any(char.IsLetterOrDigit);
    }

    public static string NormalizeFilePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        var cleaned = path.Trim().Trim('"').Replace('/', '\\');
        while (cleaned.EndsWith('\\') && cleaned.Length > 3)
            cleaned = cleaned[..^1];
        return cleaned;
    }
}
