using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CleanSweep.Core.Models;

/// <summary>
/// Unified representation of an installed application, game, or Windows Store package.
/// </summary>
public sealed class InstalledEntry : INotifyPropertyChanged
{
    private bool _isSelected;

    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public string Publisher { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string InstallDate { get; set; } = string.Empty;
    public long EstimatedSizeBytes { get; set; }
    public string InstallLocation { get; set; } = string.Empty;
    public string UninstallString { get; set; } = string.Empty;
    public string QuietUninstallString { get; set; } = string.Empty;
    public string RegistryKeyPath { get; set; } = string.Empty;
    public string DisplayIconPath { get; set; } = string.Empty;
    public string AppId { get; set; } = string.Empty;
    public bool Is64Bit { get; set; } = true;
    public bool IsSystemComponent { get; set; }
    public AppSource Source { get; set; }
    public AppCategory Category { get; set; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    public string FormattedSize => FormatBytes(EstimatedSizeBytes);

    public string SourceBadge => Source switch
    {
        AppSource.Steam => "Steam",
        AppSource.EpicGames => "Epic Games",
        AppSource.Gog => "GOG",
        AppSource.MicrosoftStore => "Store",
        AppSource.Msi => "MSI",
        _ => Is64Bit ? "Win64" : "Win32"
    };

    public static string FormatBytes(long bytes)
    {
        if (bytes <= 0)
            return "—";
        if (bytes < 1024)
            return $"{bytes} B";
        if (bytes < 1024L * 1024)
            return $"{bytes / 1024.0:F0} KB";
        if (bytes < 1024L * 1024 * 1024)
            return $"{bytes / (1024.0 * 1024.0):F1} MB";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
