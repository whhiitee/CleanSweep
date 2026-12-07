using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CleanSweep.Core.Models;

/// <summary>
/// A discovered leftover file, folder, shortcut, or registry key associated with an uninstalled app/game.
/// </summary>
public sealed class LeftoverItem : INotifyPropertyChanged
{
    private bool _isSelected;

    public required LeftoverKind Kind { get; init; }
    public required string Path { get; init; }
    public long SizeBytes { get; init; }
    public required LeftoverConfidence Confidence { get; init; }
    public required string Reason { get; init; }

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

    public string FormattedSize => Kind == LeftoverKind.RegistryKey ? "Registry" : InstalledEntry.FormatBytes(SizeBytes);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
