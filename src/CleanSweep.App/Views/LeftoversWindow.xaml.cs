using System.Diagnostics;
using System.IO;
using System.Windows;
using CleanSweep.Core.Models;
using CleanSweep.Core.Services;

namespace CleanSweep.App.Views;

public sealed class LeftoverDisplayRow
{
    public LeftoverItem Item { get; }
    private readonly string _lang;

    public LeftoverDisplayRow(LeftoverItem item, string lang)
    {
        Item = item;
        _lang = lang;
    }

    public bool IsSelected
    {
        get => Item.IsSelected;
        set => Item.IsSelected = value;
    }

    public string KindLabel => Item.Kind switch
    {
        LeftoverKind.Directory => LocalizationService.Get("KindDirectory", _lang),
        LeftoverKind.File => LocalizationService.Get("KindFile", _lang),
        LeftoverKind.Shortcut => LocalizationService.Get("KindShortcut", _lang),
        LeftoverKind.RegistryKey => LocalizationService.Get("KindRegistryKey", _lang),
        _ => Item.Kind.ToString()
    };

    public string ConfidenceLabel => Item.Confidence == LeftoverConfidence.High
        ? LocalizationService.Get("ConfidenceHigh", _lang)
        : LocalizationService.Get("ConfidenceMedium", _lang);

    public string Path => Item.Path;
    public string Reason => Item.Reason;
    public string FormattedSize => Item.FormattedSize;
}

public partial class LeftoversWindow : Window
{
    private readonly List<LeftoverDisplayRow> _rows;
    private readonly string _lang;

    public IReadOnlyList<LeftoverItem> SelectedItems =>
        _rows.Where(r => r.IsSelected).Select(r => r.Item).ToList();

    public LeftoversWindow(string appName, IReadOnlyList<LeftoverItem> items, string lang)
    {
        _lang = lang;
        _rows = items.Select(i => new LeftoverDisplayRow(i, lang)).ToList();

        InitializeComponent();
        ApplyLocalization(appName, items.Count);

        if (_rows.Count == 0)
        {
            EmptyStateText.Visibility = Visibility.Visible;
            CleanBtn.IsEnabled = false;
            SelectAllBtn.IsEnabled = false;
            SelectHighBtn.IsEnabled = false;
            OpenPathBtn.IsEnabled = false;
        }
        else
        {
            LeftoversGrid.ItemsSource = _rows;
        }
    }

    private void ApplyLocalization(string appName, int count)
    {
        Title = LocalizationService.Get("LeftoversTitle", _lang);
        HeaderText.Text = $"{appName} — {LocalizationService.Format("LeftoversHeader", _lang, count)}";
        SubheaderText.Text = LocalizationService.Get("LeftoversSubheader", _lang);
        EmptyStateText.Text = LocalizationService.Get("LeftoversEmpty", _lang);

        ColKind.Header = LocalizationService.Get("LeftoversColKind", _lang);
        ColConfidence.Header = LocalizationService.Get("LeftoversColConfidence", _lang);
        ColPath.Header = LocalizationService.Get("LeftoversColPath", _lang);
        ColReason.Header = LocalizationService.Get("LeftoversColReason", _lang);
        ColSize.Header = LocalizationService.Get("LeftoversColSize", _lang);

        SelectAllBtn.Content = LocalizationService.Get("BtnSelectAll", _lang);
        SelectHighBtn.Content = LocalizationService.Get("BtnSelectHighOnly", _lang);
        OpenPathBtn.Content = LocalizationService.Get("BtnOpenInExplorer", _lang);
        SkipBtn.Content = LocalizationService.Get("BtnSkip", _lang);
        CleanBtn.Content = LocalizationService.Get("BtnCleanSelected", _lang);
    }

    private void SelectAllBtn_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in _rows)
            r.IsSelected = true;
        LeftoversGrid.Items.Refresh();
    }

    private void SelectHighBtn_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in _rows)
            r.IsSelected = r.Item.Confidence == LeftoverConfidence.High;
        LeftoversGrid.Items.Refresh();
    }

    private void OpenPathBtn_Click(object sender, RoutedEventArgs e)
    {
        if (LeftoversGrid.SelectedItem is not LeftoverDisplayRow row)
            return;

        if (row.Item.Kind == LeftoverKind.RegistryKey)
            return;

        var target = Directory.Exists(row.Path) ? row.Path : System.IO.Path.GetDirectoryName(row.Path);
        if (!string.IsNullOrWhiteSpace(target) && Directory.Exists(target))
        {
            Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true });
        }
    }

    private void CleanBtn_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void SkipBtn_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
