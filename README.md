# CleanSweep

> **Лёгкий, быстрый и безопасный деинсталлятор программ, игр и их остатков для Windows 10 и Windows 11 (.NET 10 + WPF), вдохновлённый [Bulk Crap Uninstaller](https://github.com/BCUninstaller/Bulk-Crap-Uninstaller).**

[![Сборка и тесты](https://github.com/whhiitee/CleanSweep/actions/workflows/ci-release.yml/badge.svg)](https://github.com/whhiitee/CleanSweep/actions/workflows/ci-release.yml)
[![Лицензия: MIT](https://img.shields.io/badge/License-MIT-emerald.svg)](LICENSE)
![Платформа: Windows 10/11](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6)
![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)

**CleanSweep** создан для одной задачи без лишнего визуального шума: быстро найти установленную программу или игру, удалить её пакетом (в том числе в тихом режиме) и полностью зачистить оставшиеся папки, ярлыки и ключи реестра — без риска повредить систему.

---

## Что улучшено по сравнению с `Bulk Crap Uninstaller`

| Возможность | Оригинальный `BCU` | **CleanSweep (v1.0)** |
| :--- | :--- | :--- |
| **Интерфейс** | Устаревший WinForms + перегруженные таблицы | **Чистый тёмный Windows 11 UI на WPF** с мгновенным поиском и фильтрами |
| **Поставка** | Набор из десятков файлов и вспомогательных `.exe` | **Один файл `CleanSweep.exe`** (~350 КБ или автономный `.exe` без зависимостей) |
| **Фокус** | 25+ модулей (Oculus, телеметрия, Update и др.) | **Только главное**: программы, игры, Store/UWP, пакетное удаление и глубокая чистка остатков |
| **Поддержка игр** | Базовое распознавание через отдельные хелперы | Встроенный парсер **Steam** (`libraryfolders.vdf`/`acf`), **Epic Games** (`.item`) и **GOG** без лишних процессов |
| **Безопасность чистки** | Эвристическая оценка | Жёсткий барьер `SafetyGuard`, удаление в **Корзину** по умолчанию + автоматический **`.reg`-бэкап** реестра перед удалением |

---

## Установка

1. Перейди на страницу [**Releases**](https://github.com/whhiitee/CleanSweep/releases/latest) и скачай **один файл `.exe`** (без архивов):
   - **`CleanSweep.exe`** (~350 КБ) — сверхлёгкий один файл (требует [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)).
   - **`CleanSweep-standalone.exe`** (~72 МБ) — полностью автономный один файл (уже включает .NET и WPF, работает на любой Windows 10/11 без доустановок).
2. Запусти файл. Для удаления системных программ и веток `HKLM` нажми в правом верхнем углу **«Перезапустить от админа»** (или сразу запусти от имени администратора).

---

## Основные возможности

- **Единый список программ и игр**:
  - Обычные программы (`HKLM`/`HKCU` Uninstall и MSI-пакеты).
  - Игры из **Steam** (все диски и библиотеки), **Epic Games**, **GOG Galaxy**.
  - Приложения **Microsoft Store / UWP** (подгружаются асинхронно в отдельную вкладку).
- **Пакетное и тихое удаление**:
  - Отметьте галочками нужное и нажмите **«Удалить выбранное»**.
  - Автоматический тихий режим для MSI (`/qn`), Inno Setup (`/VERYSILENT`), Squirrel и `QuietUninstallString`.
  - Если родной деинсталлятор повреждён или удалён — CleanSweep предложит ручную зачистку папки, ярлыков и записей.
- **Безопасная очистка остатков**:
  - Проверяет `Program Files`, `ProgramData`, `AppData\Local / LocalLow / Roaming`, `Документы\My Games`, `Saved Games`, ярлыки рабочего стола / меню «Пуск», а также ключи реестра `Software` и `Uninstall`.
  - Встроенный `SafetyGuard` запрещает удаление системных каталогов (`Windows`, `Program Files`, `AppData`, `Steam\steamapps\common` и др.) и корневых веток реестра.
  - Файлы по умолчанию уходят в **Корзину**, а перед удалением ключей реестра сохраняется резервная копия `.reg` в `%AppData%\CleanSweep\Backups\`.

---

## Сборка из исходников

```powershell
dotnet build -c Release
dotnet test -c Release
```

Сборка одного лёгкого `.exe`:
```powershell
dotnet publish src/CleanSweep.App/CleanSweep.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o publish/slim
```

Сборка автономного `.exe`:
```powershell
dotnet publish src/CleanSweep.App/CleanSweep.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o publish/standalone
```

---

## Лицензия

MIT License — см. файл [LICENSE](LICENSE).  
Вдохновлено проектом [`BCUninstaller/Bulk-Crap-Uninstaller`](https://github.com/BCUninstaller/Bulk-Crap-Uninstaller).
