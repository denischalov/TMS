# Лабораторная № 7. Тестирование TMS

Проверена версия `5502f1f` от 01.12.2026. Приложение обновлено из GitHub, код в `src` не изменялся. Дата проверок: 18.12.2026.

## Что сделано

- Подготовлен редактируемый Word-отчёт `Лаб7_тестирование.docx`: тест-план на 6 страниц, каталог 43 кейсов, реализация, результаты, покрытие, дефекты и основная команда запуска. Связи кейсов с кодом вынесены в отдельную таблицу.
- Сохранены 73 старые проверки, добавлены 77 функциональных и 13 GUI-проверок.
- BDD реализовано на Gherkin и Reqnroll с исполняемыми шагами и SQLite.
- GUI проверяет WPF-окно через FlaUI UIA3.
- Реализованы 10 нагрузочных профилей: параллельное чтение, запись, длительная смешанная нагрузка и рост круговой сетки.
- Сохранены TRX, Cobertura, JSON/CSV и реальные снимки окна.

## Памятка к защите

[Объяснение простыми словами](Объяснение_и_защита.md): что сделали, команды запуска, порядок показа преподавателю, найденные ошибки и ответы на вопросы. Редактируемая версия — [Лаб7_объяснение_и_защита.docx](Лаб7_объяснение_и_защита.docx).

## Где находится код

| Материал | Путь от корня репозитория |
| --- | --- |
| Новые Unit | `tests/Lab7.Tests/Unit/DomainTests.cs` |
| SQLite и транзакции | `tests/Lab7.Tests/Integration/RepositoryTests.cs` |
| Новая логика сетки и ViewModel | `tests/Lab7.Tests/Integration/LatestVersionTests.cs` |
| BDD-сценарии | `tests/Lab7.Tests/Features/Tournaments.feature` |
| Исполняемые BDD-шаги | `tests/Lab7.Tests/Steps/TournamentSteps.cs` |
| GUI | `tests/Lab7.GuiTests/DesktopTests.cs` |
| Нагрузка | `tests/Lab7.LoadTests/Program.cs` |
| Запуск и сводка | `scripts/lab7/Run.ps1`, `Summarize.ps1` |
| Настройки покрытия | `tests/lab7.coverage.runsettings` |
| GitHub Actions | `.github/workflows/lab7-testing.yml` |
| Кейсы | `docs/lab7-testing/test-cases.csv`, `test-cases.json` |
| Зафиксированные результаты | `docs/lab7-testing/evidence` |

## Результаты

163 уникальные автоматизированные проверки: 150 прошли, 13 выявили ошибки. Состав: 73 Unit, 51 Integration, 19 BDD, 7 KnownDefect и 13 GUI. Отдельный повтор 73 Unit не добавляется к общему количеству. Все 13 GUI и 10 нагрузочных профилей прошли.

Полный функциональный набор покрывает 1136/1580 строк (71,90%) и 407/785 исходов ветвей (51,85%) всей учитываемой сборки. Для Core без визуализатора и Data — 963/982 строк (98,07%) и 345/395 ветвей (87,34%). Только Category=Unit — 88/1580 строк (5,57%) и 62/785 ветвей (7,90%). Validator покрыт модульными тестами на 38/38 строк. GUI-процесс в эти проценты не включён.

13 ошибок относятся к четырём группам: повреждённый счёт в NormalizeScore, DE на двух участниках, зависание части неполных DE-сеток и сохранение старого финала после исправления полуфинала. Исправление программы не входило в работу.

## Запуск

Нужны Windows, .NET 10 SDK и PowerShell 7. Терминал открывается в корне TMS. Для GUI нужен разблокированный рабочий стол.

```powershell
pwsh -NoProfile -File ./scripts/lab7/Run.ps1
```

Результаты появятся в `artifacts/lab7/latest`. Скрипт продолжает работу после функциональных ошибок и в конце возвращает код 1, если есть непройденные тесты. Это фактический результат, а не ошибка запуска. На другой версии программы число ошибок может измениться.

```powershell
dotnet test tests/Lab7.Tests/Lab7.Tests.csproj -c Release --filter "Category=Unit"
dotnet test tests/Lab7.Tests/Lab7.Tests.csproj -c Release --filter "Category=BDD"
dotnet test tests/Lab7.GuiTests/Lab7.GuiTests.csproj -c Release
dotnet run --project tests/Lab7.LoadTests/Lab7.LoadTests.csproj -c Release -- artifacts/lab7/load
```

Для выполнения без GUI: `pwsh -NoProfile -File ./scripts/lab7/Run.ps1 -SkipGui`. Параметр `-SkipLoad` отключает нагрузку. Новый каталог для результатов можно указать через `-ResultsRoot`.

Повторная обработка результатов:

```powershell
pwsh -NoProfile -File ./scripts/lab7/Summarize.ps1
```

## Что передать в Git

Три новые папки тестов с `packages.lock.json`, настройки покрытия, `scripts/lab7`, новый workflow, этот каталог с Word-отчётом и доказательствами, изменения README и `.gitignore`. Папки `bin`, `obj`, `artifacts`, сгенерированный `.feature.cs` и базы в Git не добавляются. Selenium не нужен: проект desktop, исключение согласовано в задании.

## Сборка GitHub Actions

Workflow `.github/workflows/lab7-testing.yml` выполняет функциональный набор и нагрузку в Windows без GUI, затем загружает результаты даже при ошибках. GUI требует локального интерактивного рабочего стола. При обнаружении дефектов сборка получает неуспешный статус; результаты доступны в артефакте `lab7-results`.
