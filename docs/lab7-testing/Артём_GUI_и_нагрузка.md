# Лаб7. Подробный разбор для Артёма

GUI-тесты и нагрузочное тестирование TMS: теория, файлы, весь основной код и подготовка к защите.

Разбор относится к коду лабораторной из коммита c0e51e2. Артёму по распределению ролей достались GUI и нагрузка. Внешние классы TMS ниже разобраны только в объёме, необходимом для понимания его тестов. Исходники программы и тестов при подготовке этого материала не менялись.

## 1. За что отвечает Артём и где лежат файлы

GUI-часть отвечает на вопрос: может ли пользователь выполнить действие через окно и получить правильный результат? Нагрузочная часть отвечает на другой вопрос: как быстро и без ошибок выполняются многократные операции с данными, в том числе при одновременной работе нескольких исполнителей?

| Файл от корня TMS | Назначение |
| --- | --- |
| tests/Lab7.GuiTests/DesktopTests.cs | Восемь методов GUI01–GUI08, подготовка приложения, поиск элементов, ожидания, снимки и очистка ресурсов. |
| tests/Lab7.GuiTests/AssemblyInfo.cs | Запрет параллельного запуска GUI-тестов в сборке. |
| tests/Lab7.GuiTests/Lab7.GuiTests.csproj | Платформа, xUnit, тестовый адаптер, FlaUI и ссылка на TMS. |
| tests/Lab7.LoadTests/Program.cs | Консольный нагрузочный стенд, 10 профилей, таймеры, статистика, проверки базы и экспорт. |
| tests/Lab7.LoadTests/Lab7.LoadTests.csproj | Настройки консольного проекта и ссылка на приложение. |
| packages.lock.json в каждой из двух папок | Зафиксированные прямые и транзитивные зависимости NuGet. |
| scripts/lab7/Run.ps1 и Summarize.ps1 | Общие для команды запуск наборов и сведение результатов. |
| docs/lab7-testing/evidence/gui и evidence/screenshots | Сохранённый GUI-прогон и 14 снимков для 13 проверок. |
| docs/lab7-testing/evidence/load | Исходные задержки measurements.csv и сводка summary.json. |

Отдельные снимки и временные базы при новом GUI-запуске создаются в artifacts/lab7/gui. Это рабочая папка, а доказательства сданной лабораторной лежат в docs/lab7-testing/evidence. Нагрузочный стенд записывает новые файлы в папку, переданную ему аргументом.

## 2. Теория GUI-тестирования

### Что именно проверяет GUI-тест

GUI означает графический пользовательский интерфейс: окно, вкладки, поля, списки, кнопки и сообщения. Функциональный GUI-тест выполняет действия через элементы окна и проверяет последствия. Например: ввёл имя, нажал регистрацию, убедился, что игрок появился с рейтингом 1000.

В наших тестах действие выполняется через окно, а результат проверяется и в интерфейсе, и через репозиторий SQLite. Такая проверка проходит через несколько слоёв: GUI-тест → UI Automation → окно WPF → команда MainViewModel → сервис → репозиторий → SQLite. Для подготовки части сценариев данные добавляются напрямую через сервисы: это сокращает подготовку и позволяет сосредоточиться на конкретном действии в окне.

Для сравнения: Unit проверяет небольшую функцию отдельно; интеграционный тест — взаимодействие компонентов, например сервиса и базы; BDD описывает поведение понятным сценарием Given–When–Then. GUI проверяет доступность поведения через окно. Нагрузка относится к характеристикам работы при многократных действиях. Эти подходы дополняют друг друга, поэтому успешная проверка одного уровня не заменяет остальные.

Это не unit-тест: запускается отдельное приложение и участвуют несколько компонентов. Это также не попиксельное сравнение внешнего вида. Снимки сохраняются как подтверждение; проверок цвета, шрифта, совпадения изображения с эталоном и всех вариантов размера окна здесь нет.

### Как FlaUI видит окно

Windows UI Automation предоставляет дерево элементов интерфейса и их свойства. Элемент можно найти по типу, имени или AutomationId. Управление выполняется через поддерживаемые элементом действия, которые называются control patterns. Например, Invoke вызывает действие кнопки, SelectionItem выбирает элемент. Это стандартный механизм Windows [1].

FlaUI — библиотека C#, которая упрощает работу с этим механизмом. В проекте выбран UIA3 — вариант доступа к UI Automation через COM. Поддержка UIA3 и работа с WPF описаны в документации FlaUI [2]. Сам тест использует объекты Window, Button, TextBox и ComboBox.

Button.Invoke() вызывает кнопку через автоматизацию, а присваивание AsTextBox().Text меняет значение поля. Это не обязательно физическое нажатие мышью и не имитация каждого символа клавиатуры. В OpenMatch используется именно Click(): выбор ячейки матрицы связан с взаимодействием через экран.

### Arrange–Act–Assert и проверяемый результат

Arrange — подготовить условия. Act — выполнить действие. Assert — проверить факт. В GUI06 подготовкой служит турнир с одним матчем, действием — ввод неправильного счёта и нажатие сохранения, проверками — текст ошибки, состояние Scheduled и рейтинги 1000.

Assert — утверждение, которое должно быть истинным. Если оно неверно, xUnit завершает текущую проверку ошибкой. Assert.Equal сравнивает значения; Single требует ровно один элемент; Empty — пустую коллекцию; True — истинное условие; All проверяет каждый элемент; Contains — наличие текста или подходящего элемента.

### Положительные и отрицательные сценарии

Положительный сценарий использует допустимые данные: создание турнира или счёт 3:1. Отрицательный проверяет отказ на недопустимые данные: повторное имя, пустое название, отрицательный счёт, ничья или текст. Для отрицательного теста появление ожидаемого сообщения об ошибке является успешным результатом.

Проверить только наличие диалога мало: программа могла показать ошибку после частичного изменения данных. Поэтому GUI06 дополнительно читает матч и рейтинги из SQLite. Это проверка того, что отказ не оставил нежелательных последствий.

Ожидаемый результат служит тестовым оракулом — правилом, по которому мы решаем, верна ли работа программы. В этой части это конкретный текст, число записей, рейтинг или состояние матча. Mock заменяет зависимость и обычно помогает проверить обращения к ней; stub выдаёт заранее заданные ответы. Здесь репозиторий не заменён: он работает с SQLite. SeedMatch создаёт тестовые данные, а не мок базы.

### Изоляция, ожидания и нестабильные тесты

Изоляция означает, что одна проверка не зависит от того, запускались ли другие. Для каждого тестового случая создаются собственные каталог приложения и база. Не требуется заранее открыть определённый турнир или сохранить данные предыдущим тестом.

Окно обновляется не мгновенно: запускается процесс, загружаются данные, выполняется команда. Тест должен дождаться нужного состояния. Если продолжить сразу после клика, иногда можно прочитать старые данные. Такие зависящие от времени ошибки часто называют flaky: один и тот же тест то проходит, то падает без изменения программы.

WaitFor повторно проверяет конкретное условие, а не ждёт одинаково долго после каждого действия. Разблокированный рабочий стол, отсутствие вмешательства пользователя и последовательный запуск GUI помогают уменьшить нестабильность.

## 3. Настройки GUI-проекта и xUnit

### Lab7.GuiTests.csproj

Исходник: `tests/Lab7.GuiTests/Lab7.GuiTests.csproj`, строки 1–19.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <OutputType>Exe</OutputType>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <IsTestProject>true</IsTestProject>
    <IsPackable>false</IsPackable>
    <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="xunit.v3" Version="3.2.2" />
    <PackageReference Include="xunit.runner.visualstudio" Version="3.1.5" PrivateAssets="all" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
    <PackageReference Include="FlaUI.UIA3" Version="5.0.0" />
    <ProjectReference Include="../../src/TournamentApp/TournamentApp.csproj" />
    <Using Include="Xunit" />
  </ItemGroup>
</Project>
```

TargetFramework net10.0-windows — проект собирается для .NET 10 и Windows. OutputType Exe — получается исполняемая сборка; такой формат используется здесь с xUnit v3. Nullable enable включает проверки возможного null на этапе компиляции. ImplicitUsings enable автоматически добавляет стандартные пространства имён, поэтому не все using видны в файле.

IsTestProject отмечает проект как тестовый; IsPackable=false запрещает считать его обычным пакетом для публикации. RestorePackagesWithLockFile сохраняет точные зависимости в packages.lock.json. ProjectReference подключает исходный проект TMS, чтобы тест использовал его модели, сервисы и репозиторий.

xunit.v3 3.2.2 предоставляет атрибуты и Assert. xunit.runner.visualstudio 3.1.5 вместе с Microsoft.NET.Test.Sdk 17.14.1 позволяет запускать тесты командой dotnet test и получать TRX. PrivateAssets=all относится к распространению зависимости адаптера: она не должна передаваться потребителям проекта. FlaUI.UIA3 5.0.0 даёт управление Windows-интерфейсом. Using Include="Xunit" делает Xunit доступным в исходниках без отдельного using Xunit в DesktopTests.cs.

### AssemblyInfo.cs

Исходник: `tests/Lab7.GuiTests/AssemblyInfo.cs`, строки 1–3.

```csharp
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]
```

Атрибут assembly действует на всю тестовую сборку. DisableTestParallelization=true запрещает xUnit параллельно выполнять её GUI-проверки. Иначе несколько окон и кликов могли бы мешать друг другу. Это не запрещает параллельную нагрузку в другом консольном проекте: там несколько исполнителей создаются специально внутри Run.

### Fact, Theory, InlineData, Trait и жизненный цикл

[Fact] — проверка без параметров. [Theory] — проверка с наборами данных. Каждый [InlineData(...)] задаёт один набор аргументов метода. [Trait("Category", "GUI")] помечает тесты категорией, по которой можно фильтровать запуск. Эти средства относятся к xUnit, а действия в окне выполняет FlaUI [3].

xUnit создаёт новый экземпляр DesktopTests для каждого выполняемого тестового случая, а затем вызывает Dispose у экземпляра, реализующего IDisposable. Поэтому конструктор — общая подготовка, а Dispose — общее завершение каждого случая. Это не один общий объект на всю серию [4].

В классе восемь тестовых методов. GUI02 имеет три набора данных, GUI06 — четыре; остальные шесть методов выполняются по одному разу. Получается 1 + 3 + 1 + 1 + 1 + 4 + 1 + 1 = 13 проверок. GUI07 делает два снимка, поэтому сохранённых изображений 14.

### packages.lock.json

Lock-файл содержит список зависимостей для целевой платформы, тип зависимости Direct или Transitive, требуемые и разрешённые версии, зависимости пакетов и contentHash. Direct — пакет указан в проекте, Transitive — пришёл через другой пакет или проект. Файл формируется NuGet; вручную переписывать хеши и версии при объяснении лабораторной не нужно. Run.ps1 использует restore --locked-mode: восстановление должно соответствовать этому файлу.

## 4. DesktopTests.cs: поля и подготовка

### Пространства имён и объявление класса, строки 1–20

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 1–20.

```csharp
using System.Diagnostics;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using Microsoft.Data.Sqlite;
using TournamentApp.Core;
using TournamentApp.Data;

