# TMS  — Tournament Management System


Настольное приложение для создания и проведения индивидуальных и командных турниров.

## Возможности

- Создание турниров для игроков или команд.
- Три формата: **Single Elimination**, **Double Elimination** и **Round Robin**.
- Регистрация игроков, создание команд и редактирование их составов.
- Автоматическое формирование матчей и продвижение участников по сетке.
- Сохранение результатов и счёта матчей.
- Подсчёт турнирных очков и изменение рейтингов игроков.
- Сохранение турниров и данных в локальной базе SQLite.

## Технологии

- C# и .NET 10 (Windows).
- Windows Presentation Foundation (WPF).
- SQLite и Microsoft.Data.Sqlite.
- xUnit для тестирования.

## Структура проекта

- `src/TournamentApp/Core` — модели, правила турниров, формирование сеток, обработка результатов и расчёт рейтингов.
- `src/TournamentApp/Data` — работа с SQLite и репозиторий данных.
- `src/TournamentApp/ViewModels` — логика представления и связь интерфейса с приложением.
- `src/TournamentApp/Views` и `Converters` — компоненты интерфейса и конвертеры.
- `tests/TournamentApp.Tests` — модульные и интеграционные тесты.

## Запуск

Требуется Windows и установленный .NET SDK, поддерживающий целевую платформу приложения.

```powershell
dotnet restore src/TournamentApp/TournamentApp.csproj
dotnet run --project src/TournamentApp/TournamentApp.csproj
```

База данных `tournaments.db` создаётся локально при первом запуске приложения.

## Тестирование

Тестовый проект использует .NET 8.

```powershell
dotnet test tests/TournamentApp.Tests/TournamentApp.Tests.csproj -c Release --filter "Category!=KnownDefect"
```

Тесты с категорией `KnownDefect` предназначены для воспроизведения известных дефектов и отдельно запускаются в CI.

## Лабораторная № 7 по тестированию

Новый набор использует .NET 10, xUnit v3, Reqnroll и FlaUI. Модульные, интеграционные, BDD и GUI-тесты дополнены нагрузочным стендом для настоящей SQLite.

```powershell
pwsh -NoProfile -File ./scripts/lab7/Run.ps1
```

Для запуска GUI нужен разблокированный рабочий стол Windows. Для CI предусмотрен параметр `-SkipGui`. Скрипт выполняет все этапы и возвращает код 1 при обнаружении ошибок программы.

Документы: [Лаб7_тестирование.docx](docs/lab7-testing/Лаб7_тестирование.docx) и [Лаб7_объяснение_и_защита.docx](docs/lab7-testing/Лаб7_объяснение_и_защита.docx). Результаты запусков создаются локально в `artifacts/lab7/latest`. Исходный код приложения в рамках лабораторной не изменён.
