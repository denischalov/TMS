using System.Collections.ObjectModel;
using TournamentApp.Core;
using TournamentApp.Data;

namespace TournamentApp.ViewModels;

/// <summary>
/// Главная ViewModel приложения: модуль управления турнирами, игроками и командами.
/// Связывает графический интерфейс с модулями обработки и хранения данных.
/// </summary>
public class MainViewModel : ViewModelBase
{
    private readonly Db _db;
    private readonly TournamentRepository _repo;
    public MatchResultService Results { get; }


    public ObservableCollection<Tournament> Tournaments { get; } = new();
    public ObservableCollection<Player> Players { get; } = new();
    public ObservableCollection<Team> Teams { get; } = new();

    // --- Выбор турнира ---
    private Tournament? _selectedTournament;
    public Tournament? SelectedTournament
    {
        get => _selectedTournament;
        set
        {
            if (Set(ref _selectedTournament, value))
            {
                LoadCurrentTournament();
                OnPropertyChanged(nameof(ShowPlayerPicker));
                OnPropertyChanged(nameof(ShowTeamPicker));
            }
        }
    }

    // --- Форма создания турнира ---
    private string _newTournamentName = "";
    public string NewTournamentName { get => _newTournamentName; set => Set(ref _newTournamentName, value); }

    public List<string> FormatNames { get; } = new()
    {
        Constants.FormatName(TournamentFormat.SingleElimination),
        Constants.FormatName(TournamentFormat.DoubleElimination),
        Constants.FormatName(TournamentFormat.RoundRobin)
    };

    private int _selectedFormatIndex;
    public int SelectedFormatIndex { get => _selectedFormatIndex; set => Set(ref _selectedFormatIndex, value); }

    public List<string> ParticipantTypeNames { get; } = new() { "Игрок", "Команда" };

    private int _selectedParticipantTypeIndex;
    public int SelectedParticipantTypeIndex { get => _selectedParticipantTypeIndex; set => Set(ref _selectedParticipantTypeIndex, value); }

    // --- Регистрация игрока ---
    private string _newPlayerName = "";
    public string NewPlayerName { get => _newPlayerName; set => Set(ref _newPlayerName, value); }

    // --- Создание команды ---
    private string _newTeamName = "";
    public string NewTeamName { get => _newTeamName; set => Set(ref _newTeamName, value); }

    public ObservableCollection<Player> AvailablePlayers { get; } = new();
    public Player? SelectedAvailablePlayer { get; set; }
    private Player? _selectedPlayer;
    public Player? SelectedPlayer { get => _selectedPlayer; set => Set(ref _selectedPlayer, value); }

    private ParticipantRow? _selectedParticipant;
    public ParticipantRow? SelectedParticipant { get => _selectedParticipant; set => Set(ref _selectedParticipant, value); }
    private Team? _selectedTeam;
    public Team? SelectedTeam
    {
        get => _selectedTeam;
        set
        {
            if (Set(ref _selectedTeam, value))
            {
                OnPropertyChanged(nameof(SelectedTeamInfo));
                EditableTeamMembers.Clear();
                if (value is not null)
                    foreach (var id in value.MemberPlayerIds)
                        EditableTeamMembers.Add(id);
            }
        }
    }

    public string SelectedTeamInfo =>
        SelectedTeam is null ? "Команда не выбрана"
        : $"{SelectedTeam.Name}: {string.Join(", ", SelectedTeam.MemberNames)} (рейтинг {SelectedTeam.GetRating()})";

    public ObservableCollection<int> EditableTeamMembers { get; } = new();

    // --- Участники открытого турнира ---
    public ObservableCollection<ParticipantRow> Participants { get; } = new();
    public ObservableCollection<MatchRow> Matches { get; } = new();

    public bool IsRoundRobin { get; private set; } = true;
// разбор сохранённого счёта "a:b" в порядке A:B