namespace Lab7.GuiTests;

[Trait("Category", "GUI")]
public sealed class DesktopTests : IDisposable
{
    private readonly string _runDirectory;
    private readonly string _evidenceDirectory;
    private readonly UIA3Automation _automation = new();
    private readonly TournamentRepository _repo;
    private Application? _application;
    private Window? _window;
```

System.Diagnostics нужен для ProcessStartInfo и Stopwatch. FlaUI.Core содержит Application, AutomationElements — классы элементов окна, Definitions — ControlType, UIA3 — механизм автоматизации. Microsoft.Data.Sqlite нужен для освобождения пула соединений. TournamentApp.Core и Data предоставляют типы TMS и доступ к базе.

namespace отделяет код GUI-тестов от остальных частей решения. public делает класс доступным тестовому механизму; sealed запрещает наследоваться от этого класса. IDisposable означает, что класс умеет освобождать использованные ресурсы.

| Поле | Что хранит |
| --- | --- |
| _runDirectory | Уникальную папку конкретного случая с копией приложения и новой базой. |
| _evidenceDirectory | Общую папку новых GUI-снимков artifacts/lab7/gui. |
| _automation | Объект UIA3Automation для доступа к дереву окна. |
| _repo | Репозиторий тестового процесса, читающий ту же отдельную базу, с которой работает запущенное приложение. |
| _application | Дескриптор запущенного приложения FlaUI; до Start равен null. |
| _window | Найденное главное окно; до запуска тоже может быть null. |

readonly означает, что ссылку поля можно присвоить при инициализации или в конструкторе, а затем нельзя заменить. Это не делает сам объект неизменяемым. Знак ? у Application? и Window? допускает отсутствие значения.

### Конструктор DesktopTests, строки 22–38

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 22–38.

```csharp
public DesktopTests()
{
    var root = new DirectoryInfo(AppContext.BaseDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "TournamentApp.sln"))) root = root.Parent;
    if (root is null) throw new DirectoryNotFoundException("Корень репозитория TMS не найден");
    _evidenceDirectory = Path.Combine(root.FullName, "artifacts", "lab7", "gui");
    _runDirectory = Path.Combine(_evidenceDirectory, "runs", Guid.NewGuid().ToString("N"));
    var source = Path.Combine(root.FullName, "src", "TournamentApp", "bin", "Release", "net10.0-windows");
    foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
    {
        if (Path.GetFileName(file).StartsWith("tournaments.db", StringComparison.OrdinalIgnoreCase)) continue;
        var target = Path.Combine(_runDirectory, Path.GetRelativePath(source, file));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(file, target);
    }
    _repo = new TournamentRepository(new Db(Path.Combine(_runDirectory, "tournaments.db")));
}
```

1. AppContext.BaseDirectory — каталог, из которого выполняется тестовая сборка. Код поднимается по родительским папкам, пока не найдёт TournamentApp.sln. Это позволяет запускать тест из собранной папки, не зашивая полный путь компьютера.

2. Если корень не найден, возникает DirectoryNotFoundException. Продолжать с неверными путями нельзя. Path.Combine соединяет части пути, а не вручную склеивает их через слеши.

3. Guid.NewGuid().ToString("N") даёт уникальное имя без дефисов. Два запуска не используют одну папку и не перезаписывают базы друг друга.

4. Приложение берётся из bin/Release/net10.0-windows и копируется вместе с зависимостями. Файлы, начинающиеся с tournaments.db, пропускаются: сюда входят основная база и её служебные варианты. Пользовательская база не попадает в тест.

5. Path.GetRelativePath сохраняет структуру подпапок. Directory.CreateDirectory создаёт нужный каталог, File.Copy копирует файл. После копирования создаются Db и TournamentRepository для tournaments.db внутри уникальной папки. Db создаёт схему, если её ещё нет.

Здесь важно собирать GUI-проект с -c Release: конструктор ищет приложение именно в Release. Очистка после теста закрывает процессы и соединения, но не удаляет _runDirectory. Папка остаётся для разбора запуска.

## 5. Все GUI-тесты: что делает каждая строка по смыслу

### GUI01. Пять вкладок, строки 40–52

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 40–52.

```csharp
[Fact]
public void GUI01_MainWindowExposesFiveWorkingTabs()
{
    Start();
    var tabs = Window.FindAllDescendants(cf => cf.ByControlType(ControlType.TabItem));
    Assert.Equal(5, tabs.Length);
    foreach (var title in new[] { "Турниры", "Игроки", "Команды", "Участники турнира", "Сетка и результаты" })
    {
        SelectTab(title);
        Assert.True(tabs.Single(t => t.Name.Contains(title)).Patterns.SelectionItem.Pattern.IsSelected.Value);
    }
    Snapshot("GUI01-navigation");
}
```

Start запускает приложение и ждёт готовности окна. FindAllDescendants ищет в дереве все TabItem. Assert.Equal(5, tabs.Length) проверяет количество. Цикл проходит пять известных названий. SelectTab выбирает вкладку, а IsSelected подтверждает, что выбрана именно она. Snapshot сохраняет снимок навигации. Этот тест проверяет доступность вкладок, а не все операции внутри каждой вкладки.

### GUI02. Создание турнира в трёх форматах, строки 54–70

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 54–70.

```csharp
[Theory]
[InlineData(0, TournamentFormat.SingleElimination)]
[InlineData(1, TournamentFormat.DoubleElimination)]
[InlineData(2, TournamentFormat.RoundRobin)]
public void GUI02_CreateTournamentPersistsSelectedFormat(int index, TournamentFormat expected)
{
    Start();
    var form = Group("Создание нового турнира");
    form.FindFirstDescendant(cf => cf.ByControlType(ControlType.Edit))!.AsTextBox().Text = "GUI Кубок";
    form.FindAllDescendants(cf => cf.ByControlType(ControlType.ComboBox))[0].AsComboBox().Select(index);
    Button("Создать турнир").Invoke();
    WaitFor(() => _repo.GetAllTournaments().Count == 1);
    var tournament = Assert.Single(_repo.GetAllTournaments());
    Assert.Equal("GUI Кубок", tournament.Name);
    Assert.Equal(expected, tournament.Format);
    Snapshot($"GUI02-format-{index}");
}
```

InlineData связывает индекс списка 0/1/2 с ожидаемым перечислением TournamentFormat. В группе создания турнира находится поле Edit, ему задаётся GUI Кубок. Из первого ComboBox выбирается нужный индекс. Invoke вызывает кнопку создания. WaitFor ждёт появления записи, затем Assert.Single требует ровно один турнир. Проверяются его название и формат. Получаются три независимых запуска, каждый со своей базой.

Здесь проверяется соответствие индекса пункта формату, который реально сохранился. Если интерфейс показывает один вариант, а в базу записывает другой, Assert.Equal(expected, tournament.Format) обнаружит расхождение.

### GUI03. Регистрация и Trim, строки 72–84

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 72–84.

```csharp
[Fact]
public void GUI03_RegisterPlayerTrimsNameAndPersistsRating()
{
    Start();
    SelectTab("Игроки");
    Group("Регистрация игрока").FindFirstDescendant(cf => cf.ByControlType(ControlType.Edit))!.AsTextBox().Text = "  GUI Игрок  ";
    Button("Зарегистрировать").Invoke();
    WaitFor(() => _repo.GetAllPlayers().Count == 1);
    var player = Assert.Single(_repo.GetAllPlayers());
    Assert.Equal("GUI Игрок", player.Name);
    Assert.Equal(1000, player.Rating);
    Snapshot("GUI03-registration");
}
```

Тест открывает вкладку Игроки, находит форму регистрации, вводит имя с внешними пробелами и вызывает регистрацию. После появления записи Assert.Single исключает лишние записи. Сравнение имени подтверждает удаление внешних пробелов; сравнение рейтинга — начальное значение 1000. Затем делается снимок. Внутренние пробелы, все длины имён и все варианты Unicode этим конкретным методом не перебираются.

### GUI04. Дубликат игрока, строки 86–96

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 86–96.

```csharp
[Fact]
public void GUI04_DuplicatePlayerDisplaysValidationDialog()
{
    _repo.AddPlayer("GUI Игрок");
    Start();
    SelectTab("Игроки");
    Group("Регистрация игрока").FindFirstDescendant(cf => cf.ByControlType(ControlType.Edit))!.AsTextBox().Text = "GUI Игрок";
    Button("Зарегистрировать").Invoke();
    AssertValidation("уже зарегистрирован", "GUI04-duplicate");
    Assert.Single(_repo.GetAllPlayers());
}
```

В Arrange игрок GUI Игрок добавляется через _repo до запуска окна. В Act такое же имя вводится в форму. AssertValidation должен найти сообщение с фрагментом «уже зарегистрирован» и закрыть диалог. Последний Assert.Single подтверждает, что повторная регистрация не создала вторую запись. Подготовка напрямую через репозиторий здесь намеренна: проверяется реакция формы на уже существующего игрока.

### GUI05. Пустое название, строки 98–106

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 98–106.

```csharp
[Fact]
public void GUI05_EmptyTournamentDisplaysValidationDialog()
{
    Start();
    Group("Создание нового турнира").FindFirstDescendant(cf => cf.ByControlType(ControlType.Edit))!.AsTextBox().Text = "   ";
    Button("Создать турнир").Invoke();
    AssertValidation("Не указано обязательное", "GUI05-empty");
    Assert.Empty(_repo.GetAllTournaments());
}
```

В поле названия вводятся три пробела. Для пользователя поле выглядит пустым после удаления внешних пробелов. Нажатие создания должно вызвать сообщение «Не указано обязательное». Assert.Empty требует, чтобы в базе не было турниров. Успешный отрицательный тест означает, что приложение правильно отказалось создавать запись.

### GUI06. Некорректный счёт, строки 108–123

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 108–123.

```csharp
[Theory]
[InlineData("-1", "2", "отрицательным")]
[InlineData("2", "-1", "отрицательным")]
[InlineData("2", "2", "Ничья невозможна")]
[InlineData("abc", "2", "двумя целыми числами")]
public void GUI06_InvalidScoreDoesNotChangeDatabase(string a, string b, string error)
{
    var match = SeedMatch();
    Start();
    OpenMatch();
    SetScore(a, b);
    Button("Сохранить результат").Invoke();
    AssertValidation(error, $"GUI06-{a}-{b}");
    Assert.Equal(MatchState.Scheduled, _repo.GetMatch(match.Id).State);
    Assert.All(_repo.GetAllPlayers(), p => Assert.Equal(1000, p.Rating));
}
```

SeedMatch создаёт круговой турнир на двух игроков с одним доступным матчем. Start открывает приложение; OpenMatch выбирает турнир и ячейку; SetScore заполняет A и B. После нажатия сохранения AssertValidation проверяет ожидаемый фрагмент текста ошибки.

| Набор A / B | Какое правило проверяется |
| --- | --- |
| -1 / 2 | Счёт A не может быть отрицательным. |
| 2 / -1 | Счёт B не может быть отрицательным. |
| 2 / 2 | Ничья запрещена текущей формой результата. |
| abc / 2 | В обоих полях должны быть целые числа. |

После диалога тест снова читает матч и игроков. Scheduled означает, что матч по-прежнему ожидает результат. Рейтинг каждого игрока должен остаться 1000. Проверка не ограничивается текстом сообщения: она обнаружит побочное начисление рейтинга при отказе. Из-за четырёх InlineData этот метод даёт четыре тестовых случая.

GUI06 проходит, хотя в функциональном наборе остаётся дефект NormalizeScore. Причина видна в MainViewModel.SaveMatchResult: перед вызовом сервиса форма отдельно делает int.TryParse, проверяет отрицательные значения и равенство. Повреждённая строка вроде 3::1 передаётся в NormalizeScore напрямую другим тестом; это другая точка входа.

### GUI07. Запись результата, итоги и отмена, строки 125–144

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 125–144.

```csharp
[Fact]
public void GUI07_ResultShowsStandingsAndClearRestoresData()
{
    var match = SeedMatch();
    Start();
    OpenMatch();
    SetScore("3", "1");
    Button("Сохранить результат").Invoke();
    WaitFor(() => _repo.GetMatch(match.Id).State == MatchState.Finished);
    WaitFor(() => Window.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Any(e => e.Name.Contains("Турнир завершён")));
    Assert.Equal("3:1", _repo.GetMatch(match.Id).Score);
    Assert.Equal(new[] { 975, 1025 }, _repo.GetAllPlayers().Select(p => p.Rating).Order());
    Assert.Contains(Window.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)), e => e.Name.Contains("1-е место"));
    Snapshot("GUI07-finished-standings");
    OpenMatch(false);
    Button("Отменить / Очистить результат").Invoke();
    WaitFor(() => _repo.GetMatch(match.Id).State == MatchState.Scheduled);
    Assert.All(_repo.GetAllPlayers(), p => Assert.Equal(1000, p.Rating));
    Snapshot("GUI07-cleared");
}
```

После подготовки одного матча вводится 3 и 1. Тест ждёт Finished в базе и текст «Турнир завершён» в окне. Затем проверяет сохранённый счёт 3:1, рейтинги 975 и 1025 и наличие надписи «1-е место». Order сортирует рейтинги перед сравнением, поэтому проверка не зависит от порядка игроков в списке.

Это не проверка всех строк итоговой таблицы: код явно проверяет наличие первого места, а не полную последовательность мест и участников. Снимок показывает экран для дальнейшего просмотра.

OpenMatch(false) открывает уже выбранный матч без повторного выбора турнира и вкладки. Кнопка отмены вызывает очистку. Тест ждёт Scheduled и проверяет возврат обоих рейтингов к 1000. Сохраняются два снимка: до отмены и после неё. Через один сценарий проверяется обратимость записи результата.

### GUI08. Сброс формы, строки 146–158

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 146–158.

```csharp
[Fact]
public void GUI08_ResetFormDoesNotSaveTypedScore()
{
    var match = SeedMatch();
    Start();
    OpenMatch();
    SetScore("9", "2");
    Button("Сбросить форму").Invoke();
    WaitFor(() => Window.FindFirstDescendant(cf => cf.ByAutomationId("ScoreA"))!.AsTextBox().Text == "");
    Assert.Equal("", Window.FindFirstDescendant(cf => cf.ByAutomationId("ScoreB"))!.AsTextBox().Text);
    Assert.Equal(MatchState.Scheduled, _repo.GetMatch(match.Id).State);
    Snapshot("GUI08-reset");
}
```

Здесь значения 9 и 2 только введены, но не сохранены. После «Сбросить форму» тест ждёт, пока ScoreA станет пустым, проверяет пустой ScoreB и Scheduled в базе. Это отличается от GUI07: сброс формы удаляет несохранённый ввод, отмена результата меняет уже сохранённые данные.

Предел этой проверки: код не сравнивает все поля строки matches и все рейтинги с полным снимком базы. Он проверяет два поля ввода и состояние матча. На защите нужно описывать именно эти утверждения, а не приписывать методу полный контроль всех данных.

## 6. Вспомогательные методы GUI

### Window, Start, SelectTab, Group и Button, строки 160–177

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 160–177.

```csharp
private Window Window => _window ?? throw new InvalidOperationException("Приложение не запущено");

