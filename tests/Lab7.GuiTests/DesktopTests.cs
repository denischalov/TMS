using System.Diagnostics;

using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using Microsoft.Data.Sqlite;
using TournamentApp.Core;
using TournamentApp.Data;

namespace Lab7.GuiTests;

[Category("GUI")]
public sealed class DesktopTests
{
    private string _runDirectory = null!;
    private string _evidenceDirectory = null!;
    private UIA3Automation _automation = null!;
    private TournamentRepository _repo = null!;
    private Application? _application;
    private Window? _window;

    [SetUp]
    public void SetUp()
    {
        _application = null;
        _window = null;
        _automation = new UIA3Automation();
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

    [Test]
    public void GUI01_MainWindowExposesFiveWorkingTabs()
    {
        Start();
        var tabs = Window.FindAllDescendants(cf => cf.ByControlType(ControlType.TabItem));
        Assert.That(tabs.Length, Is.EqualTo(5));
        foreach (var title in new[] { "Турниры", "Игроки", "Команды", "Участники турнира", "Сетка и результаты" })
        {
            SelectTab(title);
            Assert.That(tabs.Single(t => t.Name.Contains(title)).Patterns.SelectionItem.Pattern.IsSelected.Value, Is.True);
        }
        Snapshot("GUI01-navigation");
    }

    [TestCase(0, TournamentFormat.SingleElimination)]
    [TestCase(1, TournamentFormat.DoubleElimination)]
    [TestCase(2, TournamentFormat.RoundRobin)]
    public void GUI02_CreateTournamentPersistsSelectedFormat(int index, TournamentFormat expected)
    {
        Start();
        var form = Group("Создание нового турнира");
        form.FindFirstDescendant(cf => cf.ByControlType(ControlType.Edit))!.AsTextBox().Text = "GUI Кубок";
        form.FindAllDescendants(cf => cf.ByControlType(ControlType.ComboBox))[0].AsComboBox().Select(index);
        Button("Создать турнир").Invoke();
        WaitFor(() => _repo.GetAllTournaments().Count == 1);
        var tournament = (_repo.GetAllTournaments()).Single();
        Assert.That(tournament.Name, Is.EqualTo("GUI Кубок"));
        Assert.That(tournament.Format, Is.EqualTo(expected));
        Snapshot($"GUI02-format-{index}");
    }

    [Test]
    public void GUI03_RegisterPlayerTrimsNameAndPersistsRating()
    {
        Start();
        SelectTab("Игроки");
        Group("Регистрация игрока").FindFirstDescendant(cf => cf.ByControlType(ControlType.Edit))!.AsTextBox().Text = "  GUI Игрок  ";
        Button("Зарегистрировать").Invoke();
        WaitFor(() => _repo.GetAllPlayers().Count == 1);
        var player = (_repo.GetAllPlayers()).Single();
        Assert.That(player.Name, Is.EqualTo("GUI Игрок"));
        Assert.That(player.Rating, Is.EqualTo(1000));
        Snapshot("GUI03-registration");
    }

    [Test]
    public void GUI04_DuplicatePlayerDisplaysValidationDialog()
    {
        _repo.AddPlayer("GUI Игрок");
        Start();
        SelectTab("Игроки");
        Group("Регистрация игрока").FindFirstDescendant(cf => cf.ByControlType(ControlType.Edit))!.AsTextBox().Text = "GUI Игрок";
        Button("Зарегистрировать").Invoke();
        AssertValidation("уже зарегистрирован", "GUI04-duplicate");
        (_repo.GetAllPlayers()).Single();
    }

    [Test]
    public void GUI05_EmptyTournamentDisplaysValidationDialog()
    {
        Start();
        Group("Создание нового турнира").FindFirstDescendant(cf => cf.ByControlType(ControlType.Edit))!.AsTextBox().Text = "   ";
        Button("Создать турнир").Invoke();
        AssertValidation("Не указано обязательное", "GUI05-empty");
        Assert.That(_repo.GetAllTournaments(), Is.Empty);
    }

    [TestCase("-1", "2", "отрицательным")]
    [TestCase("2", "-1", "отрицательным")]
    [TestCase("2", "2", "Ничья невозможна")]
    [TestCase("abc", "2", "двумя целыми числами")]
    public void GUI06_InvalidScoreDoesNotChangeDatabase(string a, string b, string error)
    {
        var match = SeedMatch();
        Start();
        OpenMatch();
        SetScore(a, b);
        Button("Сохранить результат").Invoke();
        AssertValidation(error, $"GUI06-{a}-{b}");
        Assert.That(_repo.GetMatch(match.Id).State, Is.EqualTo(MatchState.Scheduled));
        foreach (var p in _repo.GetAllPlayers()) { Assert.That(p.Rating, Is.EqualTo(1000)); }
    }

    [Test]
    public void GUI07_ResultShowsStandingsAndClearRestoresData()
    {
        var match = SeedMatch();
        Start();
        OpenMatch();
        SetScore("3", "1");
        Button("Сохранить результат").Invoke();
        WaitFor(() => _repo.GetMatch(match.Id).State == MatchState.Finished);
        WaitFor(() => Window.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Any(e => e.Name.Contains("Турнир завершён")));
        Assert.That(_repo.GetMatch(match.Id).Score, Is.EqualTo("3:1"));
        Assert.That(_repo.GetAllPlayers().Select(p => p.Rating).Order(), Is.EqualTo(new[] { 975, 1025 }));
        Assert.That((Window.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))).Any(e => e.Name.Contains("1-е место")), Is.True);
        Snapshot("GUI07-finished-standings");
        OpenMatch(false);
        Button("Отменить / Очистить результат").Invoke();
        WaitFor(() => _repo.GetMatch(match.Id).State == MatchState.Scheduled);
        foreach (var p in _repo.GetAllPlayers()) { Assert.That(p.Rating, Is.EqualTo(1000)); }
        Snapshot("GUI07-cleared");
    }

    [Test]
    public void GUI08_ResetFormDoesNotSaveTypedScore()
    {
        var match = SeedMatch();
        Start();
        OpenMatch();
        SetScore("9", "2");
        Button("Сбросить форму").Invoke();
        WaitFor(() => Window.FindFirstDescendant(cf => cf.ByAutomationId("ScoreA"))!.AsTextBox().Text == "");
        Assert.That(Window.FindFirstDescendant(cf => cf.ByAutomationId("ScoreB"))!.AsTextBox().Text, Is.EqualTo(""));
        Assert.That(_repo.GetMatch(match.Id).State, Is.EqualTo(MatchState.Scheduled));
        Snapshot("GUI08-reset");
    }

    private Window Window => _window ?? throw new InvalidOperationException("Приложение не запущено");

    private void Start()
    {
        _application = Application.Launch(new ProcessStartInfo(Path.Combine(_runDirectory, "TournamentApp.exe")) { WorkingDirectory = _runDirectory });
        _window = _application.GetMainWindow(_automation, TimeSpan.FromSeconds(20));
        Assert.That(_window, Is.Not.Null);
        WaitFor(() => Window.FindAllDescendants(cf => cf.ByControlType(ControlType.TabItem)).Length == 5);
    }

    private void SelectTab(string title) => Window.FindAllDescendants(cf => cf.ByControlType(ControlType.TabItem))
        .Single(t => t.Name.Contains(title)).AsTabItem().Select();

    private AutomationElement Group(string title) => Window.FindFirstDescendant(cf => cf.ByControlType(ControlType.Group).And(cf.ByName(title)))
        ?? throw new InvalidOperationException($"Группа {title} не найдена");

    private Button Button(string text) => Window.FindAllDescendants(cf => cf.ByControlType(ControlType.Button))
        .Single(b => b.Name.Contains(text)).AsButton();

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
        return (_repo.GetMatches(tournament.Id)).Single();
    }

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

    private void AssertValidation(string expected, string evidence)
    {
        Window? dialog = null;
        WaitFor(() => (dialog = Window.ModalWindows.FirstOrDefault(w => w.Title == "Ошибка ввода данных")) is not null);
        var text = string.Join(" ", dialog!.FindAllDescendants().Select(e => e.Name));
        Assert.That(text, Does.Contain(expected));
        dialog.CaptureToFile(Path.Combine(_evidenceDirectory, evidence + ".png"));
        dialog.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button))!.AsButton().Invoke();
    }

    private void Snapshot(string name) => Window.CaptureToFile(Path.Combine(_evidenceDirectory, name + ".png"));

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

    [TearDown]
    public void TearDown()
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
}