    public MatchRow? SelectedMatch
    {
        get => _selectedMatch;
        set
        {
            if (Set(ref _selectedMatch, value))
            {
                WinnerOptions.Clear();
                LoserOptions.Clear();
                if (value?.CanSetResult == true && SelectedTournament is not null)
                {
                    var p1 = Participants.FirstOrDefault(x => x.Id == value.PlayerAId);
                    var p2 = Participants.FirstOrDefault(x => x.Id == value.PlayerBId);
                    if (p1 != null) { WinnerOptions.Add(p1); LoserOptions.Add(p1); }
                    if (p2 != null) { WinnerOptions.Add(p2); LoserOptions.Add(p2); }
var raw = _repo.GetMatches(SelectedTournament.Id).FirstOrDefault(x => x.Id == value.Id)?.Score ?? "";
var parts = raw.Split(':');
ScoreA = parts.Length == 2 ? parts[0] : "";
ScoreB = parts.Length == 2 ? parts[1] : "";
                    if (value.IsFinished)
                    {
                        SelectedWinner = WinnerOptions.FirstOrDefault(w => w.Name == WinnerNameOf(value));
                        SelectedLoser = LoserOptions.FirstOrDefault(l => l.Name == LoserNameOf(value));
                    }
                    else
                    {
                        SelectedWinner = WinnerOptions.FirstOrDefault();
                        SelectedLoser = LoserOptions.LastOrDefault();
                    }
                }
                OnPropertyChanged(nameof(SelectedMatchInfo));
                OnPropertyChanged(nameof(IsMatchSelected));
            }
        }
    }

    private static string WinnerNameOf(MatchRow row)
    {
        var text = row.Result;
        int start = text.IndexOf("Победил:", StringComparison.Ordinal);
        if (start < 0) return "";
        int end = text.IndexOf(';', start);
        return end < 0 ? "" : text.Substring(start + "Победил:".Length, end - start - "Победил:".Length).Trim();
    }

    private static string LoserNameOf(MatchRow row)
    {
        var text = row.Result;
        int start = text.IndexOf("проиграл:", StringComparison.Ordinal);
        if (start < 0) return "";
        int end = text.IndexOf(" (счёт", start, StringComparison.Ordinal);
        return end < 0 ? text.Substring(start + "проиграл:".Length).Trim()
                       : text.Substring(start + "проиграл:".Length, end - start - "проиграл:".Length).Trim();
    }

    public string SelectedMatchInfo =>
        SelectedMatch is null ? "Матч не выбран. Выберите матч в списках «Турнирная сетка» или «Матчи»."
        : $"{SelectedMatch.RoundName}: {SelectedMatch.Participants} ({SelectedMatch.State}). {SelectedMatch.Result}";

    public ObservableCollection<ParticipantRow> WinnerOptions { get; } = new();
    public ObservableCollection<ParticipantRow> LoserOptions { get; } = new();

    private MatchRow? _selectedMatch;

    public bool IsMatchSelected => SelectedMatch?.CanSetResult == true;

    private ParticipantRow? _selectedWinner;
    public ParticipantRow? SelectedWinner { get => _selectedWinner; set => Set(ref _selectedWinner, value); }

    private ParticipantRow? _selectedLoser;
    public ParticipantRow? SelectedLoser { get => _selectedLoser; set => Set(ref _selectedLoser, value); }

    private string _matchScore = "";
    public string MatchScore { get => _matchScore; set => Set(ref _matchScore, value); }
private string _scoreA = "";
public string ScoreA { get => _scoreA; set => Set(ref _scoreA, value); }

private string _scoreB = "";
public string ScoreB { get => _scoreB; set => Set(ref _scoreB, value); }
    // --- Добавление участника в турнир (ИСПРАВЛЕНИЕ БАГА ПРИВЯЗКИ) ---
    public ObservableCollection<Player> TournamentPlayerCandidates { get; } = new();
    public ObservableCollection<Team> TournamentTeamCandidates { get; } = new();
    
    private Player? _selectedPlayerCandidate;
    public Player? SelectedPlayerCandidate 
    { 
        get => _selectedPlayerCandidate; 
        set => Set(ref _selectedPlayerCandidate, value); 
    }
    
    private Team? _selectedTeamCandidate;
    public Team? SelectedTeamCandidate 
    { 
        get => _selectedTeamCandidate; 
        set => Set(ref _selectedTeamCandidate, value); 
    }

    public bool ShowPlayerPicker => SelectedTournament?.ParticipantType == ParticipantType.Player;
    public bool ShowTeamPicker => SelectedTournament?.ParticipantType == ParticipantType.Team;

