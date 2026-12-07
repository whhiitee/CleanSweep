# CleanSweep — Спецификация архитектуры

**Дата:** 2026-12-07  
**Проект:** CleanSweep (лёгкая современная переработка идей `BCUninstaller/Bulk-Crap-Uninstaller`)  
**Лицензия:** MIT  
**Платформа:** Windows 10 / Windows 11, .NET 10 (`net10.0-windows`)

---

## 1. Цель

Создать быстрый, понятный и безопасный деинсталлятор программ, игр и их остатков в виде **одного компактного `.exe`** без перегруженности оригинального BCU (без 25 вспомогательных модулей, тяжёлого старта и устаревшего WinForms-интерфейса).

## 2. Основные возможности

- **Единый каталог установленного ПО**:
  - Win32/MSI программы из `HKLM`/`HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall` (x64 + x86).
  - Игры из **Steam** (`libraryfolders.vdf` + `appmanifest_*.acf`), **Epic Games** (`.item` манифесты) и **GOG Galaxy** (реестр).
  - **Microsoft Store / UWP** приложения (асинхронная подгрузка по `Get-AppxPackage`).
- **Пакетное и тихое удаление**:
  - Очередь удаления выбранных приложений и игр.
  - Автоматический разбор `UninstallString` / `QuietUninstallString`, преобразование `msiexec /I` → `/X /qn /norestart`, распознавание NSIS (`/S`), Inno Setup (`/VERYSILENT /SUPPRESSMSGBOXES /NORESTART`), Squirrel (`--uninstall -s`), InstallShield (`/s`).
  - Принудительное удаление записи, если родной деинсталлятор отсутствует.
- **Безопасный поиск и удаление остатков**:
  - Сканирование `Program Files`, `ProgramData`, `AppData\Local/LocalLow/Roaming`, `Saved Games`, `Документы\My Games`, ярлыков и ключей реестра (`HKCU\Software`, `HKLM\SOFTWARE`, `Uninstall`).
  - Строгий защитный барьер `SafetyGuard`, блокирующий системные каталоги, корни дисков, общие папки платформ (`Steam`, `Epic Games`, `Microsoft`, `Windows`) и корневые ветки реестра.
  - Удаление файлов в **Корзину Windows** по умолчанию + автоматический экспорт `.reg` резервной копии перед удалением ключей реестра.

## 3. Структура решения

- `src/CleanSweep.Core/` — модели, парсеры манифестов игр, парсер команд удаления, генератор запросов остатков, `SafetyGuard`, локализация (`ru` / `en`).
- `src/CleanSweep.App/` — WPF-интерфейс в тёмном стиле Windows 11, асинхронное сканирование программ/игр/Store, очередь удаления, сканер и диалог остатков, экспорт `.reg`-бэкапов и отправка в Корзину.
- `tests/CleanSweep.Tests/` — модульные тесты xUnit для парсеров, правил безопасности, расчёта остатков и переводов.