private void Start()
{
    _application = Application.Launch(new ProcessStartInfo(Path.Combine(_runDirectory, "TournamentApp.exe")) { WorkingDirectory = _runDirectory });
    _window = _application.GetMainWindow(_automation, TimeSpan.FromSeconds(20));
    Assert.NotNull(_window);
    WaitFor(() => Window.FindAllDescendants(cf => cf.ByControlType(ControlType.TabItem)).Length == 5);
}

private void SelectTab(string title) => Window.FindAllDescendants(cf => cf.ByControlType(ControlType.TabItem))
    .Single(t => t.Name.Contains(title)).AsTabItem().Select();

private AutomationElement Group(string title) => Window.FindFirstDescendant(cf => cf.ByControlType(ControlType.Group).And(cf.ByName(title)))
    ?? throw new InvalidOperationException($"Группа {title} не найдена");

private Button Button(string text) => Window.FindAllDescendants(cf => cf.ByControlType(ControlType.Button))
    .Single(b => b.Name.Contains(text)).AsButton();
```

Свойство Window возвращает _window. Оператор ?? означает «если слева null, использовать правую часть». Здесь справа throw: попытка работать до Start приводит к понятной ошибке, а не к неясному NullReferenceException.

Start формирует путь к скопированному TournamentApp.exe. WorkingDirectory задаёт рабочую папку процесса. GetMainWindow ждёт главное окно до 20 секунд; после этого отдельно ожидаются пять вкладок. Получение окна и готовность его содержимого — два разных шага.

SelectTab ищет элементы типа TabItem и выбирает единственный, в имени которого есть переданный текст. Group ищет первый элемент, одновременно имеющий нужный тип Group и точное имя ByName. Button ищет единственную кнопку по вхождению текста и преобразует общий AutomationElement к Button.

First/FindFirst берут первый найденный элемент; Single требует ровно один. Если изменятся подписи или появятся две подходящие кнопки, поиск может перестать работать. AutomationId обычно позволяет привязаться к устойчивому идентификатору, поэтому ScoreA и ScoreB ищутся по нему. Поиск по имени всё же полезен: он одновременно проверяет ожидаемую пользовательскую подпись.

### SeedMatch, строки 179–190

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 179–190.

```csharp
private Match SeedMatch()
{
    var tournament = _repo.CreateTournament("GUI Кубок", TournamentFormat.RoundRobin, ParticipantType.Player);
    var results = new MatchResultService(_repo);
    foreach (var name in new[] { "GUI A", "GUI B" })
    {
        var player = _repo.AddPlayer(name);
        results.AddParticipant(tournament.Id, ParticipantType.Player, player.Id);
    }
    results.RebuildBracket(tournament.Id);
    return Assert.Single(_repo.GetMatches(tournament.Id));
}
```

Создаётся RoundRobin-турнир для Player. Затем добавляются два игрока и два участника турнира: это разные сущности. Игрок — запись общего реестра, участник — запись участия в конкретном турнире. RebuildBracket создаёт матчи. Assert.Single подтверждает, что два игрока в круговом турнире дают один матч, и возвращает его объект.

Для тестов результата это короткий Arrange. Проверка всей регистрации через GUI в этот метод не входит: регистрация отдельно покрывается GUI03–GUI04.

### OpenMatch и SetScore, строки 192–211

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 192–211.

```csharp
private void OpenMatch(bool selectTournament = true)
{
    if (selectTournament)
    {
        SelectTab("Турниры");
        var item = Window.FindAllDescendants().First(e => e.ControlType is ControlType.ListItem or ControlType.DataItem);
        item.Patterns.SelectionItem.Pattern.Select();
        SelectTab("Сетка и результаты");
    }
    var cell = Window.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))
        .First(e => e.Name == "ввести результат" || e.Name == "3 : 1" || e.Name == "1 : 3");
    cell.Click();
    WaitFor(() => Button("Сохранить результат").IsEnabled);
}

