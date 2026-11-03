using TournamentApp.Data;

namespace TournamentApp.Core;

/// <summary>
/// Модуль обработки результатов матчей (п. 5.1.15 – 5.1.17, 5.1.27 – 5.1.30 ТЗ).
/// Фиксирует победителя, проигравшего и счёт, обеспечивает исправление результатов
/// и автоматическое обновление связанных данных турнира.
/// </summary>
public class MatchResultService
{
    private readonly TournamentRepository _repo;
    private readonly BracketGenerator _brackets;
    private readonly RatingCalculator _ratings;

    public MatchResultService(TournamentRepository repo)
    {
        _repo = repo;
        _brackets = new BracketGenerator(repo);
        _ratings = new RatingCalculator(repo);
    }

    /// <summary>
    /// Фиксирует результат матча. Победитель обязателен (п. 5.2.4 ТЗ), счёт необязателен (п. 5.1.16 ТЗ).
    /// Все изменения выполняются в одной транзакции, чтобы при сбое не осталось частичных данных (п. 5.2.8 ТЗ).
    /// </summary>
    public void RecordResult(int matchId, int winnerParticipantId, int loserParticipantId, string? score)
    {
        Validator.EnsureMatchResult(winnerParticipantId, loserParticipantId);
        var normalizedScore = Validator.NormalizeScore(score);

        var match = _repo.GetMatch(matchId);
        if (match.State == MatchState.Bye || match.State == MatchState.Pending)
            throw new ValidationException("Нельзя зафиксировать результат матча, участники которого ещё не определены.");

        // Результат должен относиться к реальным участникам этого матча.
        var participants = _repo.GetParticipants(match.TournamentId);
        var winner = participants.FirstOrDefault(p => p.Id == winnerParticipantId)
                     ?? throw new ValidationException("Победитель не является участником данного турнира.");
        var loser = participants.FirstOrDefault(p => p.Id == loserParticipantId)
                    ?? throw new ValidationException("Проигравший не является участником данного турнира.");

        bool isRealDuel = match.PlayerAId != null && match.PlayerBId != null;
        if (!isRealDuel)
            throw new ValidationException("Результат можно фиксировать только для матча с двумя участниками.");

        if (winner.Id != match.PlayerAId && winner.Id != match.PlayerBId)
            throw new ValidationException($"«{winner.Name}» не участвует в этом матче.");
        if (loser.Id != match.PlayerAId && loser.Id != match.PlayerBId)
            throw new ValidationException($"«{loser.Name}» не участвует в этом матче.");

        using var tx = _repo.BeginTransaction();

        // Если матч уже был завершён — сначала откатываем его влияние (режим исправления результата).
        if (match.State == MatchState.Finished)
        {
            _brackets.RemoveAdvance(match);
            _ratings.RevertMatchResult(match);
        }

        _repo.SetMatchResult(matchId, winner.Id, loser.Id, normalizedScore);

        var updated = _repo.GetMatch(matchId);
        _ratings.ApplyMatchResult(updated);
        _brackets.AdvanceWinner(updated);

        // Автоматический пересчёт турнирных очков по фактическим победам (п. 5.1.27 ТЗ).
        foreach (var p in _repo.GetParticipants(match.TournamentId))
            _ratings.RecalculateTournamentPoints(match.TournamentId, p.Id);

        tx.Commit();
    }

    /// <summary>Отменяет ранее зафиксированный результат матча (п. 5.1.29 ТЗ).</summary>
    public void ClearResult(int matchId)
    {
        var match = _repo.GetMatch(matchId);
        if (match.State != MatchState.Finished)
            throw new ValidationException("Матч не имеет зафиксированного результата.");

        using var tx = _repo.BeginTransaction();
        _brackets.RemoveAdvance(match);
        _ratings.RevertMatchResult(match);
        _repo.ClearMatchResult(matchId);

        foreach (var p in _repo.GetParticipants(match.TournamentId))
            _ratings.RecalculateTournamentPoints(match.TournamentId, p.Id);

        tx.Commit();
    }

    /// <summary>
    /// Полная пересборка сетки турнира без изменения рейтингов игроков
    /// (используется после добавления/удаления участников).
    /// </summary>
    public void RebuildBracket(int tournamentId)
    {
        using var tx = _repo.BeginTransaction();
        _repo.DeleteRoundsAndMatches(tournamentId);
        _repo.ResetParticipantStates(tournamentId);
        _brackets.InitializeTournament(tournamentId);
        tx.Commit();
    }

    /// <summary>Добавляет участника в турнир с проверкой дублирования наименований (п. 5.2.3 ТЗ).</summary>
    public Participant AddParticipant(int tournamentId, ParticipantType type, int refId)
    {
        var tournament = _repo.GetTournament(tournamentId);
        if (tournament.ParticipantType != type)
            throw new ValidationException($"В турнир типа «{Constants.ParticipantTypeName(tournament.ParticipantType)}»" +
                                          $" нельзя добавить участника типа «{Constants.ParticipantTypeName(type)}».");

        string name = type == ParticipantType.Player ? _repo.GetPlayer(refId).Name : _repo.GetTeam(refId).Name;
        Validator.RequireName(name, "наименование участника");

        var existing = _repo.GetParticipants(tournamentId);
        Validator.EnsureNoDuplicateParticipant(existing.Select(p => p.Name), name);

        double rating = type == ParticipantType.Player ? _repo.GetPlayer(refId).Rating : _repo.GetTeam(refId).GetRating();
        return _repo.AddParticipant(tournamentId, type, refId, name, rating);
    }
}
using TournamentApp.Data;

