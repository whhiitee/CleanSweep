using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CleanSweep.App.Services;
using CleanSweep.Core.Models;
using CleanSweep.Core.Services;

namespace CleanSweep.App.Views;

public sealed class AppRowViewModel
{
    private static readonly Brush SteamBrush = FreezeBrush(27, 40, 56);
    private static readonly Brush EpicBrush = FreezeBrush(55, 65, 81);
    private static readonly Brush GogBrush = FreezeBrush(109, 40, 217);
    private static readonly Brush StoreBrush = FreezeBrush(37, 99, 235);
    private static readonly Brush DefaultBrush = FreezeBrush(51, 65, 85);

    private readonly string _lang;
    private ImageSource? _icon;
    private bool _iconLoaded;

    public InstalledEntry Entry { get; }

    public AppRowViewModel(InstalledEntry entry, string lang)
    {
        Entry = entry;
        _lang = lang;
    }

    public string DisplayName => Entry.DisplayName;
    public string Publisher => Entry.Publisher;
    public string SourceBadge => Entry.SourceBadge;
    public string Version => Entry.Version;
    public string InstallDate => Entry.InstallDate;
    public string FormattedSize => Entry.FormattedSize;
    public long EstimatedSizeBytes => Entry.EstimatedSizeBytes;

    public string RowFindLeftoversLabel => LocalizationService.Get("RowFindLeftovers", _lang);
    public string RowOpenFolderLabel => LocalizationService.Get("RowOpenFolder", _lang);
    public string RowUninstallLabel => LocalizationService.Get("RowUninstall", _lang);

    public Brush BadgeBrush => Entry.Source switch
    {
        AppSource.Steam => SteamBrush,
        AppSource.EpicGames => EpicBrush,
        AppSource.Gog => GogBrush,
        AppSource.MicrosoftStore => StoreBrush,
        _ => DefaultBrush
    };

    public ImageSource? Icon
    {
        get
        {
            if (!_iconLoaded)
            {
                _iconLoaded = true;
                _icon = IconExtractorService.GetIcon(Entry.DisplayIconPath, Entry.InstallLocation);
            }
            return _icon;
        }
    }