private void SetScore(string a, string b)
{
    Window.FindFirstDescendant(cf => cf.ByAutomationId("ScoreA"))!.AsTextBox().Text = a;
    Window.FindFirstDescendant(cf => cf.ByAutomationId("ScoreB"))!.AsTextBox().Text = b;
}
```

Аргумент selectTournament по умолчанию true. При первом открытии выбирается первая строка ListItem или DataItem на вкладке Турниры, затем вкладка Сетка и результаты. В изолированной базе есть один нужный турнир, поэтому такой выбор подходит этому сценарию.

В матрице ищется текст «ввести результат» либо сохранённый счёт 3 : 1 / 1 : 3. Оба порядка возможны из-за положения пары в матрице. Click выбирает ячейку. Затем проверяется доступность кнопки сохранения. Метод рассчитан на текущую структуру окна и данные этих тестов; это не универсальный выбор любого матча по идентификатору.

SetScore находит поля по AutomationId ScoreA и ScoreB и присваивает им строки. Тип string позволяет проверить и числа, и неправильный текст abc. Знак ! после FindFirstDescendant подавляет предупреждение компилятора о null; он не создаёт элемент и не гарантирует его наличие во время запуска.

### AssertValidation и Snapshot, строки 213–223

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 213–223.

```csharp
private void AssertValidation(string expected, string evidence)
{
    Window? dialog = null;
    WaitFor(() => (dialog = Window.ModalWindows.FirstOrDefault(w => w.Title == "Ошибка ввода данных")) is not null);
    var text = string.Join(" ", dialog!.FindAllDescendants().Select(e => e.Name));
    Assert.Contains(expected, text);
    dialog.CaptureToFile(Path.Combine(_evidenceDirectory, evidence + ".png"));
    dialog.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button))!.AsButton().Invoke();
}

private void Snapshot(string name) => Window.CaptureToFile(Path.Combine(_evidenceDirectory, name + ".png"));
```

AssertValidation ожидает модальное окно с точным заголовком «Ошибка ввода данных». Модальное окно требует ответа пользователя и ограничивает работу с основным окном. Текст всех его потомков объединяется, чтобы найти нужный фрагмент независимо от конкретной вложенности элементов.

Assert.Contains проверяет ожидаемый текст, CaptureToFile сохраняет изображение, затем вызывается первая кнопка диалога — в текущем MessageBox это OK. Snapshot сохраняет главное окно. Файлы имеют имена сценариев: GUI04-duplicate.png, GUI07-cleared.png и другие.

### WaitFor, строки 225–235

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 225–235.

```csharp
private static void WaitFor(Func<bool> condition)
{
    var watch = Stopwatch.StartNew();
    Exception? last = null;
    while (watch.Elapsed < TimeSpan.FromSeconds(12))
    {
        try { if (condition()) return; } catch (Exception exception) { last = exception; }
        Thread.Sleep(100);
    }
    throw new TimeoutException("Ожидаемое состояние интерфейса не наступило", last);
}
```

Func<bool> — функция без аргументов, возвращающая истину или ложь. Вызов WaitFor(() => _repo.GetAllPlayers().Count == 1) передаёт условие «в базе появилась одна запись». Stopwatch измеряет прошедшее время. Пока не прошло 12 секунд, условие пробуется снова; при true метод сразу заканчивается.

Временное исключение при чтении элемента или базы сохраняется в last, после чего выполняется следующая попытка. Thread.Sleep(100) делает паузу примерно на 100 мс, чтобы не опрашивать окно непрерывно. Если условие не наступило, выбрасывается TimeoutException с последней внутренней ошибкой.

Здесь 12 секунд — бюджет повторных проверок, а не строгая отмена любой зависшей операции: один вызов condition сам может занять время. Кроме того, сохранение исключений до таймаута помогает пережить краткое отсутствие элемента, но иногда откладывает диагностику настоящей ошибки. Эти свойства нужно понимать при разборе нестабильного теста.

### Dispose, строки 237–248

Исходник: `tests/Lab7.GuiTests/DesktopTests.cs`, строки 237–248.

```csharp
public void Dispose()
{
    if (_application is not null)
    {
        try { if (!_application.HasExited) _application.Close(); } catch { }
        if (!_application.HasExited) _application.Kill();
        _application.Dispose();
    }
    _automation.Dispose();
    using var connection = new SqliteConnection($"Data Source={Path.Combine(_runDirectory, "tournaments.db")}");
    SqliteConnection.ClearPool(connection);
}
```

Если приложение существует и ещё работает, сначала запрашивается обычное закрытие. Ошибка Close перехватывается, после чего при необходимости процесс принудительно завершается Kill. Затем освобождаются объект Application и объект UIA3Automation.

Для пути отдельной базы создаётся SqliteConnection, и ClearPool очищает соответствующий пул. Это освобождение ресурсов соединений, а не удаление строк, базы или папки. using var гарантирует Dispose созданного соединения при выходе из метода.

## 7. Теория нагрузки и то, что измеряется в TMS

Нагрузочный тест многократно выполняет операции при заданной интенсивности или параллелизме. Он проверяет одновременно время ответа, ошибки и сохранность данных. У нас это собственный консольный C#-стенд над репозиторием и сервисом. Он не использует JMeter или NBomber и не создаёт нагрузку кликами по окну.

Одна измеренная операция — один вызов action внутри Run. В разных профилях это разная работа: чтение нескольких сущностей, добавление и перечитывание игрока, сохранение с отменой результата или перестроение всей сетки. Поэтому 1000 операций одного профиля и 1000 другого — не одинаковый объём работы.

### Основные термины

| Термин | Смысл в этой работе |
| --- | --- |
| Latency | Длительность одной операции action в миллисекундах, включая выполняемые внутри неё проверки. |
| Throughput | Число завершённых попыток action в секунду за общее время профиля. |
| Concurrency / workers | Количество одновременно работающих логических исполнителей. Здесь каждому назначена задача Task. |
| p50 | Граница для примерно 50% измеренных задержек по выбранному методу расчёта. |
| p95 / p99 | Границы для примерно 95% и 99% задержек; помогают увидеть медленные операции, которые скрывает среднее. |
| Max | Самая большая измеренная задержка. |
| Warm-up | Предварительные операции до измерений. Здесь выполнено 10 чтений списка игроков. |
| Integrity | Корректность структуры базы и связей, а также проверяемых бизнес-данных после нагрузки. |

Workers не равны гарантированному числу отдельных потоков ОС и тем более реальных пользователей. Task.Run использует планирование задач пула потоков. Код задаёт число исполнителей, а распределением по потокам управляет среда выполнения.

Стенд запускает следующую операцию исполнителя после окончания предыдущей. Здесь нет внешнего генератора, поддерживающего фиксированные запросы в секунду, нет имитации сетевых клиентов и пауз человеческого ввода. По сути это закрытый цикл нагрузки: скорость зависит от времени выполнения операций.

### SQLite, WAL и отдельные репозитории

SQLite — встроенная база в файле. В Db.Open включается journal_mode=WAL; ForeignKeys=true задаётся в строке соединения. WAL позволяет чтению и записи лучше сосуществовать, но одновременно в SQLite всё равно работает один писатель. Четыре пишущих исполнителя не превращают SQLite в базу с четырьмя одновременными транзакциями записи [5].

Для каждого исполнителя создаётся свой TournamentRepository и Db, указывающие на один файл. У репозитория есть изменяемое поле текущей транзакции: делить один такой объект между независимыми исполнителями было бы нежелательно. При этом отдельный репозиторий не означает одно постоянно открытое соединение на весь профиль: методы доступа в TMS открывают и освобождают соединения по своему жизненному циклу.

Транзакция объединяет изменения в одно подтверждаемое действие: Commit фиксирует их, выход без Commit приводит к откату в TransactionScope TMS. Это нужно, чтобы запись результата и пересчёт связанных данных не оставляли частично сохранённое состояние.

### Какие виды испытаний здесь есть

read-1/read-4/read-8 и write-4 — контрольные серии с фиксированным количеством операций. steady-read-8 и mixed-5 — работа по времени, по 10 секунд на исполнителя. rebuild-16/32/64 — оценка изменения времени при росте данных. Это короткие локальные проверки; стресс до отказа и многочасовая проверка стабильности не проводились.

Пороги p95 1000/3000/10 000 мс выбраны для этого учебного стенда. Это не требования преподавателя и не доказательство приемлемости программы для любого пользователя. Даже успешный профиль означает только выполнение его проверок на данном окружении и данных.

## 8. Lab7.LoadTests.csproj и запуск Program.cs

Исходник: `tests/Lab7.LoadTests/Lab7.LoadTests.csproj`, строки 1–12.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <OutputType>Exe</OutputType>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../../src/TournamentApp/TournamentApp.csproj" />
  </ItemGroup>
</Project>
```

Это исполняемый консольный проект, а не отдельная сборка xUnit: здесь нет IsTestProject и атрибутов Fact. TargetFramework совпадает с Windows-проектом TMS. ProjectReference даёт доступ к сервисам приложения и его зависимостям. Microsoft.Data.Sqlite используется через зависимости подключённого проекта; отдельного PackageReference в этом csproj нет.

Program.cs использует top-level statements: команды записаны прямо в файле, а класс Program и точку входа компилятор формирует сам. На верхнем уровне доступны args, await и return числового кода. await Run(...) означает, что следующий профиль начнётся после завершения текущего, хотя внутри профиля могут работать несколько задач.

## 9. Program.cs: подготовка данных, строки 1–28

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 1–28.