    private string _statusMessage = "Готово. Выберите или создайте турнир.";
    public string StatusMessage { get => _statusMessage; set => Set(ref _statusMessage, value); }

    public RelayCommand CreateTournamentCommand { get; }
    public RelayCommand OpenTournamentCommand { get; }
    public RelayCommand AddPlayerCommand { get; }
    public RelayCommand AddTeamCommand { get; }
    public RelayCommand UpdateTeamCompositionCommand { get; }
    public RelayCommand AddParticipantToTournamentCommand { get; }
    public RelayCommand SaveMatchResultCommand { get; }
    public RelayCommand CancelMatchEditCommand { get; }
    public RelayCommand ClearMatchResultCommand { get; }
    public RelayCommand RefreshCommand { get; }

        public RelayCommand DeleteTournamentCommand { get; }
    public RelayCommand DeletePlayerCommand { get; }
    public RelayCommand DeleteTeamCommand { get; }
    public RelayCommand RemoveParticipantFromTournamentCommand { get; }
    public MainViewModel(Db db)
    {        DeleteTournamentCommand = new RelayCommand(_ => DeleteTournament(), _ => SelectedTournament is not null);
        DeletePlayerCommand = new RelayCommand(_ => DeletePlayer(), _ => SelectedPlayer is not null);
        DeleteTeamCommand = new RelayCommand(_ => DeleteTeam(), _ => SelectedTeam is not null);
        RemoveParticipantFromTournamentCommand = new RelayCommand(_ => RemoveParticipantFromTournament(), _ => SelectedParticipant is not null && SelectedTournament is not null);
        _db = db;
        _repo = new TournamentRepository(db);
        Results = new MatchResultService(_repo);
        CreateTournamentCommand = new RelayCommand(_ => CreateTournament(), _ => true);
        OpenTournamentCommand = new RelayCommand(_ => { /* выбор происходит через SelectedTournament */ });
        AddPlayerCommand = new RelayCommand(_ => AddPlayer());
        AddTeamCommand = new RelayCommand(_ => AddTeam());
        UpdateTeamCompositionCommand = new RelayCommand(_ => UpdateTeamComposition());
        AddParticipantToTournamentCommand = new RelayCommand(_ => AddParticipantToTournament(),
            _ => SelectedTournament is not null);
        SaveMatchResultCommand = new RelayCommand(_ => SaveMatchResult(), _ => SelectedMatch?.CanSetResult == true);
        CancelMatchEditCommand = new RelayCommand(_ => CancelMatchEdit());
        ClearMatchResultCommand = new RelayCommand(_ => ClearMatchResult(),
            _ => SelectedMatch is not null && SelectedMatch.IsFinished);
        RefreshCommand = new RelayCommand(_ => ReloadAll());

        EditableTeamMembers.Clear();

        ReloadAll();
    }

    public void ToggleTeamMember(int playerId)
    {
        if (EditableTeamMembers.Contains(playerId))
            EditableTeamMembers.Remove(playerId);
        else
            EditableTeamMembers.Add(playerId);
        OnPropertyChanged(nameof(SelectedTeamInfo));
    }

    public void SelectTeamForEditing(int teamId)
    {
        var team = Teams.FirstOrDefault(t => t.Id == teamId);
        if (team is not null)
            SelectedTeam = team;
    }

    public void ReloadAll()
    {
        int? keepId = SelectedTournament?.Id;
        Tournaments.Clear();
        foreach (var t in _repo.GetAllTournaments()) Tournaments.Add(t);

        Players.Clear();
        foreach (var p in _repo.GetAllPlayers()) Players.Add(p);

        AvailablePlayers.Clear();
        foreach (var p in _repo.GetAllPlayers()) AvailablePlayers.Add(p);

        Teams.Clear();
        foreach (var t in _repo.GetAllTeams()) Teams.Add(t);

        if (keepId is int id)
            SelectedTournament = Tournaments.FirstOrDefault(t => t.Id == id) ?? SelectedTournament;
        else
            LoadCurrentTournament();
    }

