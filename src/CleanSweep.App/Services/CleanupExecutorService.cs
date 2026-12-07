using System.Diagnostics;
using System.IO;
using CleanSweep.Core.Models;
using CleanSweep.Core.Safety;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace CleanSweep.App.Services;

public sealed record CleanupResult(int DeletedCount, int FailedCount, string? RegistryBackupPath);

public static class CleanupExecutorService
{
    public static Task<CleanupResult> ExecuteAsync(
        IReadOnlyList<LeftoverItem> selectedItems,
        bool sendToRecycleBin,
        CancellationToken ct = default)
    {
        return Task.Run(() => ExecuteInternal(selectedItems, sendToRecycleBin, ct), ct);
    }

    private static CleanupResult ExecuteInternal(
        IReadOnlyList<LeftoverItem> selectedItems,
        bool sendToRecycleBin,
        CancellationToken ct)
    {
        var deleted = 0;
        var failed = 0;
        string? backupFolder = null;

        var registryItems = selectedItems.Where(i => i.Kind == LeftoverKind.RegistryKey).ToList();
        if (registryItems.Count > 0)
        {
            backupFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "CleanSweep",
                "Backups",
                DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(backupFolder);
        }

        var regIndex = 0;
        foreach (var item in selectedItems)
        {
            ct.ThrowIfCancellationRequested();

            if (item.Kind == LeftoverKind.RegistryKey)
            {
                if (!SafetyGuard.IsSafeRegistryTarget(item.Path))
                {
                    failed++;
                    continue;
                }

                try
                {
                    if (backupFolder is not null)
                    {
                        var backupFile = Path.Combine(backupFolder, $"key_{++regIndex}.reg");
                        ExportRegistryKey(item.Path, backupFile);
                    }

                    var (hive, view, subPath) = LeftoverScannerService.ParseRegistryPath(item.Path);
                    using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                    baseKey.DeleteSubKeyTree(subPath, throwOnMissingSubKey: false);
                    deleted++;
                }
                catch
                {
                    failed++;
                }
                continue;
            }

            if (!SafetyGuard.IsSafeFileSystemTarget(item.Path))
            {
                failed++;
                continue;
            }

            try
            {
                var recycle = sendToRecycleBin ? RecycleOption.SendToRecycleBin : RecycleOption.DeletePermanently;

                if (item.Kind == LeftoverKind.Directory && Directory.Exists(item.Path))
                {
                    FileSystem.DeleteDirectory(item.Path, UIOption.OnlyErrorDialogs, recycle);
                    deleted++;
                }
                else if (item.Kind is LeftoverKind.File or LeftoverKind.Shortcut && File.Exists(item.Path))
                {
                    FileSystem.DeleteFile(item.Path, UIOption.OnlyErrorDialogs, recycle);
                    deleted++;
                }
            }
            catch
            {
                failed++;
            }
        }

        return new CleanupResult(deleted, failed, backupFolder);
    }

    private static void ExportRegistryKey(string fullPath, string outputFile)
    {
        try
        {
            var normalizedHivePath = fullPath
                .Replace("HKLM\\", @"HKEY_LOCAL_MACHINE\", StringComparison.OrdinalIgnoreCase)
                .Replace("HKCU\\", @"HKEY_CURRENT_USER\", StringComparison.OrdinalIgnoreCase);

            var psi = new ProcessStartInfo
            {
                FileName = "reg.exe",
                Arguments = $"export \"{normalizedHivePath}\" \"{outputFile}\" /y",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            proc?.WaitForExit(3000);
        }
        catch
        {
            // Backup is best-effort
        }
    }
}