```csharp
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TournamentApp.Core;
using TournamentApp.Data;

var output = Path.GetFullPath(args.Length > 0 ? args[0] : "artifacts/lab7/load");
Directory.CreateDirectory(output);
var runId = Guid.NewGuid().ToString("N");
var database = Path.Combine(output, $"load-{runId}.db");
var repo = new TournamentRepository(new Db(database));
using (var transaction = repo.BeginTransaction())
{
    for (var i = 0; i < 1000; i++) repo.AddPlayer($"Нагрузка {i:D4}");
    transaction.Commit();
}
var results = new MatchResultService(repo);
var tournament = repo.CreateTournament("Нагрузка RR32", TournamentFormat.RoundRobin, ParticipantType.Player);
foreach (var player in repo.GetAllPlayers().Take(32)) results.AddParticipant(tournament.Id, ParticipantType.Player, player.Id);
results.RebuildBracket(tournament.Id);
var matches = repo.GetMatches(tournament.Id);
Require(matches.Count == 496, "Неверное количество матчей RR32");
for (var i = 0; i < 10; i++) repo.GetAllPlayers();
var measurements = new ConcurrentBag<Measurement>();
var profiles = new List<Profile>();
```

System.Collections.Concurrent предоставляет ConcurrentBag; Diagnostics — Stopwatch; Globalization — CultureInfo; Text и Text.Json нужны для UTF-8 и JSON. Core и Data подключают типы приложения. using Microsoft.Data.Sqlite используется в конце для очистки пулов.

args[0] — необязательная папка результатов. Если её нет, берётся artifacts/lab7/load. Path.GetFullPath делает путь абсолютным. Guid создаёт runId, а имя load-{runId}.db отделяет базу текущего прогона от других.

В одной транзакции создаются 1000 игроков. Формат i:D4 дополняет номер нулями: 0000, 0001 и т.д. После Commit создаётся RoundRobin-турнир с первыми 32 игроками. RebuildBracket строит сетку, затем Require проверяет 496 матчей: 32 × 31 / 2 = 496. Формула считает все неупорядоченные пары без игры с самим собой.

Десять чтений списка выполняются до измеряемых профилей. Это частичный прогрев чтения, но не прогрев каждого возможного пути записи и генерации. Измерения хранятся в общей ConcurrentBag, а итоговые профили — в List. Список меняется главным потоком последовательно после await Run; отдельные измерения добавляют многие исполнители, поэтому для них нужна потокобезопасная коллекция.

## 10. Все нагрузочные профили

### read-1, read-4, read-8: строки 30–40

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 30–40.

```csharp
foreach (var workers in new[] { 1, 4, 8 })
{
    var repositories = Enumerable.Range(0, workers).Select(_ => new TournamentRepository(new Db(database))).ToArray();
    profiles.Add(await Run($"read-{workers}", workers, 150, 1000, (worker, operation) =>
    {
        var current = repositories[worker];
        Require(current.GetAllPlayers().Count == 1000, "Потерян игрок при чтении");
        Require(current.GetParticipants(tournament.Id).Count == 32, "Потерян участник");
        Require(current.GetMatch(matches[operation % matches.Count].Id).TournamentId == tournament.Id, "Чужой матч");
    }));
}
```

Цикл запускает три профиля: один, четыре и восемь исполнителей. Каждому создаётся свой репозиторий. Run получает 150 операций на исполнителя и ориентир p95=1000 мс. Всего это 150, 600 и 1200 измеренных операций соответственно.

Операция читает 1000 игроков, 32 участников и один матч. Проверяются количество записей и принадлежность матча нужному турниру. operation % matches.Count выбирает индекс по кругу: после последнего снова используется первый. Это одна составная операция, а не один SQL-запрос.

### write-4: строки 42–49

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 42–49.

```csharp
var writers = Enumerable.Range(0, 4).Select(_ => new TournamentRepository(new Db(database))).ToArray();
profiles.Add(await Run("write-4", 4, 50, 3000, (worker, operation) =>
{
    var name = $"Запись {worker}-{operation}";
    var player = writers[worker].AddPlayer(name);
    Require(writers[worker].GetPlayer(player.Id).Name == name, "Запись не сохранилась");
}));
Require(repo.GetAllPlayers().Count == 1200, "Количество игроков после параллельной записи не равно 1200");
```

Четыре исполнителя добавляют по 50 игроков. Имя включает номер исполнителя и операции, поэтому данные разных задач не должны конфликтовать. После AddPlayer запись перечитывается по Id и сравнивается имя. По завершении всех исполнителей проверяется ровно 1200 игроков: исходные 1000 плюс 4 × 50.

Таймер охватывает и добавление, и перечитывание. Ориентир p95 — 3000 мс. Общая проверка количества находится после Run: если она не выполнится, весь стенд завершится исключением до записи итогового summary.json.

### result-save-clear: строки 51–59

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 51–59.

```csharp
profiles.Add(await Run("result-save-clear", 1, 40, 3000, (_, operation) =>
{
    var match = repo.GetMatch(matches[operation].Id);
    results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
    Require(repo.GetMatch(match.Id).State == MatchState.Finished, "Результат не записан");
    results.ClearResult(match.Id);
    Require(repo.GetMatch(match.Id).State == MatchState.Scheduled, "Результат не отменён");
}));
Require(repo.GetAllPlayers().Sum(p => p.Rating) == 1_200_000, "Сумма рейтингов изменилась после отмены");
```

Один исполнитель выполняет 40 операций. На каждой выбирается следующий из подготовленных матчей, явно назначаются победитель A и проигравший B, сохраняется 3:1, проверяется Finished, затем результат очищается и проверяется Scheduled.

Знак ! у PlayerAId! подавляет предупреждение о null, а .Value извлекает число из nullable-идентификатора. В круговом турнире на 32 участника оба слота уже заполнены. Если это условие нарушено, вызов может завершиться ошибкой и измерение будет отмечено неуспешным.

После серии сумма рейтингов должна быть 1 200 000: каждый из 1200 игроков должен в итоге сохранить начальный рейтинг 1000. Само равенство суммы ещё не доказывает правильность каждого отдельного рейтинга; этот профиль дополнительно проверяет состояния матчей, а поигровые значения подробно проверяются другими тестами.

### steady-read-8: строки 61–67

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 61–67.

```csharp
var steadyReaders = Enumerable.Range(0, 8).Select(_ => new TournamentRepository(new Db(database))).ToArray();
profiles.Add(await Run("steady-read-8", 8, 0, 1000, (worker, operation) =>
{
    Require(steadyReaders[worker].GetAllPlayers().Count == 1200, "Нарушена полнота реестра");
    Require(steadyReaders[worker].GetParticipants(tournament.Id).Count == 32, "Потерян участник");
    Require(steadyReaders[worker].GetMatch(matches[operation % matches.Count].Id).TournamentId == tournament.Id, "Чужой матч");
}, 10));
```

Восемь исполнителей работают по времени. operationsPerWorker=0 здесь не означает ноль действий: durationSeconds=10 переключает цикл Run в режим длительности. Пока не истекло 10 секунд каждого исполнителя, тот повторяет чтение 1200 игроков, 32 участников и матча. Фактическое число операций зависит от компьютера.

### mixed-5: строки 69–86

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 69–86.

```csharp
var mixedRepositories = Enumerable.Range(0, 5).Select(_ => new TournamentRepository(new Db(database))).ToArray();
var mixedResults = new MatchResultService(mixedRepositories[0]);
profiles.Add(await Run("mixed-5", 5, 0, 3000, (worker, operation) =>
{
    if (worker == 0)
    {
        var match = mixedRepositories[0].GetMatch(matches[0].Id);
        mixedResults.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        mixedResults.ClearResult(match.Id);
    }
    else
    {
        Require(mixedRepositories[worker].GetAllPlayers().Count == 1200, "Потеря данных при смешанной нагрузке");
        Require(mixedRepositories[worker].GetMatch(matches[operation % matches.Count].Id).TournamentId == tournament.Id, "Чужой матч");
    }
}, 10));
Require(repo.GetAllPlayers().Sum(p => p.Rating) == 1_200_000, "Смешанная нагрузка изменила сумму рейтингов");
Require(repo.GetMatches(tournament.Id).All(m => m.State == MatchState.Scheduled), "После смешанной нагрузки остался результат");
```

Создаются пять исполнителей с отдельными репозиториями. Worker 0 — единственный писатель: он сохраняет и отменяет результат одного матча. Workers 1–4 читают список игроков и матчи в той же базе. Так проверяется совместная работа чтения и записи, а не столкновение нескольких писателей в этом конкретном профиле.

В отличие от result-save-clear, внутри пишущей ветви mixed-5 нет отдельного Require после каждого RecordResult и ClearResult. Здесь контролируются исключения этих вызовов, а после профиля — сумма рейтингов и то, что все матчи Scheduled. Читающие ветви проверяют 1200 записей и принадлежность матча.

Все задачи используют базу одного турнира. Операции записи внутри сервиса выполняют SQL-транзакции. При ошибке action она попадёт в измерение, а Run продолжит собирать остальные попытки. В конце ошибки сделают профиль неуспешным.

### rebuild-16, rebuild-32, rebuild-64: строки 88–97

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 88–97.

```csharp
foreach (var size in new[] { 16, 32, 64 })
{
    var scaleTournament = repo.CreateTournament($"Масштаб {size}", TournamentFormat.RoundRobin, ParticipantType.Player);
    foreach (var player in repo.GetAllPlayers().Take(size)) results.AddParticipant(scaleTournament.Id, ParticipantType.Player, player.Id);
    profiles.Add(await Run($"rebuild-{size}", 1, 5, 10000, (_, _) =>
    {
        results.RebuildBracket(scaleTournament.Id);
        Require(repo.GetMatches(scaleTournament.Id).Count == size * (size - 1) / 2, "Неполная круговая сетка");
    }));
}
```

