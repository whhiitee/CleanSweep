using System.Globalization;

namespace CleanSweep.Core.Services;

/// <summary>
/// Provides Russian ("ru") and English ("en") UI localization with full key parity.
/// </summary>
public static class LocalizationService
{
    public static readonly IReadOnlyDictionary<string, string> Russian = new Dictionary<string, string>
    {
        ["AppTitle"] = "CleanSweep — Чистое удаление программ, игр и остатков",
        ["AppSubtitle"] = "Программы, игры и глубокая очистка следов",
        ["SearchPlaceholder"] = "Поиск по названию, издателю или папке...",
        ["FilterAll"] = "Все",
        ["FilterPrograms"] = "Программы",
        ["FilterGames"] = "Игры",
        ["FilterStore"] = "Store / UWP",
        ["FilterSystem"] = "Системные",
        ["RefreshBtn"] = "Обновить",
        ["AdminActive"] = "Права администратора",
        ["AdminRelaunch"] = "Перезапустить от админа",
        ["ColName"] = "Название",
        ["ColPublisher"] = "Издатель",
        ["ColSource"] = "Источник",
        ["ColVersion"] = "Версия",
        ["ColDate"] = "Дата",
        ["ColSize"] = "Размер",
        ["ColActions"] = "Действия",
        ["RowFindLeftovers"] = "Остатки",
        ["RowOpenFolder"] = "Папка",
        ["RowUninstall"] = "Удалить",
        ["OptionSilent"] = "Тихое удаление (без лишних окон)",
        ["OptionRecycleBin"] = "Удалять файлы в Корзину (безопасно)",
        ["OptionAutoLeftovers"] = "Искать остатки после удаления",
        ["SelectedCountFormat"] = "Выбрано: {0} ({1})",
        ["TotalCountFormat"] = "Найдено: {0} | Игры: {1}",
        ["BtnUninstallSelected"] = "Удалить выбранное",
        ["BtnScanLeftovers"] = "Найти остатки",
        ["StatusScanning"] = "Сканирование программ и игр...",
        ["StatusReady"] = "Готово",
        ["StatusUninstalling"] = "Удаление: {0} ({1} из {2})...",
        ["StatusScanningLeftovers"] = "Поиск остатков для {0}...",
        ["StatusDone"] = "Готово! Обработано: {0}",
        ["ConfirmUninstallTitle"] = "Подтверждение удаления",
        ["ConfirmUninstallBody"] = "Удалить выбранные элементы ({0} шт.)? Родные деинсталляторы будут запущены по очереди.",
        ["NoSelectionTitle"] = "Ничего не выбрано",
        ["NoSelectionBody"] = "Отметьте галочками программы или игры в списке.",
        ["BrokenUninstallerTitle"] = "Деинсталлятор не найден",
        ["BrokenUninstallerBody"] = "Штатный деинсталлятор для «{0}» не найден или повреждён. Запустить глубокий поиск и удаление папки и записей вручную?",
        ["SteamNoticeTitle"] = "Удаление игры Steam",
        ["SteamNoticeBody"] = "Для игры «{0}» будет открыто окно удаления Steam. После завершения нажмите «Найти остатки», чтобы убрать сохранения и следы в AppData/реестре.",
        ["LeftoversTitle"] = "Найденные остатки",
        ["LeftoversHeader"] = "Следы после удаления ({0})",
        ["LeftoversSubheader"] = "Высокая уверенность отмечена автоматически. Средняя требует вашей проверки. Перед удалением ключей реестра создаётся .reg бэкап.",
        ["LeftoversEmpty"] = "Остаточных файлов и ключей реестра не обнаружено!",
        ["LeftoversColKind"] = "Тип",
        ["LeftoversColConfidence"] = "Точность",
        ["LeftoversColPath"] = "Путь / Ключ реестра",
        ["LeftoversColReason"] = "Причина",
        ["LeftoversColSize"] = "Размер",
        ["ConfidenceHigh"] = "Высокая",
        ["ConfidenceMedium"] = "Средняя",
        ["KindDirectory"] = "Папка",
        ["KindFile"] = "Файл",
        ["KindShortcut"] = "Ярлык",
        ["KindRegistryKey"] = "Реестр",
        ["BtnSelectAll"] = "Выбрать все",
        ["BtnSelectHighOnly"] = "Только высокая",
        ["BtnOpenInExplorer"] = "Открыть путь",
        ["BtnCleanSelected"] = "Очистить выбранное",
        ["BtnSkip"] = "Пропустить",
        ["BackupSavedNote"] = "Резервная копия реестра сохранена в: {0}"
    };

