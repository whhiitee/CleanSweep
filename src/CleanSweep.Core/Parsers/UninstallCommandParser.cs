using System.Text.RegularExpressions;
using CleanSweep.Core.Models;

namespace CleanSweep.Core.Parsers;

public readonly record struct ParsedCommand(
    string FileName,
    string Arguments,
    InstallerKind Kind);

/// <summary>
/// Parses Windows UninstallString / QuietUninstallString values and prepares optional silent arguments.
/// </summary>
public static partial class UninstallCommandParser
{
    [GeneratedRegex(@"\{[0-9A-Fa-f\-]{36}\}")]
    private static partial Regex GuidRegex();

    [GeneratedRegex(@"^unins\d{3}\.exe$", RegexOptions.IgnoreCase)]
    private static partial Regex InnoExeRegex();

    public static ParsedCommand Parse(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
            return new ParsedCommand(string.Empty, string.Empty, InstallerKind.Unknown);

        var trimmed = commandLine.Trim();

        if (trimmed.StartsWith("steam://", StringComparison.OrdinalIgnoreCase))
            return new ParsedCommand(trimmed, string.Empty, InstallerKind.SteamProtocol);

        if (trimmed.StartsWith("com.epicgames.launcher://", StringComparison.OrdinalIgnoreCase))
            return new ParsedCommand(trimmed, string.Empty, InstallerKind.EpicProtocol);

        string exe;
        string args;

        if (trimmed.StartsWith('"'))
        {
            var closingQuote = trimmed.IndexOf('"', 1);
            if (closingQuote > 1)
            {
                exe = trimmed[1..closingQuote].Trim();
                args = trimmed[(closingQuote + 1)..].Trim();
            }
            else
            {
                exe = trimmed.Trim('"');
                args = string.Empty;
            }
        }
        else
        {
            // Handle unquoted paths containing spaces by locating common executable extensions
            var exeMatchIndex = FindExecutableBoundary(trimmed);
            if (exeMatchIndex > 0)
            {
                exe = trimmed[..exeMatchIndex].Trim();
                args = trimmed[exeMatchIndex..].Trim();
            }
            else
            {
                var firstSpace = trimmed.IndexOf(' ');
                if (firstSpace > 0)
                {
                    exe = trimmed[..firstSpace].Trim();
                    args = trimmed[(firstSpace + 1)..].Trim();
                }
                else
                {
                    exe = trimmed;
                    args = string.Empty;
                }
            }
        }

        var kind = DetectKind(exe, args);
        return new ParsedCommand(exe, args, kind);
    }

    public static ParsedCommand BuildExecutionCommand(InstalledEntry entry, bool preferSilent)
    {
        if (preferSilent && !string.IsNullOrWhiteSpace(entry.QuietUninstallString))
        {
            var quiet = Parse(entry.QuietUninstallString);
            if (!string.IsNullOrWhiteSpace(quiet.FileName))
                return NormalizeMsiCommand(quiet, preferSilent: true);
        }

        var standard = Parse(entry.UninstallString);
        return NormalizeMsiCommand(standard, preferSilent);
    }

    private static ParsedCommand NormalizeMsiCommand(ParsedCommand cmd, bool preferSilent)
    {
        if (cmd.Kind == InstallerKind.Msi)
        {
            var guidMatch = GuidRegex().Match(cmd.Arguments);
            if (guidMatch.Success)
            {
                var guid = guidMatch.Value;
                var msiArgs = preferSilent
                    ? $"/X{guid} /qn /norestart"
                    : $"/X{guid}";
                return new ParsedCommand("msiexec.exe", msiArgs, InstallerKind.Msi);
            }

            // Convert /I to /X if present
            var updatedArgs = Regex.Replace(cmd.Arguments, @"(?i)(^|\s)/I(?=\{|\s)", "$1/X");
            if (preferSilent && !updatedArgs.Contains("/q", StringComparison.OrdinalIgnoreCase))
                updatedArgs = $"{updatedArgs} /qn /norestart".Trim();
            return cmd with { FileName = "msiexec.exe", Arguments = updatedArgs };
        }

        if (!preferSilent)
            return cmd;

        if (cmd.Kind == InstallerKind.InnoSetup && !cmd.Arguments.Contains("SILENT", StringComparison.OrdinalIgnoreCase))
        {
            var nextArgs = string.IsNullOrWhiteSpace(cmd.Arguments)
                ? "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART"
                : $"{cmd.Arguments} /VERYSILENT /SUPPRESSMSGBOXES /NORESTART";
            return cmd with { Arguments = nextArgs };
        }

        if (cmd.Kind == InstallerKind.Squirrel && !cmd.Arguments.Contains(" -s", StringComparison.OrdinalIgnoreCase))
        {
            var nextArgs = cmd.Arguments.Contains("--uninstall", StringComparison.OrdinalIgnoreCase)
                ? $"{cmd.Arguments} -s".Trim()
                : "--uninstall -s";
            return cmd with { Arguments = nextArgs };
        }

        return cmd;
    }

    private static InstallerKind DetectKind(string exe, string args)
    {
        var file = Path.GetFileName(exe);
        if (file.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase) ||
            file.Equals("msiexec", StringComparison.OrdinalIgnoreCase))
        {
            return InstallerKind.Msi;
        }

        if (InnoExeRegex().IsMatch(file))
        {
            return InstallerKind.InnoSetup;
        }

        if (file.Equals("Update.exe", StringComparison.OrdinalIgnoreCase) &&
            args.Contains("--uninstall", StringComparison.OrdinalIgnoreCase))
        {
            return InstallerKind.Squirrel;
        }

        if (args.Contains("/S", StringComparison.Ordinal) && !args.Contains("/SILENT", StringComparison.OrdinalIgnoreCase))
            return InstallerKind.Nsis;

        if (file.Contains("InstallShield", StringComparison.OrdinalIgnoreCase) ||
            args.Contains("-uninst", StringComparison.OrdinalIgnoreCase))
        {
            return InstallerKind.InstallShield;
        }

        return InstallerKind.Unknown;
    }

    private static int FindExecutableBoundary(string input)
    {
        string[] exts = [".exe", ".bat", ".cmd", ".msi"];
        foreach (var ext in exts)
        {
            var idx = input.IndexOf(ext, StringComparison.OrdinalIgnoreCase);
            while (idx > 0)
            {
                var after = idx + ext.Length;
                if (after == input.Length || char.IsWhiteSpace(input[after]))
                    return after;
                idx = input.IndexOf(ext, after, StringComparison.OrdinalIgnoreCase);
            }
        }
        return -1;
    }
}