Для каждого размера создаётся отдельный турнир. В него добавляются 16, 32 или 64 игрока, затем пять раз перестраивается сетка. Ожидаемые числа матчей: 120, 496 и 2016. Один исполнитель и пять повторов позволяют сравнить рост времени при увеличении числа пар.

Измерение включает RebuildBracket и последующее чтение матчей с проверкой количества. В подготовку профиля до таймера входят создание самого турнира и добавление участников. Генератор круговой сетки должен сформировать n(n−1)/2 пар, поэтому объём результата растёт квадратично с числом участников.

### Контроль целостности после нагрузки: строки 99–108

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 99–108.

```csharp
using (var connection = new Db(database).Open())
using (var command = connection.CreateCommand())
{
    command.CommandText = "PRAGMA integrity_check";
    Require((string?)command.ExecuteScalar() == "ok", "Нарушена целостность SQLite");
    command.CommandText = "PRAGMA foreign_key_check";
    using var reader = command.ExecuteReader();
    Require(!reader.Read(), "Нарушены внешние ключи");
}
```

integrity_check проверяет внутреннюю согласованность базы и должен вернуть строку ok. foreign_key_check возвращает строки нарушений внешних ключей; поэтому !reader.Read() означает отсутствие таких строк. Эти проверки дополняют друг друга: integrity_check не заменяет проверку внешних ключей [6].

Проверки структуры базы не заменяют бизнес-утверждения о количестве игроков, рейтингах и состояниях матчей. Все они нужны, потому что файл может быть технически целым, но содержать неправильный результат матча.

## 11. Главный метод Run: как создаётся параллельная нагрузка

### Сигнатура и старт задач: строки 128–135

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 128–135.

```csharp
async Task<Profile> Run(string name, int workers, int operationsPerWorker, double limitP95, Action<int, int> action, int durationSeconds = 0)
{
    var samples = new ConcurrentBag<Measurement>();
    var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var tasks = Enumerable.Range(0, workers).Select(worker => Task.Run(async () =>
    {
        await gate.Task;
        var workerTime = Stopwatch.StartNew();
```

Run — локальная асинхронная функция, возвращающая Task<Profile>. name — имя профиля; workers — количество исполнителей; operationsPerWorker — число действий каждого; limitP95 — порог задержки; action — передаваемое действие с аргументами worker и operation; durationSeconds по умолчанию равен нулю.

Action<int,int> ничего не возвращает: она либо выполняет работу, либо выбрасывает исключение. Замыкание позволяет ей использовать подготовленные снаружи tournament, matches и repositories. Разные лямбды задают разную нагрузку, а измерительный цикл Run остаётся общим.

samples хранит результаты текущего профиля. ConcurrentBag — потокобезопасная неупорядоченная коллекция: несколько задач могут добавлять записи, не защищая обычный List собственным lock [7]. Итоговый расчёт статистики выполняется после завершения всех задач.

gate — TaskCompletionSource: объект, у которого можно вручную завершить задачу. Все исполнители ждут gate.Task, а SetResult позже разрешает продолжение. Это общий стартовый сигнал [8]. RunContinuationsAsynchronously просит не выполнять продолжения синхронно внутри вызова SetResult. Он не создаёт отдельный поток каждому исполнителю и не гарантирует абсолютно одновременный старт.

Enumerable.Range создаёт номера исполнителей, Select строит Task.Run для каждого. Пока задача ждёт await gate.Task, она не держит поток заблокированным с активным ожиданием. После сигнала синхронная работа с SQLite выполняется в назначенном потоке. Массив ToArray в конце выражения нужен, чтобы все задачи были действительно созданы до открытия gate.

### Цикл и измерение одной операции: строки 136–147

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 136–147.

```csharp
    for (var operation = 0; durationSeconds > 0 ? workerTime.Elapsed.TotalSeconds < durationSeconds : operation < operationsPerWorker; operation++)
    {
        var watch = Stopwatch.StartNew();
        var success = true;
        var error = "";
        try { action(worker, operation); }
        catch (Exception exception) { success = false; error = exception.GetType().Name + ": " + exception.Message; }
        var sample = new Measurement(name, worker, operation, watch.Elapsed.TotalMilliseconds, success, error);
        samples.Add(sample);
        measurements.Add(sample);
    }
})).ToArray();
```

В условии for используется тернарный оператор. Если durationSeconds > 0, цикл идёт, пока не истекло время workerTime. Иначе он выполняет фиксированное число операций. Счётчик operation увеличивается после каждой попытки.

watch запускается непосредственно перед action. При успехе success остаётся true. Любое перехваченное Exception внутри action делает success=false, а error получает тип и сообщение. По окончании попытки считывается прошедшее время и создаётся Measurement.

Задержка включает сам action и обработку пойманной ошибки, если она была. Добавление результата в две коллекции выполняется после чтения Elapsed.TotalMilliseconds, поэтому оно не входит непосредственно в latency этой операции. Однако накладные расходы сбора данных влияют на общий ход работы и время всего профиля.

Одна запись добавляется в samples для статистики текущего профиля и в measurements для общего CSV. Пробелы-подчёркивания в аргументах вроде (_, operation) означают, что номер исполнителя в этой лямбде не используется.

### Завершение и создание Profile: строки 148–160

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 148–160.

```csharp
    var elapsed = Stopwatch.StartNew();
    gate.SetResult();
    await Task.WhenAll(tasks);
    elapsed.Stop();
    var ordered = samples.Select(x => x.LatencyMs).Order().ToArray();
    var errors = samples.Count(x => !x.Success);
    var p95 = Percentile(ordered, 0.95);
    var result = new Profile(name, workers, operationsPerWorker, durationSeconds, ordered.Length, errors, elapsed.Elapsed.TotalSeconds,
        ordered.Average(), Percentile(ordered, 0.5), p95, Percentile(ordered, 0.99), ordered.Max(), ordered.Length / elapsed.Elapsed.TotalSeconds,
        limitP95, errors == 0 && p95 <= limitP95);
    Console.Error.WriteLine($"{name}: {ordered.Length} операций, ошибок {errors}, p95={p95:F2} мс");
    return result;
}
```

Общий elapsed стартует перед gate.SetResult. Затем await Task.WhenAll ждёт окончания всех задач. WhenAll формирует задачу, которая завершается после переданных задач; await ожидает её асинхронно [9]. Только после этого безопасно строится окончательная статистика выборки.

ordered — отсортированные длительности, errors — количество записей Success=false. Average считает среднее, Max — максимум. Пропускная способность вычисляется как ordered.Length / elapsed.Elapsed.TotalSeconds. Это все завершённые попытки, включая неуспешные, если такие были; отдельного показателя успешных операций в секунду здесь нет.

Passed=true только при двух условиях сразу: ошибок нет и p95 не превышает limitP95. Если p95 мал, но одна операция завершилась ошибкой, профиль не пройдёт. Статистика задержек при этом считается по всем попыткам, а не только по успешным.

Console.Error.WriteLine выводит короткую строку прогресса. Использование stderr здесь само по себе не означает ошибку теста: реальный результат задан Passed и числовым кодом выхода. Полная JSON-сводка позже выводится в обычный stdout.

## 12. Процентили, таймер и структуры данных

### Percentile и Require: строки 162–163

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 162–163.

```csharp
static double Percentile(double[] values, double percentile) => values[Math.Max(0, (int)Math.Ceiling(values.Length * percentile) - 1)];
static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
```

Percentile использует nearest rank. Для отсортированных N значений находится позиция ceil(N × p), затем вычитается 1 для индекса C#. При N=100 и p=0,95 берётся 95-е значение, индекс 94. Округление вверх делает Math.Ceiling.

Пример: [1, 2, 3, 4, 100] мс. Среднее равно 22 мс, p50 — 3 мс, p95 и p99 — 100 мс. Медленная операция заметна по хвосту, хотя большинство быстрые. При чётном числе значений этот способ p50 выбирает элемент по рангу, а не среднее двух центральных элементов.

Для rebuild есть только пять измерений: ceil(5 × 0,95)=5 и ceil(5 × 0,99)=5. Оба процентиля совпадают с максимумом. Это полезно как контроль пяти повторов, но не даёт устойчивой оценки редких задержек большой нагрузки.

Math.Max(0, ...) не делает функцию безопасной для пустого массива: values[0] у пустой выборки всё равно неверен. В текущих профилях собираются положительное количество повторов или действия за 10 секунд. Отдельной проверки пустой выборки и допустимого диапазона p в этой функции нет.

Require — компактный аналог утверждения для консольного стенда. Если условие false, выбрасывается InvalidOperationException с понятным сообщением. Внутри action исключение перехватит Run. При подготовке или окончательной проверке базы такого внешнего перехвата нет: стенд завершится с ошибкой до формирования итоговых файлов.

### Почему Stopwatch

Stopwatch измеряет длительность интервала, а не календарную дату. Он использует таймер среды и при поддержке системы — счётчик высокой точности. Elapsed.TotalMilliseconds даёт число миллисекунд с дробной частью; это удобнее, чем округлять короткие операции до целого числа [10].

В коде три разных измерения: workerTime ограничивает длительность цикла одного исполнителя; watch измеряет одну операцию; elapsed — весь профиль от сигнала старта до завершения задач. Их нельзя подменять друг другом. Профиль на 10 секунд может длиться чуть дольше: условие проверяется перед новой операцией, а уже начатая должна закончиться.

### Measurement и Profile: строки 164–166

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 164–166.

```csharp
record Measurement(string Profile, int Worker, int Operation, double LatencyMs, bool Success, string Error);
record Profile(string Name, int Workers, int OperationsPerWorker, int RequestedDurationSeconds, int Total, int Errors, double DurationSeconds,
    double MeanMs, double P50Ms, double P95Ms, double P99Ms, double MaxMs, double ThroughputPerSecond, double LimitP95Ms, bool Passed);
```

record — удобная форма описания данных. Measurement хранит профиль, исполнителя, номер операции, задержку, успешность и сообщение. Profile хранит параметры запуска и агрегаты: сколько операций, сколько ошибок, длительность, среднее, p50/p95/p99, максимум, пропускную способность, порог и Passed.