    public static readonly IReadOnlyDictionary<string, string> English = new Dictionary<string, string>
    {
        ["AppTitle"] = "CleanSweep — Clean Uninstaller for Apps, Games & Leftovers",
        ["AppSubtitle"] = "Programs, games & safe deep leftover cleanup",
        ["SearchPlaceholder"] = "Search by name, publisher, or install path...",
        ["FilterAll"] = "All",
        ["FilterPrograms"] = "Programs",
        ["FilterGames"] = "Games",
        ["FilterStore"] = "Store / UWP",
        ["FilterSystem"] = "System",
        ["RefreshBtn"] = "Refresh",
        ["AdminActive"] = "Administrator",
        ["AdminRelaunch"] = "Restart as Admin",
        ["ColName"] = "Name",
        ["ColPublisher"] = "Publisher",
        ["ColSource"] = "Source",
        ["ColVersion"] = "Version",
        ["ColDate"] = "Date",
        ["ColSize"] = "Size",
        ["ColActions"] = "Actions",
        ["RowFindLeftovers"] = "Leftovers",
        ["RowOpenFolder"] = "Folder",
        ["RowUninstall"] = "Uninstall",
        ["OptionSilent"] = "Silent uninstall (suppress installer wizards)",
        ["OptionRecycleBin"] = "Move deleted files to Recycle Bin (safe)",
        ["OptionAutoLeftovers"] = "Scan leftovers automatically after uninstall",
        ["SelectedCountFormat"] = "Selected: {0} ({1})",
        ["TotalCountFormat"] = "Found: {0} | Games: {1}",
        ["BtnUninstallSelected"] = "Uninstall Selected",
        ["BtnScanLeftovers"] = "Find Leftovers",
        ["StatusScanning"] = "Scanning programs and games...",
        ["StatusReady"] = "Ready",
        ["StatusUninstalling"] = "Uninstalling: {0} ({1} of {2})...",
        ["StatusScanningLeftovers"] = "Scanning leftovers for {0}...",
        ["StatusDone"] = "Done! Processed: {0}",
        ["ConfirmUninstallTitle"] = "Confirm Uninstall",
        ["ConfirmUninstallBody"] = "Uninstall the selected items ({0})? Native uninstallers will run sequentially.",
        ["NoSelectionTitle"] = "Nothing Selected",
        ["NoSelectionBody"] = "Check one or more programs or games in the list.",
        ["BrokenUninstallerTitle"] = "Uninstaller Missing",
        ["BrokenUninstallerBody"] = "The native uninstaller for \"{0}\" was not found or failed. Scan and clean its folder and registry entries manually?",
        ["SteamNoticeTitle"] = "Steam Game Removal",
        ["SteamNoticeBody"] = "Steam's uninstall dialog will open for \"{0}\". Once finished, click \"Find Leftovers\" to clean remaining saves and AppData/registry traces.",
        ["LeftoversTitle"] = "Discovered Leftovers",
        ["LeftoversHeader"] = "Traces Found ({0})",
        ["LeftoversSubheader"] = "High-confidence items are pre-selected. Medium-confidence items need review. A .reg backup is automatically saved before deleting registry keys.",
        ["LeftoversEmpty"] = "No leftover files or registry keys were found!",
        ["LeftoversColKind"] = "Type",
        ["LeftoversColConfidence"] = "Confidence",
        ["LeftoversColPath"] = "Path / Registry Key",
        ["LeftoversColReason"] = "Reason",
        ["LeftoversColSize"] = "Size",
        ["ConfidenceHigh"] = "High",
        ["ConfidenceMedium"] = "Medium",
        ["KindDirectory"] = "Folder",
        ["KindFile"] = "File",
        ["KindShortcut"] = "Shortcut",
        ["KindRegistryKey"] = "Registry",
        ["BtnSelectAll"] = "Select All",
        ["BtnSelectHighOnly"] = "High Only",
        ["BtnOpenInExplorer"] = "Open Path",
        ["BtnCleanSelected"] = "Clean Selected",
        ["BtnSkip"] = "Skip",
        ["BackupSavedNote"] = "Registry backup saved to: {0}"
    };

    public static string DetectDefaultLanguage(string? systemTwoLetterIso = null)
    {
        var iso = systemTwoLetterIso ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return string.Equals(iso, "ru", StringComparison.OrdinalIgnoreCase) ? "ru" : "en";
    }

    public static string Get(string key, string lang)
    {
        var dict = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? English : Russian;
        if (dict.TryGetValue(key, out var val))
            return val;

        return Russian.TryGetValue(key, out var fallback) ? fallback : key;
    }

    public static string Format(string key, string lang, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, Get(key, lang), args);
}