namespace TournamentApp.Core;

/// <summary>
/// Модуль обработки результатов матчей (п. 5.1.15 – 5.1.17, 5.1.27 – 5.1.30 ТЗ).
/// Фиксирует победителя, проигравшего и счёт, обеспечивает исправление результатов
/// и автоматическое обновление связанных данных турнира.
/// </summary>
public class MatchResultService
{
    private readonly TournamentRepository _repo;
    private readonly BracketGenerator _brackets;
    private readonly RatingCalculator _ratings;

    public MatchResultService(TournamentRepository repo)
    {
        _repo = repo;
        _brackets = new BracketGenerator(repo);
        _ratings = new RatingCalculator(repo);
    }

    /// <summary>
    /// Фиксирует результат матча. Победитель обязателен (п. 5.2.4 ТЗ), счёт необязателен (п. 5.1.16 ТЗ).
    /// Все изменения выполняются в одной транзакции, чтобы при сбое не осталось частичных данных (п. 5.2.8 ТЗ).
    /// </summary>
    public void RecordResult(int matchId, int winnerParticipantId, int loserParticipantId, string? score)
    {
        Validator.EnsureMatchResult(winnerParticipantId, loserParticipantId);
        var normalizedScore = Validator.NormalizeScore(score);

        var match = _repo.GetMatch(matchId);
        if (match.State == MatchState.Bye || match.State == MatchState.Pending)
            throw new ValidationException("Нельзя зафиксировать результат матча, участники которого ещё не определены.");

        // Результат должен относиться к реальным участникам этого матча.
        var participants = _repo.GetParticipants(match.TournamentId);
        var winner = participants.FirstOrDefault(p => p.Id == winnerParticipantId)
                     ?? throw new ValidationException("Победитель не является участником данного турнира.");
        var loser = participants.FirstOrDefault(p => p.Id == loserParticipantId)
                    ?? throw new ValidationException("Проигравший не является участником данного турнира.");

        bool isRealDuel = match.PlayerAId != null && match.PlayerBId != null;
        if (!isRealDuel)
            throw new ValidationException("Результат можно фиксировать только для матча с двумя участниками.");

        if (winner.Id != match.PlayerAId && winner.Id != match.PlayerBId)
            throw new ValidationException($"«{winner.Name}» не участвует в этом матче.");
        if (loser.Id != match.PlayerAId && loser.Id != match.PlayerBId)
            throw new ValidationException($"«{loser.Name}» не участвует в этом матче.");

        using var tx = _repo.BeginTransaction();

        // Если матч уже был завершён — сначала откатываем его влияние (режим исправления результата).
        if (match.State == MatchState.Finished)
        {
            _brackets.RemoveAdvance(match);
            _ratings.RevertMatchResult(match);
        }

        _repo.SetMatchResult(matchId, winner.Id, loser.Id, normalizedScore);

        var updated = _repo.GetMatch(matchId);
        _ratings.ApplyMatchResult(updated);
        _brackets.AdvanceWinner(updated);

        // Автоматический пересчёт турнирных очков по фактическим победам (п. 5.1.27 ТЗ).
        foreach (var p in _repo.GetParticipants(match.TournamentId))
            _ratings.RecalculateTournamentPoints(match.TournamentId, p.Id);

        tx.Commit();
    }

    /// <summary>Отменяет ранее зафиксированный результат матча (п. 5.1.29 ТЗ).</summary>
    public void ClearResult(int matchId)
    {
        var match = _repo.GetMatch(matchId);
        if (match.State != MatchState.Finished)
            throw new ValidationException("Матч не имеет зафиксированного результата.");

        using var tx = _repo.BeginTransaction();
        _brackets.RemoveAdvance(match);
        _ratings.RevertMatchResult(match);
        _repo.ClearMatchResult(matchId);

        foreach (var p in _repo.GetParticipants(match.TournamentId))
            _ratings.RecalculateTournamentPoints(match.TournamentId, p.Id);

        tx.Commit();
    }

    /// <summary>
    /// Полная пересборка сетки турнира без изменения рейтингов игроков
    /// (используется после добавления/удаления участников).
    /// </summary>
    public void RebuildBracket(int tournamentId)
    {
        using var tx = _repo.BeginTransaction();
        _repo.DeleteRoundsAndMatches(tournamentId);
        _repo.ResetParticipantStates(tournamentId);
        _brackets.InitializeTournament(tournamentId);
        tx.Commit();
    }

    /// <summary>Добавляет участника в турнир с проверкой дублирования наименований (п. 5.2.3 ТЗ).</summary>
    public Participant AddParticipant(int tournamentId, ParticipantType type, int refId)
    {
        var tournament = _repo.GetTournament(tournamentId);
        if (tournament.ParticipantType != type)
            throw new ValidationException($"В турнир типа «{Constants.ParticipantTypeName(tournament.ParticipantType)}»" +
                                          $" нельзя добавить участника типа «{Constants.ParticipantTypeName(type)}».");

        string name = type == ParticipantType.Player ? _repo.GetPlayer(refId).Name : _repo.GetTeam(refId).Name;
        Validator.RequireName(name, "наименование участника");

        var existing = _repo.GetParticipants(tournamentId);
        Validator.EnsureNoDuplicateParticipant(existing.Select(p => p.Name), name);

        double rating = type == ParticipantType.Player ? _repo.GetPlayer(refId).Rating : _repo.GetTeam(refId).GetRating();
        return _repo.AddParticipant(tournamentId, type, refId, name, rating);
    }
}