Числа с суффиксом Ms измеряются в миллисекундах, DurationSeconds — в секундах, ThroughputPerSecond — в операциях в секунду. RequestedDurationSeconds=0 означает режим фиксированного числа повторов, OperationsPerWorker=0 в длительных профилях — отсутствие фиксированного лимита повторов.

## 13. Как формируются JSON, CSV и код выхода

Исходник: `tests/Lab7.LoadTests/Program.cs`, строки 109–126.

```csharp
var report = new
{
    runId,
    executedAtUtc = DateTimeOffset.UtcNow,
    environment = new { os = Environment.OSVersion.ToString(), framework = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription, cpuCount = Environment.ProcessorCount, machine = Environment.MachineName },
    dataset = new { initialPlayers = 1000, finalPlayers = 1200, participants = 32, matches = 496, warmupReads = 10 },
    integrityCheck = "ok",
    profiles,
    passed = profiles.All(p => p.Passed)
};
File.WriteAllText(Path.Combine(output, "summary.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
var rows = new List<string> { "profile,worker,operation,latency_ms,success,error" };
rows.AddRange(measurements.OrderBy(x => x.Profile).ThenBy(x => x.Worker).ThenBy(x => x.Operation)
    .Select(x => $"{x.Profile},{x.Worker},{x.Operation},{x.LatencyMs.ToString("F4", CultureInfo.InvariantCulture)},{x.Success},\"{x.Error.Replace("\"", "\"\"")}\""));
File.WriteAllLines(Path.Combine(output, "measurements.csv"), rows, Encoding.UTF8);
Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
SqliteConnection.ClearAllPools();
return report.passed ? 0 : 1;
```

Анонимный объект report объединяет runId, время UTC, окружение, размер данных, результат integrity_check, список profiles и общий passed. Значение passed=true получается только тогда, когда прошли все профили. Строка integrityCheck="ok" присваивается после фактического успешного Require, а не вместо проверки.

JsonSerializer.Serialize с WriteIndented=true делает читаемую сводку summary.json. В JSON сохраняются более точные значения, чем округлённые проценты и миллисекунды таблицы отчёта. Environment описывает машину конкретного запуска, поэтому результаты другого компьютера могут отличаться.

CSV содержит каждую попытку: profile, worker, operation, latency_ms, success, error. OrderBy/ThenBy сортируют строки для просмотра. ToString("F4", InvariantCulture) выводит четыре знака после точки и не зависит от русской десятичной запятой; иначе число могло бы конфликтовать с запятой-разделителем CSV.

Сообщение ошибки обрамляется кавычками, а внутренние кавычки удваиваются. Это экранирование поля CSV, а не изменение текста ошибки в памяти. UTF-8 сохраняет русские сообщения. Конечный ClearAllPools освобождает пулы SQLite; база load-{runId}.db при этом не удаляется.

return report.passed ? 0 : 1 возвращает код процесса: 0 — все профили прошли, 1 — есть неуспешный профиль. Необработанная ошибка подготовки или финальной проверки тоже приводит к неуспешному завершению, но это другой путь: окончательные summary.json и measurements.csv могут не появиться. При разборе нужно читать консоль и смотреть наличие файлов.

## 14. Что показал сохранённый прогон

| Профиль | Задачи | Операции | p95, мс | p99, мс | Max, мс |
| --- | --- | --- | --- | --- | --- |
| read-1 | 1 | 150 | 0,95 | 1,60 | 2,43 |
| read-4 | 4 | 600 | 1,82 | 2,27 | 7,22 |
| read-8 | 8 | 1200 | 2,46 | 3,18 | 3,87 |
| write-4 | 4 | 200 | 1,28 | 3,31 | 313,40 |
| result-save-clear | 1 | 40 | 13,51 | 58,45 | 58,45 |
| steady-read-8 | 8 | 97705 | 1,35 | 1,66 | 14,08 |
| mixed-5 | 5 | 62266 | 1,03 | 9,26 | 64,68 |
| rebuild-16 | 1 | 5 | 7,91 | 7,91 | 7,91 |
| rebuild-32 | 1 | 5 | 43,57 | 43,57 | 43,57 |
| rebuild-64 | 1 | 5 | 373,37 | 373,37 | 373,37 |

Дата сохранённого нагрузочного прогона — 18.12.2026 08:16:52 UTC. Выполнены 162 176 измеренных операций по 10 профилям; ошибок 0. Проверки SQLite и конечного состояния прошли. Эти числа взяты из evidence/load/summary.json; это результаты конкретного сохранённого запуска, а не обещание повторить те же задержки на другой машине.

В GUI сохранено 13 успешных проверок. Все 13 неуспешных проверок общего набора относятся к другим категориям: четыре Integration, две BDD и семь KnownDefect. Поэтому на защите Артём может показать успешную GUI- и нагрузочную часть, одновременно объясняя общий результат команды.

### Почему среднего и общего p95 недостаточно

В write-4 среднее составляет около 3,36 мс, p95 — 1,28 мс, а максимум — 313,40 мс. Это возможно: редкая очень медленная операция заметно подняла среднее, но попала выше 95-го процентиля. Среднее не обязано быть меньше p95.

Для mixed-5 общий p95 — 1,03 мс. Дополнительный пересчёт исходного CSV по worker показывает: писатель выполнил 802 операций, p95=17,82 мс; читатели — 61464 операций, p95=0,98 мс. Быстрых чтений намного больше, поэтому общий процентиль скрывает отдельную задержку записи. Стенд не выводит эти раздельные показатели в Profile; они получены отдельным расчётом из сохранённого CSV.

Это хороший пример для защиты: корректно объяснить агрегат важнее, чем просто назвать маленькое число. При оценке записи можно отфильтровать worker=0 в mixed-5 и отдельно посчитать его распределение.

Повторить расчёт p95 писателя можно в PowerShell 7 из корня TMS:

```powershell
$rows = Import-Csv .\docs\lab7-testing\evidence\load\measurements.csv
$writer = $rows | Where-Object { $_.profile -eq "mixed-5" -and $_.worker -eq "0" }
$samples = @($writer | ForEach-Object { [double]::Parse($_.latency_ms, [cultureinfo]::InvariantCulture) } | Sort-Object)
$samples[[math]::Ceiling($samples.Count * 0.95) - 1]
```

## 15. Как читать используемые конструкции C#

| Конструкция | Что она означает здесь |
| --- | --- |
| var | Тип выводится компилятором по правой части; это не отсутствие типа. |
| new() | Создать объект; тип уже известен из объявления поля или переменной. |
| ? после типа | Для ссылочного типа допускается null; для значения, например int?, это nullable-значение. |
| ! после выражения | Подавить предупреждение о возможном null. Проверка времени выполнения не добавляется. |
| ?? throw | Если значение null, немедленно выбросить указанное исключение. |
| => | Тело короткого метода/свойства или лямбда-функция; смысл определяется контекстом. |
| () => условие | Лямбда без аргументов, например для Func<bool> в WaitFor. |
| (worker, operation) => {...} | Действие нагрузки с номером исполнителя и попытки. |
| _ в аргументах лямбды | Значение этого аргумента не используется в соответствующем теле. |
| $"...{value}..." | Интерполяция: вставить значение в строку. |
| condition ? a : b | Выбрать a при истинном условии, иначе b. |
| using (...) / using var | Освободить объект через Dispose при выходе из области; это отличается от using пространства имён. |
| foreach | Пройти элементы коллекции. |
| for | Повторять блок с условием и изменением счётчика. |
| await | Асинхронно дождаться результата задачи; это не команда создать новый поток. |
| Task.Run | Поставить работу на выполнение через планировщик задач пула потоков. |
| Task.WhenAll | Дождаться завершения набора задач как единой операции. |
| ToArray / ToList | Выполнить перечисление и материализовать его в массив или список. |
| Select / Where | Преобразовать каждый элемент / выбрать элементы по условию. |
| Any / All | Хотя бы один удовлетворяет условию / все удовлетворяют условию. |
| Single / First | Требовать единственный элемент / взять первый; при отсутствии нужного элемента возникает ошибка. |
| Order / OrderBy / ThenBy | Сортировка значений / по ключу / дополнительному ключу. |
| Sum / Average / Max | Сумма, среднее и максимум коллекции значений. |
| operation % matches.Count | Остаток деления, используемый как циклический индекс матча. |
| record | Тип для хранения связанных значений; здесь описание измерения и профиля. |

## 16. Запуск и показ своей части на защите

### Команды из корня TMS

Нужны Windows, .NET 10 SDK и PowerShell 7. Перед GUI рабочий стол должен быть разблокирован. Во время выполнения не нужно вмешиваться в окна теста. Первый restore требует доступности NuGet; установленная команда dotnet должна указывать на SDK, подходящий проекту.

Все GUI-проверки:

```powershell
dotnet test tests/Lab7.GuiTests/Lab7.GuiTests.csproj -c Release
```

Один наглядный сценарий записи и отмены результата:

```powershell
dotnet test tests/Lab7.GuiTests/Lab7.GuiTests.csproj -c Release --filter "FullyQualifiedName~GUI07_ResultShowsStandingsAndClearRestoresData"
```

Все четыре варианта недопустимого счёта GUI06:

```powershell
dotnet test tests/Lab7.GuiTests/Lab7.GuiTests.csproj -c Release --filter "FullyQualifiedName~GUI06_InvalidScoreDoesNotChangeDatabase"
```

Нагрузочный стенд с отдельной папкой результатов:

```powershell
dotnet run --project tests/Lab7.LoadTests/Lab7.LoadTests.csproj -c Release -- artifacts/lab7/artem-load
```

Полный запуск команды:

```powershell
pwsh -NoProfile -File .\scripts\lab7\Run.ps1
```