    private static Brush FreezeBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public partial class MainWindow : Window
{
    private readonly AppDiscoveryService _discovery = new();
    private List<InstalledEntry> _allEntries = [];
    private string _lang;
    private bool _isBusy;
    private bool _isInitialized;

    public MainWindow()
    {
        _lang = LocalizationService.DetectDefaultLanguage();
        InitializeComponent();
        _isInitialized = true;

        PreviewKeyDown += OnWindowKeyDown;
        Loaded += async (_, _) =>
        {
            UpdateAdminBadge();
            ApplyLocalization();
            await LoadEntriesAsync();
        };
    }

    private void UpdateAdminBadge()
    {
        var isAdmin = ElevationService.IsAdministrator();
        AdminBadge.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        AdminRelaunchBtn.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ApplyLocalization()
    {
        Title = LocalizationService.Get("AppTitle", _lang);
        SubtitleText.Text = LocalizationService.Get("AppSubtitle", _lang);
        SearchPlaceholder.Text = LocalizationService.Get("SearchPlaceholder", _lang);

        FilterAll.Content = LocalizationService.Get("FilterAll", _lang);
        FilterPrograms.Content = LocalizationService.Get("FilterPrograms", _lang);
        FilterGames.Content = LocalizationService.Get("FilterGames", _lang);
        FilterStore.Content = LocalizationService.Get("FilterStore", _lang);
        FilterSystem.Content = LocalizationService.Get("FilterSystem", _lang);

        RefreshBtn.Content = LocalizationService.Get("RefreshBtn", _lang);
        AdminBadgeText.Text = LocalizationService.Get("AdminActive", _lang);
        AdminRelaunchBtn.Content = LocalizationService.Get("AdminRelaunch", _lang);
        LangToggleBtn.Content = _lang.ToUpperInvariant();

        ColName.Header = LocalizationService.Get("ColName", _lang);
        ColPublisher.Header = LocalizationService.Get("ColPublisher", _lang);
        ColSource.Header = LocalizationService.Get("ColSource", _lang);
        ColVersion.Header = LocalizationService.Get("ColVersion", _lang);
        ColDate.Header = LocalizationService.Get("ColDate", _lang);
        ColSize.Header = LocalizationService.Get("ColSize", _lang);
        ColActions.Header = LocalizationService.Get("ColActions", _lang);

        CheckSilent.Content = LocalizationService.Get("OptionSilent", _lang);
        CheckRecycleBin.Content = LocalizationService.Get("OptionRecycleBin", _lang);
        CheckAutoLeftovers.Content = LocalizationService.Get("OptionAutoLeftovers", _lang);

        ScanLeftoversBtn.Content = LocalizationService.Get("BtnScanLeftovers", _lang);
        UninstallSelectedBtn.Content = LocalizationService.Get("BtnUninstallSelected", _lang);

        if (!_isBusy)
            StatusText.Text = LocalizationService.Get("StatusReady", _lang);

        ApplyFilter();
    }

    private async Task LoadEntriesAsync()
    {
        SetBusy(true, LocalizationService.Get("StatusScanning", _lang));
        try
        {
            var fastEntries = await Task.Run(() => _discovery.DiscoverFastProgramsAndGames());
            BindEntries(fastEntries);

            // Load Store / UWP apps asynchronously
            var storeApps = await _discovery.DiscoverStoreAppsAsync();
            if (storeApps.Count > 0)
            {
                var combined = fastEntries.Concat(storeApps)
                    .OrderBy(e => e.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
                BindEntries(combined);
            }
        }
        finally
        {
            SetBusy(false, LocalizationService.Get("StatusReady", _lang));
        }
    }

    private void BindEntries(IReadOnlyList<InstalledEntry> entries)
    {
        foreach (var e in _allEntries)
            e.PropertyChanged -= OnEntryPropertyChanged;

        _allEntries = [.. entries];
        foreach (var e in _allEntries)
            e.PropertyChanged += OnEntryPropertyChanged;

        ApplyFilter();
        UpdateSelectionSummary();
    }

    private void OnEntryPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(InstalledEntry.IsSelected))
            UpdateSelectionSummary();
    }

    private void ApplyFilter()
    {
        if (!_isInitialized || _allEntries is null)
            return;

        var query = SearchBox.Text?.Trim() ?? string.Empty;
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(query) ? Visibility.Visible : Visibility.Collapsed;

        IEnumerable<InstalledEntry> filtered = _allEntries;

        if (FilterPrograms.IsChecked == true)
            filtered = filtered.Where(e => e.Category == AppCategory.Program);
        else if (FilterGames.IsChecked == true)
            filtered = filtered.Where(e => e.Category == AppCategory.Game);
        else if (FilterStore.IsChecked == true)
            filtered = filtered.Where(e => e.Category == AppCategory.StoreApp);
        else if (FilterSystem.IsChecked == true)
            filtered = filtered.Where(e => e.Category == AppCategory.SystemComponent);
        else
            filtered = filtered.Where(e => e.Category != AppCategory.SystemComponent);

        if (!string.IsNullOrEmpty(query))
        {
            filtered = filtered.Where(e =>
                e.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                e.Publisher.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                e.InstallLocation.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        var rows = filtered.Select(e => new AppRowViewModel(e, _lang)).ToList();
        AppsGrid.ItemsSource = rows;

        var visibleCount = rows.Count;
        var gamesCount = _allEntries.Count(e => e.Category == AppCategory.Game);
        TotalCountText.Text = LocalizationService.Format("TotalCountFormat", _lang, visibleCount, gamesCount);
    }

    private void UpdateSelectionSummary()
    {
        var selected = _allEntries.Where(e => e.IsSelected).ToList();
        if (selected.Count == 0)
        {
            SelectedSummaryText.Text = string.Empty;
            return;
        }

        var totalBytes = selected.Sum(e => Math.Max(0, e.EstimatedSizeBytes));
        SelectedSummaryText.Text = LocalizationService.Format(
            "SelectedCountFormat",
            _lang,
            selected.Count,
            InstalledEntry.FormatBytes(totalBytes));
    }

    private void SetBusy(bool busy, string status)
    {
        _isBusy = busy;
        BusyBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        StatusText.Text = status;
        UninstallSelectedBtn.IsEnabled = !busy;
        ScanLeftoversBtn.IsEnabled = !busy;
        RefreshBtn.IsEnabled = !busy;
    }

    private async void UninstallSelectedBtn_Click(object sender, RoutedEventArgs e)
    {
        var selected = _allEntries.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(
                LocalizationService.Get("NoSelectionBody", _lang),
                LocalizationService.Get("NoSelectionTitle", _lang),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        await RunUninstallBatchAsync(selected);
    }

    private async void RowUninstall_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: InstalledEntry entry })
            await RunUninstallBatchAsync([entry]);
    }

    private async void RowLeftovers_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: InstalledEntry entry })
            await RunLeftoverReviewAsync(entry);
    }

    private void RowFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: InstalledEntry entry })
            return;

        if (!string.IsNullOrWhiteSpace(entry.InstallLocation) && Directory.Exists(entry.InstallLocation))
        {
            Process.Start(new ProcessStartInfo { FileName = entry.InstallLocation, UseShellExecute = true });
        }
    }

    private async void ScanLeftoversBtn_Click(object sender, RoutedEventArgs e)
    {
        var selected = _allEntries.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0 && AppsGrid.SelectedItem is AppRowViewModel row)
            selected.Add(row.Entry);

        if (selected.Count == 0)
        {
            MessageBox.Show(
                LocalizationService.Get("NoSelectionBody", _lang),
                LocalizationService.Get("NoSelectionTitle", _lang),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        foreach (var entry in selected)
            await RunLeftoverReviewAsync(entry);

        await LoadEntriesAsync();
    }

    private async Task RunUninstallBatchAsync(IReadOnlyList<InstalledEntry> targets)
    {
        var confirm = MessageBox.Show(
            LocalizationService.Format("ConfirmUninstallBody", _lang, targets.Count),
            LocalizationService.Get("ConfirmUninstallTitle", _lang),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
            return;

        var preferSilent = CheckSilent.IsChecked == true;
        var autoLeftovers = CheckAutoLeftovers.IsChecked == true;
        var processed = 0;

        for (var i = 0; i < targets.Count; i++)
        {
            var entry = targets[i];
            SetBusy(true, LocalizationService.Format("StatusUninstalling", _lang, entry.DisplayName, i + 1, targets.Count));

            var outcome = await UninstallRunnerService.RunAsync(entry, preferSilent);

            if (outcome == UninstallOutcome.ElevationRequired)
            {
                if (ElevationService.RestartAsAdministrator())
                    Application.Current.Shutdown();
                break;
            }

            if (outcome == UninstallOutcome.LaunchedExternalClient)
            {
                MessageBox.Show(
                    LocalizationService.Format("SteamNoticeBody", _lang, entry.DisplayName),
                    LocalizationService.Get("SteamNoticeTitle", _lang),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                processed++;
                continue;
            }

            if (outcome == UninstallOutcome.MissingOrFailed)
            {
                var force = MessageBox.Show(
                    LocalizationService.Format("BrokenUninstallerBody", _lang, entry.DisplayName),
                    LocalizationService.Get("BrokenUninstallerTitle", _lang),
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (force == MessageBoxResult.Yes)
                {
                    await RunLeftoverReviewAsync(entry);
                    processed++;
                }
                continue;
            }

            processed++;
            if (autoLeftovers)
                await RunLeftoverReviewAsync(entry);
        }

        await LoadEntriesAsync();
        SetBusy(false, LocalizationService.Format("StatusDone", _lang, processed));
    }

    private async Task RunLeftoverReviewAsync(InstalledEntry entry)
    {
        SetBusy(true, LocalizationService.Format("StatusScanningLeftovers", _lang, entry.DisplayName));
        var found = await LeftoverScannerService.ScanAsync(entry, _lang);
        SetBusy(false, LocalizationService.Get("StatusReady", _lang));

        var modal = new LeftoversWindow(entry.DisplayName, found, _lang)
        {
            Owner = this
        };

        if (modal.ShowDialog() == true && modal.SelectedItems.Count > 0)
        {
            var recycle = CheckRecycleBin.IsChecked == true;
            SetBusy(true, LocalizationService.Format("StatusScanningLeftovers", _lang, entry.DisplayName));
            var result = await CleanupExecutorService.ExecuteAsync(modal.SelectedItems, recycle);
            SetBusy(false, LocalizationService.Format("StatusDone", _lang, result.DeletedCount));

            if (!string.IsNullOrWhiteSpace(result.RegistryBackupPath) && Directory.Exists(result.RegistryBackupPath))
            {
                StatusText.Text = LocalizationService.Format("BackupSavedNote", _lang, result.RegistryBackupPath);
            }
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void Filter_Changed(object sender, RoutedEventArgs e) => ApplyFilter();

    private async void RefreshBtn_Click(object sender, RoutedEventArgs e) => await LoadEntriesAsync();

    private void LangToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        _lang = _lang == "ru" ? "en" : "ru";
        ApplyLocalization();
    }

    private void AdminRelaunchBtn_Click(object sender, RoutedEventArgs e)
    {
        if (ElevationService.RestartAsAdministrator())
            Application.Current.Shutdown();
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key == Key.F)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.F5 && !_isBusy)
        {
            _ = LoadEntriesAsync();
            e.Handled = true;
        }
    }
}