    private void LoadCurrentTournament()
    {
        Participants.Clear();
        Matches.Clear();

        SelectedMatch = null;

        if (SelectedTournament is null) 
        {
            TournamentPlayerCandidates.Clear();
            TournamentTeamCandidates.Clear();
            return;
        }

        var tournament = SelectedTournament;
        IsRoundRobin = tournament.Format == TournamentFormat.RoundRobin;

        foreach (var p in _repo.GetParticipants(tournament.Id))
            Participants.Add(new ParticipantRow
            {
                Id = p.Id,
                Name = p.Name,
                RatingText = p.Rating.ToString("0.##"),
                TournamentPoints = p.TournamentPoints,
                Status = p.IsEliminated ? "Выбыл" : "Участвует"
            });

        var matches = _repo.GetMatches(tournament.Id);
        foreach (var m in matches)
        {
            Matches.Add(new MatchRow
            {
                Id = m.Id,
                RoundId = m.RoundId,
                RoundName = m.RoundName,
                Participants = FormatParticipants(m),
                State = Constants.StateName(m.State),
                Result = FormatResult(m),
                CanSetResult = m.State is MatchState.Scheduled or MatchState.Finished,
                IsFinished = m.State == MatchState.Finished,
                PlayerAId = m.PlayerAId,
                PlayerBId = m.PlayerBId
            });
        }



        // Фильтрация кандидатов: убираем тех, кто уже добавлен в турнир
        var existingNames = Participants.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        
        TournamentPlayerCandidates.Clear();
        foreach (var p in Players.Where(x => !existingNames.Contains(x.Name)))
            TournamentPlayerCandidates.Add(p);

        TournamentTeamCandidates.Clear();
        foreach (var t in Teams.Where(x => !existingNames.Contains(x.Name)))
            TournamentTeamCandidates.Add(t);

        OnPropertyChanged(nameof(IsRoundRobin));
                BuildVisualizations();
    }

    private static string FormatParticipants(Match m) => m.State switch
    {
        MatchState.Bye => $"{m.NameA} — bye (свободный проход)",
        MatchState.Pending when m.NameA.Length == 0 && m.NameB.Length == 0 => "Ожидание результатов предыдущего этапа",
        _ => $"{m.NameA} — {m.NameB}"
    };

    private static string FormatResult(Match m) => m.State switch
    {
        MatchState.Finished => $"Победил: {m.WinnerName}; проиграл: {m.LoserName}" +
                                (m.Score.Length > 0 ? $" (счёт {m.Score})" : ""),
        MatchState.Bye => "Проход без игры на следующий этап",
        _ => "—"
    };