Run.ps1 запускает функциональный набор, отдельное измерение Unit, GUI и нагрузку, а Summarize.ps1 формирует общую сводку. Ключ -SkipGui пропускает GUI; -SkipLoad пропускает нагрузку; -ResultsRoot задаёт папку результата полного запуска. В GitHub Actions используется -SkipGui, потому что автоматизированный агент не предоставляет требуемый локальный интерактивный рабочий стол.

Для нагрузки новые JSON и CSV находятся в переданной папке, а для GUI снимки — в artifacts/lab7/gui. Независимо от локальных новых файлов сохранённые результаты лабораторной доступны в docs/lab7-testing/evidence. Успешность GUI не означает, что общий Run.ps1 вернёт 0: функциональные проверки известных дефектов остаются неуспешными.

### Порядок показа на 5–7 минут

1. Открыть DesktopTests.cs и кратко объяснить конструктор: отдельная копия программы, новая база, отсутствие зависимости от пользовательских турниров. Показать AssemblyInfo.cs и объяснить последовательный запуск GUI.

2. Показать GUI07 или GUI06 и запустить фильтром. Во время работы объяснить Arrange–Act–Assert и то, что _repo подтверждает изменение данных после действия в окне. Показать свежий снимок.

3. Открыть Program.cs: подготовку 1000 игроков, профили с разным количеством исполнителей и метод Run. Объяснить gate, Task.WhenAll, ConcurrentBag и два уровня таймера watch/elapsed.

4. Открыть сохранённые summary.json и measurements.csv. Найти read-8, write-4 и mixed-5; объяснить p95, максимум и проверку целостности. При наличии времени запустить нагрузку заново.

5. Назвать ограничения: это короткий локальный стенд, общие процентили смешивают разные действия, GUI не проверяет все пиксели и не входит в текущие проценты Coverlet. Сформулировать, что именно подтверждают свои 13 GUI-проверок и 10 нагрузочных профилей.

## 17. Вопросы преподавателя и ответы Артёма

### Почему FlaUI, а не Selenium?

FlaUI работает с Windows UI Automation и элементами настольного WPF-приложения. Selenium предназначен для браузерного интерфейса; в задании для нашего desktop-проекта его разрешено не использовать.

### Почему xUnit используется для GUI, если он известен как unit-фреймворк?

Фреймворк организует запуск и Assert. Уровень теста определяется тем, что он проверяет: в нашем случае запускаются окно и база, поэтому проверка GUI, даже если выполняется xUnit.

### Можно ли назвать все тесты чистым чёрным ящиком?

Действия выполняются через пользовательское окно, но подготовка и часть проверок используют репозиторий. Поэтому я описываю конкретную схему: управление через GUI и контроль состояния SQLite. Полностью внешней проверкой без знания устройства программы она не является.

### Зачем читать базу после диалога ошибки?

Чтобы доказать отсутствие нежелательного сохранения. Правильный текст ошибки сам по себе не гарантирует, что рейтинги и матч остались прежними.

### Почему 8 GUI-методов дали 13 тестов?

Два метода параметризованы: GUI02 имеет 3 набора, GUI06 — 4. Остальные шесть дают по одному случаю. Итого 13.

### Почему снимков 14?

GUI07 сохраняет состояние после записи и после отмены. Скриншот — доказательство, а не отдельный тест.

### Почему база отдельная, если приложение и тест всё равно открывают один файл?

Они должны видеть один и тот же результат конкретного сценария. Этот файл изолирован от пользовательской базы и других тестов; между процессами приложение и тест используют независимые соединения.

### Зачем запрет параллельности GUI, если в нагрузке есть параллелизм?

GUI использует общий интерактивный рабочий стол и выбор элементов. Нагрузочный проект работает с сервисами без окна; несколько исполнителей там — намеренная часть проверки.

### Почему не использовать обычный List для измерений?

Несколько задач одновременно добавляют элементы. ConcurrentBag поддерживает такое добавление. Обычный List потребовал бы отдельной синхронизации.

### Зачем TaskCompletionSource?

Он служит общим стартовым сигналом. Исполнители созданы заранее и ждут открытия gate; после SetResult начинают свои циклы. Точное одновременное выполнение по тактам процессора не гарантируется.

### Один worker — один пользователь или поток?

Здесь это одна логическая задача-исполнитель. Она не моделирует человека с паузами и не резервирует отдельный поток ОС на весь профиль.

### Почему SQLite может задерживать write-4?

У базы один писатель за раз. Задачи записи могут ждать доступа, а время включает ожидание, добавление и перечитывание. Для оценки смотрим ошибки, процентили и максимум.

### Почему p95 бывает меньше среднего?

Среднее чувствительно к очень редким большим задержкам. В write-4 максимум 313,40 мс поднял среднее до 3,36 мс, хотя p95 всего 1,28 мс.

### Почему общий p95 mixed-5 нельзя считать p95 записи?

В одну выборку смешаны чтения и запись с отменой, а чтений намного больше. Для задержки записи нужно отдельно фильтровать worker=0 в исходном CSV.

### Нагрузка проверяла интерфейс под нагрузкой?

Нет. Профили вызывают репозиторий и сервис напрямую. Работа окна проверяется отдельным GUI-набором; отзывчивость интерфейса во время этих профилей не измерялась.

### Почему GUI успешен, а другие тесты счёта падают?

Форма отдельно отклоняет отрицательные числа и ничью до вызова сервиса. Прямой вызов NormalizeScore проверяет другой путь, где остался дефект со знаком минуса и лишними разделителями.

### Входит ли GUI в 98,07% покрытия?

Нет. GUI работает в отдельном процессе. 98,07% — покрытие Core без визуализатора и Data функциональным набором; вся учитываемая сборка имеет 71,90% строк, а только модульный набор по всей сборке — 5,57%.

### Что произойдёт при ошибке нагрузки?

Исключение action сохраняется как неуспешная попытка, профиль получает Errors>0 и Passed=false. Ошибка подготовки или окончательной проверки базы может прервать процесс раньше экспорта. Смотрю код выхода, консоль и файлы.

## 18. Короткий рассказ от первого лица

«Моя часть — GUI и нагрузка. Для GUI я использовал xUnit v3 и FlaUI UIA3. Каждый тест получает копию приложения и новую базу SQLite. Тест управляет вкладками, формами и кнопками, проверяет сообщения и сохранённые данные. Восемь методов дали 13 случаев, потому что создание турнира и ошибки счёта проверяются на нескольких наборах данных. Все 13 случаев прошли. Скриншоты сохраняются для подтверждения результата».

«Для нагрузки написан консольный стенд на C#. Он создаёт 1000 игроков, круговой турнир на 32 участника и 496 матчей. Далее выполняются чтение с 1, 4 и 8 исполнителями, параллельная запись, сохранение и отмена результатов, две серии по 10 секунд и перестроение сеток разных размеров. Общий Run синхронизирует старт задач, измеряет операции Stopwatch и собирает данные в ConcurrentBag. Считаются ошибки, p50, p95, p99, максимум и пропускная способность. После нагрузки проверяются данные, целостность базы и внешние ключи. Все 10 профилей прошли; подробности сохранены в JSON и CSV».

## 19. Исходники и документация

Исходные файлы TMS, на которых основан разбор:

[tests/Lab7.GuiTests/DesktopTests.cs](https://github.com/denischalov/TMS/blob/c0e51e263824c088cab4940f20f3fcbc4e611cda/tests/Lab7.GuiTests/DesktopTests.cs)

[tests/Lab7.GuiTests/AssemblyInfo.cs](https://github.com/denischalov/TMS/blob/c0e51e263824c088cab4940f20f3fcbc4e611cda/tests/Lab7.GuiTests/AssemblyInfo.cs)

[tests/Lab7.GuiTests/Lab7.GuiTests.csproj](https://github.com/denischalov/TMS/blob/c0e51e263824c088cab4940f20f3fcbc4e611cda/tests/Lab7.GuiTests/Lab7.GuiTests.csproj)

[tests/Lab7.LoadTests/Program.cs](https://github.com/denischalov/TMS/blob/c0e51e263824c088cab4940f20f3fcbc4e611cda/tests/Lab7.LoadTests/Program.cs)

[tests/Lab7.LoadTests/Lab7.LoadTests.csproj](https://github.com/denischalov/TMS/blob/c0e51e263824c088cab4940f20f3fcbc4e611cda/tests/Lab7.LoadTests/Lab7.LoadTests.csproj)

[src/TournamentApp/Data/Db.cs](https://github.com/denischalov/TMS/blob/c0e51e263824c088cab4940f20f3fcbc4e611cda/src/TournamentApp/Data/Db.cs)

[src/TournamentApp/Data/TournamentRepository.cs](https://github.com/denischalov/TMS/blob/c0e51e263824c088cab4940f20f3fcbc4e611cda/src/TournamentApp/Data/TournamentRepository.cs)

[src/TournamentApp/ViewModels/MainViewModel.cs](https://github.com/denischalov/TMS/blob/c0e51e263824c088cab4940f20f3fcbc4e611cda/src/TournamentApp/ViewModels/MainViewModel.cs)

[1. Microsoft. UI Automation Control Patterns](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-controlpatternsoverview)

[2. FlaUI. Описание UIA3 и примеры](https://github.com/FlaUI/FlaUI)

[3. xUnit v3. Начало работы, Fact и Theory](https://xunit.net/docs/getting-started/v3/getting-started)

[4. xUnit. Конструктор и Dispose](https://xunit.net/docs/shared-context.html)

[5. SQLite. WAL и конкурентная работа](https://sqlite.org/wal.html)

[6. SQLite. PRAGMA integrity_check и foreign_key_check](https://sqlite.org/pragma.html)

[7. Microsoft. ConcurrentBag<T>](https://learn.microsoft.com/en-us/dotnet/api/system.collections.concurrent.concurrentbag-1?view=net-10.0)

[8. Microsoft. TaskCompletionSource](https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.taskcompletionsource?view=net-10.0)

[9. Microsoft. Task.WhenAll](https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.task.whenall?view=net-10.0)

[10. Microsoft. Stopwatch](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.stopwatch?view=net-10.0)
