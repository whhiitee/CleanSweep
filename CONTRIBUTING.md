# Участие в разработке CleanSweep

Приветствуем Pull Request и предложения по улучшению!

## Требования
- Windows 10 / Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

## Правила
- Платформонезависимую логику (парсеры команд/манифестов, правила безопасности `SafetyGuard`, генерацию запросов остатков, локализацию) размещайте в `CleanSweep.Core`.
- Для всех изменений в логике добавляйте тесты xUnit в `tests/CleanSweep.Tests`.
- Перед отправкой PR убедитесь, что `dotnet build -c Release` и `dotnet test -c Release` проходят без предупреждений и ошибок.
