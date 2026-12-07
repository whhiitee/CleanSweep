using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using CleanSweep.Core.Models;
using CleanSweep.Core.Parsers;

namespace CleanSweep.App.Services;

public enum UninstallOutcome
{
    Succeeded = 0,
    LaunchedExternalClient = 1,
    MissingOrFailed = 2,
    ElevationRequired = 3
}

public static class UninstallRunnerService
{
    public static async Task<UninstallOutcome> RunAsync(InstalledEntry entry, bool preferSilent, CancellationToken ct = default)
    {
        if (entry.Source == AppSource.MicrosoftStore)
        {
            return await RunPowerShellAppxRemoveAsync(entry.AppId, ct);
        }

        if (entry.Source == AppSource.Steam && entry.UninstallString.StartsWith("steam://", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = entry.UninstallString,
                    UseShellExecute = true
                });
                return UninstallOutcome.LaunchedExternalClient;
            }
            catch
            {
                return UninstallOutcome.MissingOrFailed;
            }
        }

        // Epic manifests store the .item file path in UninstallString
        if (entry.Source == AppSource.EpicGames &&
            entry.UninstallString.EndsWith(".item", StringComparison.OrdinalIgnoreCase))
        {
            return UninstallOutcome.MissingOrFailed;
        }

        var cmd = UninstallCommandParser.BuildExecutionCommand(entry, preferSilent);
        if (string.IsNullOrWhiteSpace(cmd.FileName))
            return UninstallOutcome.MissingOrFailed;

        var isMsiExec = cmd.FileName.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase) ||
                        cmd.FileName.Equals("msiexec", StringComparison.OrdinalIgnoreCase);

        if (!isMsiExec && !File.Exists(cmd.FileName))
            return UninstallOutcome.MissingOrFailed;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = cmd.FileName,
                Arguments = cmd.Arguments,
                UseShellExecute = true
            };

            using var process = Process.Start(psi);
            if (process is null)
                return UninstallOutcome.MissingOrFailed;

            await process.WaitForExitAsync(ct);

            // Standard MSI/Windows exit codes: 0 = success, 3010 = reboot required, 1605 = already uninstalled
            if (process.ExitCode is 0 or 3010 or 1605)
                return UninstallOutcome.Succeeded;

            return UninstallOutcome.MissingOrFailed;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 740)
        {
            return UninstallOutcome.ElevationRequired;
        }
        catch
        {
            return UninstallOutcome.MissingOrFailed;
        }
    }

    private static async Task<UninstallOutcome> RunPowerShellAppxRemoveAsync(string packageFullName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(packageFullName))
            return UninstallOutcome.MissingOrFailed;

        try
        {
            var escaped = packageFullName.Replace("'", "''");
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"Remove-AppxPackage -Package '{escaped}'\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };

            using var proc = Process.Start(psi);
            if (proc is null)
                return UninstallOutcome.MissingOrFailed;

            await proc.WaitForExitAsync(ct);
            return proc.ExitCode == 0 ? UninstallOutcome.Succeeded : UninstallOutcome.MissingOrFailed;
        }
        catch
        {
            return UninstallOutcome.MissingOrFailed;
        }
    }
}
