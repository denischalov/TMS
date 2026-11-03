using TournamentApp.Data;

namespace TournamentApp.Core;

/// <summary>
/// Модуль расчёта рейтинга и турнирных очков (п. 5.1.18 – 5.1.23 ТЗ).
/// Рейтинг игрока изменяется только по результатам сыгранных матчей:
/// победа +Δ, поражение −Δ. Bye не влияет ни на очки, ни на рейтинг (п. 5.1.14, 5.6.4 ТЗ).
/// Сохранённый счёт матча в расчётах не участвует (п. 5.1.17 ТЗ).
/// </summary>
public class RatingCalculator
{
    private readonly TournamentRepository _repo;

    public RatingCalculator(TournamentRepository repo) => _repo = repo;

    /// <summary>Изменяет рейтинг реального игрока на указанную дельту.</summary>
    public void ApplyPlayerDelta(int playerId, int delta)
    {
        var player = _repo.GetPlayer(playerId);
        _repo.SetPlayerRating(playerId, player.Rating + delta);
    }

    /// <summary>
    /// Применяет результат завершённого матча: начисляет турнирные очки победителю
    /// и корректирует рейтинги участников.
    /// В командном турнире победа команды учитывается как личная победа каждого игрока состава (п. 5.1.20 ТЗ).
    /// </summary>
    public void ApplyMatchResult(Match match)
    {
        if (match.State != MatchState.Finished || match.WinnerParticipantId is null || match.LoserParticipantId is null)
            return; // bye и незавершённые матчи не влияют на показатели

        var winner = _repo.GetParticipant(match.WinnerParticipantId.Value);
        var loser = _repo.GetParticipant(match.LoserParticipantId.Value);

        // Турнирные очки текущего турнира = количество побед в матчах этого турнира (п. 5.1.22 ТЗ).
        _repo.AddTournamentPoints(winner.Id, +1);

        var tournament = _repo.GetTournament(match.TournamentId);
        if (tournament.ParticipantType == ParticipantType.Player)
        {
            ApplyPlayerDelta(winner.RefId, +Constants.RatingDeltaPerMatch);
            ApplyPlayerDelta(loser.RefId, -Constants.RatingDeltaPerMatch);
        }
        else
        {
            foreach (var team in new[] { _repo.GetTeam(winner.RefId), _repo.GetTeam(loser.RefId) })
                foreach (var playerId in team.MemberPlayerIds)
                    ApplyPlayerDelta(playerId, team.Id == winner.RefId
                        ? +Constants.RatingDeltaPerMatch
                        : -Constants.RatingDeltaPerMatch);
        }

        RefreshRatings(match.TournamentId);
    }

    /// <summary>Отменяет влияние результата матча (при исправлении результата — п. 5.1.29, 5.1.30 ТЗ).</summary>
    public void RevertMatchResult(Match match)
    {
        if (match.State != MatchState.Finished || match.WinnerParticipantId is null || match.LoserParticipantId is null)
            return;

        var winner = _repo.GetParticipant(match.WinnerParticipantId.Value);
        var loser = _repo.GetParticipant(match.LoserParticipantId.Value);

        _repo.AddTournamentPoints(winner.Id, -1);

        var tournament = _repo.GetTournament(match.TournamentId);
        if (tournament.ParticipantType == ParticipantType.Player)
        {
            ApplyPlayerDelta(winner.RefId, -Constants.RatingDeltaPerMatch);
            ApplyPlayerDelta(loser.RefId, +Constants.RatingDeltaPerMatch);
        }
        else
        {
            foreach (var team in new[] { _repo.GetTeam(winner.RefId), _repo.GetTeam(loser.RefId) })
                foreach (var playerId in team.MemberPlayerIds)
                    ApplyPlayerDelta(playerId, team.Id == winner.RefId
                        ? -Constants.RatingDeltaPerMatch
                        : +Constants.RatingDeltaPerMatch);
        }

        RefreshRatings(match.TournamentId);
    }

    /// <summary>
    /// Обновляет отображаемые рейтинги участников турнира: для игроков — текущий рейтинг,
    /// для команд — среднее арифметическое рейтингов состава (п. 5.1.21 ТЗ).
    /// </summary>
    public void RefreshRatings(int tournamentId)
    {
        var tournament = _repo.GetTournament(tournamentId);
        foreach (var p in _repo.GetParticipants(tournamentId))
        {
            double rating = tournament.ParticipantType == ParticipantType.Player
                ? _repo.GetPlayer(p.RefId).Rating
                : _repo.GetTeam(p.RefId).GetRating();

            if (Math.Abs(rating - p.Rating) > double.Epsilon)
                _repo.SetParticipantRating(p.Id, rating);
        }
    }

    /// <summary>Пересчитывает турнирные очки участника как фактическое число его побед в турнире.</summary>
    public void RecalculateTournamentPoints(int tournamentId, int participantId)
    {
        int wins = _repo.CountWins(tournamentId, participantId);
        _repo.SetTournamentPoints(participantId, wins);
    }
}