    private void CreateTournament()
    {
        try
        {
            string name = Validator.RequireTournamentName(NewTournamentName);
            if (Tournaments.Any(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new ValidationException($"Турнир с названием «{name}» уже существует.");

            var format = (TournamentFormat)SelectedFormatIndex;
            var participantType = (ParticipantType)SelectedParticipantTypeIndex;

            var tournament = _repo.CreateTournament(name, format, participantType);
            ReloadAll();
            SelectedTournament = Tournaments.FirstOrDefault(t => t.Id == tournament.Id);
            NewTournamentName = "";
            StatusMessage = $"Создан турнир «{tournament.Name}», формат {Constants.FormatName(format)}.";
        }
        catch (ValidationException ex)
        {
            StatusMessage = "Ошибка: " + ex.Message;
            ShowError(ex);
        }
    }

    private void AddPlayer()
    {
        try
        {
            string name = Validator.RequirePlayerName(NewPlayerName);
            var player = _repo.AddPlayer(name);
            NewPlayerName = "";
            ReloadAll();
            StatusMessage = $"Зарегистрирован игрок «{player.Name}» с базовым рейтингом {Constants.BaseRating}.";
        }
        catch (ValidationException ex)
        {
            StatusMessage = "Ошибка: " + ex.Message;
            ShowError(ex);
        }
    }

    private void AddTeam()
    {
        try
        {
            string name = Validator.RequireTeamName(NewTeamName);
            var members = EditableTeamMembers.ToList();
            Validator.EnsureTeamHasMembers(members);
            var team = _repo.AddTeam(name, members);
            NewTeamName = "";
            ReloadAll();
            StatusMessage = $"Создана команда «{team.Name}» (рейтинг {team.GetRating()}).";
        }
        catch (ValidationException ex)
        {
            StatusMessage = "Ошибка: " + ex.Message;
            ShowError(ex);
        }
    }

    private void UpdateTeamComposition()
    {
        if (SelectedTeam is null)
        {
            StatusMessage = "Ошибка: выберите команду для изменения состава.";
            return;
        }
        try
        {
            var members = EditableTeamMembers.ToList();
            Validator.EnsureTeamHasMembers(members);
            _repo.UpdateTeamMembers(SelectedTeam.Id, members);
            ReloadAll();
            SelectedTeam = Teams.FirstOrDefault(t => t.Id == SelectedTeam?.Id);
            StatusMessage = $"Состав команды «{SelectedTeam?.Name}» обновлён (рейтинг {SelectedTeam?.GetRating()}).";
        }
        catch (ValidationException ex)
        {
            StatusMessage = "Ошибка: " + ex.Message;
            ShowError(ex);
        }
    }

    private void AddParticipantToTournament()
    {
        if (SelectedTournament is null) 
        {
            StatusMessage = "Ошибка: сначала выберите турнир.";
            return;
        }
        try
        {
            var type = SelectedTournament.ParticipantType;
            int refId = type == ParticipantType.Player
                ? SelectedPlayerCandidate?.Id ?? throw new ValidationException("Выберите зарегистрированного игрока из списка.")
                : SelectedTeamCandidate?.Id ?? throw new ValidationException("Выберите зарегистрированную команду из списка.");

            Results.AddParticipant(SelectedTournament.Id, type, refId);

            // После добавления участников пересобираем сетку
            Results.RebuildBracket(SelectedTournament.Id);
            LoadCurrentTournament();
            StatusMessage = $"Участник добавлен, сетка сформирована ({Participants.Count} участников).";
        }
        catch (ValidationException ex)
        {
            StatusMessage = "Ошибка: " + ex.Message;
            ShowError(ex);
        }
    }
/// <summary>Сигнал представлению перестроить доску визуализации.</summary>
public event Action? VisualizationChanged;

/// <summary>Выбор матча кликом по визуальной доске.</summary>
public void SelectMatch(MatchRow row) => SelectedMatch = row;

private void BuildVisualizations() => VisualizationChanged?.Invoke();
private void SaveMatchResult()
{
    if (SelectedTournament is null || SelectedMatch is null) return;
    try
    {
        if (!int.TryParse(ScoreA, out int a) || !int.TryParse(ScoreB, out int b))
            throw new ValidationException("Счёт должен быть двумя целыми числами (очки участника A и участника B).");
        if (a == b) throw new ValidationException("Ничья невозможна — укажите разные значения счёта.");
        if (SelectedMatch.PlayerAId is null || SelectedMatch.PlayerBId is null)
            throw new ValidationException("Участники матча ещё не определены.");

        int winnerId = a > b ? SelectedMatch.PlayerAId.Value : SelectedMatch.PlayerBId.Value;
        int loserId  = a > b ? SelectedMatch.PlayerBId.Value : SelectedMatch.PlayerAId.Value;
        string score = $"{a}:{b}";                          // порядок A:B, без переворота

        Results.RecordResult(SelectedMatch.Id, winnerId, loserId, score);
        ScoreA = ""; ScoreB = "";
        LoadCurrentTournament(); ReloadAll();
        StatusMessage = "Результат сохранён, сетка и показатели обновлены.";
    }
    catch (ValidationException ex) { StatusMessage = "Ошибка: " + ex.Message; ShowError(ex); }
}

    private void ClearMatchResult()
    {
        if (SelectedTournament is null || SelectedMatch is null) return;
        try
        {
            Results.ClearResult(SelectedMatch.Id);
            LoadCurrentTournament();
            ReloadAll();
            StatusMessage = "Результат отменён, связанные показатели пересчитаны.";
        }
        catch (ValidationException ex)
        {
            StatusMessage = "Ошибка: " + ex.Message;
            ShowError(ex);
        }
    }

private void CancelMatchEdit()
{
    ScoreA = "";
    ScoreB = "";
    StatusMessage = "Внесение результата отменено, данные матча не изменены.";
}

    private static void ShowError(Exception ex) =>
        System.Windows.MessageBox.Show(ex.Message, "Ошибка ввода данных",
            System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);

    public TournamentRepository Repository => _repo;
    // ------------------------------------------------------------------
    // Визуализация сетки турнира
    // ------------------------------------------------------------------


    /// <summary>Перестраивает визуальные представления сетки в зависимости от формата.</summary>


    /// <summary>Строит матрицу для кругового турнира (Round Robin).</summary>
 

    /// <summary>Строит древовидную структуру для Single/Double Elimination.</summary>
    // ------------------------------------------------------------------
    // Удаление сущностей
    // ------------------------------------------------------------------

    private void DeleteTournament()
    {
        if (SelectedTournament is null) return;
        var result = System.Windows.MessageBox.Show($"Вы действительно хотите удалить турнир «{SelectedTournament.Name}» и все его матчи?", "Подтверждение удаления", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
        if (result == System.Windows.MessageBoxResult.Yes)
        {
            _repo.DeleteTournament(SelectedTournament.Id);
            SelectedTournament = null; // Сбросит выбор и очистит вкладки
            ReloadAll();
            StatusMessage = "Турнир и все связанные данные успешно удалены.";
        }
    }

    private void DeletePlayer()
    {
        if (SelectedPlayer is null) return;
        
        var allParticipants = _repo.GetAllTournaments().SelectMany(t => _repo.GetParticipants(t.Id)).ToList();
        bool isUsed = allParticipants.Any(p => p.Type == ParticipantType.Player && p.RefId == SelectedPlayer.Id);
        Validator.EnsureEntityNotUsedInTournaments(isUsed, "игрока", SelectedPlayer.Name);

        var result = System.Windows.MessageBox.Show($"Вы действительно хотите удалить игрока «{SelectedPlayer.Name}» из системы?", "Подтверждение удаления", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
        if (result == System.Windows.MessageBoxResult.Yes)
        {
            // Запоминаем команды, в которых состоял игрок, чтобы обновить их рейтинг в турнирах
            var affectedTeams = Teams.Where(t => t.MemberPlayerIds.Contains(SelectedPlayer.Id)).ToList();
            _repo.DeletePlayer(SelectedPlayer.Id);
            
            foreach (var team in affectedTeams)
            {
                var updatedTeam = _repo.GetTeam(team.Id);
                foreach (var t in Tournaments)
                {
                    var part = _repo.GetParticipants(t.Id).FirstOrDefault(p => p.Type == ParticipantType.Team && p.RefId == team.Id);
                    if (part != null)
                        _repo.SetParticipantRating(part.Id, updatedTeam.GetRating());
                }
            }
            
            ReloadAll();
            StatusMessage = "Игрок успешно удален из системы.";
        }
    }

    private void DeleteTeam()
    {
        if (SelectedTeam is null) return;
        
        var allParticipants = _repo.GetAllTournaments().SelectMany(t => _repo.GetParticipants(t.Id)).ToList();
        bool isUsed = allParticipants.Any(p => p.Type == ParticipantType.Team && p.RefId == SelectedTeam.Id);
        Validator.EnsureEntityNotUsedInTournaments(isUsed, "команду", SelectedTeam.Name);

        var result = System.Windows.MessageBox.Show($"Вы действительно хотите удалить команду «{SelectedTeam.Name}»?", "Подтверждение удаления", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
        if (result == System.Windows.MessageBoxResult.Yes)
        {
            _repo.DeleteTeam(SelectedTeam.Id);
            SelectedTeam = null;
            ReloadAll();
            StatusMessage = "Команда успешно удалена.";
        }
    }

    private void RemoveParticipantFromTournament()
    {
        if (SelectedTournament is null || SelectedParticipant is null) return;
        
        var result = System.Windows.MessageBox.Show($"Исключить «{SelectedParticipant.Name}» из турнира «{SelectedTournament.Name}»? Сетка будет пересобрана.", "Подтверждение", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
        if (result == System.Windows.MessageBoxResult.Yes)
        {
            try
            {
                _repo.RemoveParticipant(SelectedTournament.Id, SelectedParticipant.Id);
                Results.RebuildBracket(SelectedTournament.Id);
                LoadCurrentTournament();
                StatusMessage = $"Участник исключен, сетка пересобрана ({Participants.Count} участников).";
            }
            catch (Exception ex)
            {
                StatusMessage = "Ошибка: " + ex.Message;
                ShowError(ex);
            }
        }
    }
  

    // Методы открытия матчей из визуализации (без переключения вкладок)
}