using System.Globalization;
using Microsoft.Data.Sqlite;
using TournamentApp.Core;

namespace TournamentApp.Data;

/// <summary>
/// Репозиторий модуля хранения данных. Инкапсулирует SQL-доступ к SQLite,
/// обеспечивает целостность связанных данных (п. 5.5.4 ТЗ) и восстановление
/// состояния при повторном запуске приложения (п. 5.5.5 ТЗ).
/// </summary>
public class TournamentRepository
{
    private readonly Db _db;
    private SqliteTransaction? _currentTransaction;

    public TournamentRepository(Db db) => _db = db;

    // ------------------------------------------------------------------
    // Транзакции (п. 5.2.8 ТЗ)
    // ------------------------------------------------------------------

    public TransactionScope BeginTransaction()
    {
        if (_currentTransaction is not null)
            throw new InvalidOperationException("Транзакция уже начата.");
        var connection = _db.Open();
        _currentTransaction = connection.BeginTransaction();
        return new TransactionScope(this);
    }

    internal bool IsInTransaction => _currentTransaction is not null;

    internal void CommitCurrent()
    {
        if (_currentTransaction is null) return;
        // ИСПРАВЛЕНИЕ NRE: Сохраняем ссылку на соединение ДО вызова Commit
        var conn = _currentTransaction.Connection; 
        try
        {
            _currentTransaction.Commit();
        }
        finally
        {
            _currentTransaction.Dispose();
            _currentTransaction = null;
            conn?.Dispose();
        }
    }

    internal void RollbackCurrent()
    {
        if (_currentTransaction is null) return;
        // ИСПРАВЛЕНИЕ NRE: Сохраняем ссылку на соединение ДО вызова Rollback
        var conn = _currentTransaction.Connection;
        try
        {
            _currentTransaction.Rollback();
        }
        finally
        {
            _currentTransaction.Dispose();
            _currentTransaction = null;
            conn?.Dispose();
        }
    }

    public sealed class TransactionScope : IDisposable
    {
        private readonly TournamentRepository _repo;
        private bool _committed;

        internal TransactionScope(TournamentRepository repo) => _repo = repo;

        public void Commit()
        {
            _repo.CommitCurrent();
            _committed = true;
        }

        public void Dispose()
        {
            if (!_committed) _repo.RollbackCurrent();
        }
    }

    // ------------------------------------------------------------------
    // Умная обертка для команд: предотвращает утечку соединений
    // ------------------------------------------------------------------
    
    private readonly struct CommandScope : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly bool _ownsConnection;
        public SqliteCommand Command { get; }

        public CommandScope(TournamentRepository repo, string sql)
        {
            if (repo._currentTransaction != null)
            {
                _connection = repo._currentTransaction.Connection;
                _ownsConnection = false;
            }
            else
            {
                _connection = repo._db.Open();
                _ownsConnection = true;
            }
            Command = _connection.CreateCommand();
            Command.CommandText = sql;
            if (repo._currentTransaction != null)
                Command.Transaction = repo._currentTransaction;
        }

        public void Dispose()
        {
            Command.Dispose();
            if (_ownsConnection)
                _connection.Dispose();
        }
    }

    // ------------------------------------------------------------------
    // Игроки (п. 5.1.4, 5.1.5, 5.1.18 ТЗ)
    // ------------------------------------------------------------------

    public Player AddPlayer(string name)
    {
        Validator.EnsureNoDuplicatePlayerName(GetAllPlayers().Select(p => p.Name), name);
        using var scope = new CommandScope(this, "INSERT INTO players(name, rating) VALUES ($n, $r); SELECT last_insert_rowid();");
        var cmd = scope.Command;
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$r", Constants.BaseRating);
        var id = Convert.ToInt32(cmd.ExecuteScalar());
        return new Player { Id = id, Name = name, Rating = Constants.BaseRating };
    }

    public List<Player> GetAllPlayers()
    {
        var list = new List<Player>();
        using var scope = new CommandScope(this, "SELECT id, name, rating FROM players ORDER BY name COLLATE NOCASE");
        using var reader = scope.Command.ExecuteReader();
        while (reader.Read())
            list.Add(new Player
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Rating = reader.GetInt32(2)
            });
        return list;
    }

    public Player GetPlayer(int id)
    {
        using var scope = new CommandScope(this, "SELECT id, name, rating FROM players WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$id", id);
        using var reader = scope.Command.ExecuteReader();
        if (!reader.Read()) throw new ValidationException($"Игрок с идентификатором {id} не найден.");
        return new Player { Id = reader.GetInt32(0), Name = reader.GetString(1), Rating = reader.GetInt32(2) };
    }

    public void SetPlayerRating(int playerId, int rating)
    {
        using var scope = new CommandScope(this, "UPDATE players SET rating=$r WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$r", rating);
        scope.Command.Parameters.AddWithValue("$id", playerId);
        scope.Command.ExecuteNonQuery();
    }

    // ------------------------------------------------------------------
    // Команды и составы (п. 5.1.7, 5.1.8, 5.1.21 ТЗ)
    // ------------------------------------------------------------------

    public Team AddTeam(string name, IReadOnlyList<int> memberIds)
    {
        Validator.EnsureTeamHasMembers(memberIds);
        Validator.EnsureNoDuplicateTeamName(GetAllTeams().Select(t => t.Name), name);

        using var scope = new CommandScope(this, "INSERT INTO teams(name) VALUES ($n); SELECT last_insert_rowid();");
        scope.Command.Parameters.AddWithValue("$n", name);
        var id = Convert.ToInt32(scope.Command.ExecuteScalar());

        foreach (var pid in memberIds.Distinct())
        {
            using var insScope = new CommandScope(this, "INSERT INTO team_members(team_id, player_id) VALUES ($t, $p)");
            insScope.Command.Parameters.AddWithValue("$t", id);
            insScope.Command.Parameters.AddWithValue("$p", pid);
            insScope.Command.ExecuteNonQuery();
        }
        return GetTeam(id);
    }

    public void UpdateTeamMembers(int teamId, IReadOnlyList<int> memberIds)
    {
        Validator.EnsureTeamHasMembers(memberIds);
        using (var delScope = new CommandScope(this, "DELETE FROM team_members WHERE team_id=$t"))
        {
            delScope.Command.Parameters.AddWithValue("$t", teamId);
            delScope.Command.ExecuteNonQuery();
        }
        foreach (var pid in memberIds.Distinct())
        {
            using var insScope = new CommandScope(this, "INSERT INTO team_members(team_id, player_id) VALUES ($t, $p)");
            insScope.Command.Parameters.AddWithValue("$t", teamId);
            insScope.Command.Parameters.AddWithValue("$p", pid);
            insScope.Command.ExecuteNonQuery();
        }
    }

    public List<Team> GetAllTeams()
    {
        var list = new List<Team>();
        using var scope = new CommandScope(this, "SELECT id, name FROM teams ORDER BY name COLLATE NOCASE");
        using var reader = scope.Command.ExecuteReader();
        while (reader.Read())
            list.Add(new Team { Id = reader.GetInt32(0), Name = reader.GetString(1) });
        foreach (var team in list)
            FillTeamMembers(team);
        return list;
    }

    public Team GetTeam(int id)
    {
        Team team;
        using (var scope = new CommandScope(this, "SELECT id, name FROM teams WHERE id=$id"))
        {
            scope.Command.Parameters.AddWithValue("$id", id);
            using var reader = scope.Command.ExecuteReader();
            if (!reader.Read()) throw new ValidationException($"Команда с идентификатором {id} не найдена.");
            team = new Team { Id = reader.GetInt32(0), Name = reader.GetString(1) };
        }
        FillTeamMembers(team);
        return team;
    }

    private void FillTeamMembers(Team team)
    {
        using var scope = new CommandScope(this,
            @"SELECT p.id, p.name, p.rating FROM team_members tm
              JOIN players p ON p.id = tm.player_id
              WHERE tm.team_id=$t ORDER BY p.name COLLATE NOCASE");
        scope.Command.Parameters.AddWithValue("$t", team.Id);
        using var reader = scope.Command.ExecuteReader();
        while (reader.Read())
        {
            team.MemberPlayerIds.Add(reader.GetInt32(0));
            team.MemberNames.Add(reader.GetString(1));
            team.MemberRatings.Add(reader.GetInt32(2));
        }
    }

    // ------------------------------------------------------------------
    // Турниры (п. 5.1.1 – 5.1.3, 5.1.26 ТЗ)
    // ------------------------------------------------------------------

    public Tournament CreateTournament(string name, TournamentFormat format, ParticipantType participantType)
    {
        using var scope = new CommandScope(this,
            @"INSERT INTO tournaments(name, format, participant_type, created_at_utc)
              VALUES ($n, $f, $p, $c); SELECT last_insert_rowid();");
        var cmd = scope.Command;
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$f", (int)format);
        cmd.Parameters.AddWithValue("$p", (int)participantType);
        cmd.Parameters.AddWithValue("$c", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
        var id = Convert.ToInt32(cmd.ExecuteScalar());
        return new Tournament
        {
            Id = id,
            Name = name,
            Format = format,
            ParticipantType = participantType
        };
    }

    public List<Tournament> GetAllTournaments()
    {
        var list = new List<Tournament>();
        using var scope = new CommandScope(this, "SELECT id, name, format, participant_type, created_at_utc FROM tournaments ORDER BY id DESC");
        using var reader = scope.Command.ExecuteReader();
        while (reader.Read())
        {
            DateTime.TryParse(reader.GetString(4), CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var created);
            list.Add(new Tournament
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Format = (TournamentFormat)reader.GetInt32(2),
                ParticipantType = (ParticipantType)reader.GetInt32(3),
                CreatedAtUtc = created
            });
        }
        return list;
    }

    public Tournament GetTournament(int id)
    {
        using var scope = new CommandScope(this, "SELECT id, name, format, participant_type, created_at_utc FROM tournaments WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$id", id);
        using var reader = scope.Command.ExecuteReader();
        if (!reader.Read()) throw new ValidationException($"Турнир с идентификатором {id} не найден.");
        DateTime.TryParse(reader.GetString(4), CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out var created);
        return new Tournament
        {
            Id = reader.GetInt32(0),
            Name = reader.GetString(1),
            Format = (TournamentFormat)reader.GetInt32(2),
            ParticipantType = (ParticipantType)reader.GetInt32(3),
            CreatedAtUtc = created
        };
    }

    // ------------------------------------------------------------------
    // Участники турнира (п. 5.1.6, 5.1.23 ТЗ)
    // ------------------------------------------------------------------

    public Participant AddParticipant(int tournamentId, ParticipantType type, int refId, string name, double rating)
    {
        using var scope = new CommandScope(this,
            @"INSERT INTO participants(tournament_id, type, ref_id, name, rating)
              VALUES ($t, $ty, $r, $n, $rt); SELECT last_insert_rowid();");
        var cmd = scope.Command;
        cmd.Parameters.AddWithValue("$t", tournamentId);
        cmd.Parameters.AddWithValue("$ty", (int)type);
        cmd.Parameters.AddWithValue("$r", refId);
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$rt", rating);
        var id = Convert.ToInt32(cmd.ExecuteScalar());
        return new Participant
        {
            Id = id, TournamentId = tournamentId, Type = type, RefId = refId,
            Name = name, Rating = rating
        };
    }

    public List<Participant> GetParticipants(int tournamentId)
    {
        var list = new List<Participant>();
        using var scope = new CommandScope(this,
            @"SELECT id, tournament_id, type, ref_id, name, rating, losses, is_eliminated, tournament_points
              FROM participants WHERE tournament_id=$t ORDER BY tournament_points DESC, rating DESC, name");
        scope.Command.Parameters.AddWithValue("$t", tournamentId);
        using var reader = scope.Command.ExecuteReader();
        while (reader.Read())
            list.Add(new Participant
            {
                Id = reader.GetInt32(0),
                TournamentId = reader.GetInt32(1),
                Type = (ParticipantType)reader.GetInt32(2),
                RefId = reader.GetInt32(3),
                Name = reader.GetString(4),
                Rating = reader.GetDouble(5),
                Losses = reader.GetInt32(6),
                IsEliminated = reader.GetInt32(7) != 0,
                TournamentPoints = reader.GetInt32(8)
            });
        return list;
    }

    public Participant GetParticipant(int id)
    {
        using var scope = new CommandScope(this,
            @"SELECT id, tournament_id, type, ref_id, name, rating, losses, is_eliminated, tournament_points
              FROM participants WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$id", id);
        using var reader = scope.Command.ExecuteReader();
        if (!reader.Read()) throw new ValidationException($"Участник с идентификатором {id} не найден.");
        return new Participant
        {
            Id = reader.GetInt32(0),
            TournamentId = reader.GetInt32(1),
            Type = (ParticipantType)reader.GetInt32(2),
            RefId = reader.GetInt32(3),
            Name = reader.GetString(4),
            Rating = reader.GetDouble(5),
            Losses = reader.GetInt32(6),
            IsEliminated = reader.GetInt32(7) != 0,
            TournamentPoints = reader.GetInt32(8)
        };
    }

    public void SetParticipantRating(int participantId, double rating)
    {
        using var scope = new CommandScope(this, "UPDATE participants SET rating=$r WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$r", rating);
        scope.Command.Parameters.AddWithValue("$id", participantId);
        scope.Command.ExecuteNonQuery();
    }

    public void SetParticipantLosses(int participantId, int losses)
    {
        using var scope = new CommandScope(this, "UPDATE participants SET losses=$l WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$l", losses);
        scope.Command.Parameters.AddWithValue("$id", participantId);
        scope.Command.ExecuteNonQuery();
    }

    public void SetParticipantEliminated(int participantId, bool eliminated)
    {
        using var scope = new CommandScope(this, "UPDATE participants SET is_eliminated=$e WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$e", eliminated ? 1 : 0);
        scope.Command.Parameters.AddWithValue("$id", participantId);
        scope.Command.ExecuteNonQuery();
    }

    public void AddTournamentPoints(int participantId, int delta)
    {
        using var scope = new CommandScope(this, "UPDATE participants SET tournament_points = tournament_points + $d WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$d", delta);
        scope.Command.Parameters.AddWithValue("$id", participantId);
        scope.Command.ExecuteNonQuery();
    }

    public void SetTournamentPoints(int participantId, int points)
    {
        using var scope = new CommandScope(this, "UPDATE participants SET tournament_points=$p WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$p", points);
        scope.Command.Parameters.AddWithValue("$id", participantId);
        scope.Command.ExecuteNonQuery();
    }

    public int CountWins(int tournamentId, int participantId)
    {
        using var scope = new CommandScope(this,
            @"SELECT COUNT(*) FROM matches
              WHERE tournament_id=$t AND state=$st AND winner_participant_id=$p");
        scope.Command.Parameters.AddWithValue("$t", tournamentId);
        scope.Command.Parameters.AddWithValue("$st", (int)MatchState.Finished);
        scope.Command.Parameters.AddWithValue("$p", participantId);
        return Convert.ToInt32(scope.Command.ExecuteScalar());
    }

    public void ResetParticipantStates(int tournamentId)
    {
        using var scope = new CommandScope(this,
            @"UPDATE participants SET tournament_points=0, losses=0, is_eliminated=0 WHERE tournament_id=$t");
        scope.Command.Parameters.AddWithValue("$t", tournamentId);
        scope.Command.ExecuteNonQuery();
    }

    // ------------------------------------------------------------------
    // Этапы и матчи (п. 5.1.9 – 5.1.11, 5.1.24, 5.1.25 ТЗ)
    // ------------------------------------------------------------------

    public TournamentRound AddRound(int tournamentId, BracketKind bracket, int roundNumber, string name)
    {
        using var scope = new CommandScope(this,
            @"INSERT INTO rounds(tournament_id, bracket, round_number, name)
              VALUES ($t, $b, $n, $nm); SELECT last_insert_rowid();");
        var cmd = scope.Command;
        cmd.Parameters.AddWithValue("$t", tournamentId);
        cmd.Parameters.AddWithValue("$b", (int)bracket);
        cmd.Parameters.AddWithValue("$n", roundNumber);
        cmd.Parameters.AddWithValue("$nm", name);
        var id = Convert.ToInt32(cmd.ExecuteScalar());
        return new TournamentRound
        {
            Id = id, TournamentId = tournamentId, Bracket = bracket, RoundNumber = roundNumber, Name = name
        };
    }

    public Match AddMatch(int tournamentId, int roundId, int? aId, int? bId, MatchState state,
                          int slotIndex = 1, int groupRound = 0)
    {
        using var scope = new CommandScope(this,
            @"INSERT INTO matches(tournament_id, round_id, slot_index, player_a_id, player_b_id, state, group_round)
              VALUES ($t, $r, $s, $a, $b, $st, $g); SELECT last_insert_rowid();");
        var cmd = scope.Command;
        cmd.Parameters.AddWithValue("$t", tournamentId);
        cmd.Parameters.AddWithValue("$r", roundId);
        cmd.Parameters.AddWithValue("$s", slotIndex);
        cmd.Parameters.AddWithValue("$a", (object?)aId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$b", (object?)bId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$st", (int)state);
        cmd.Parameters.AddWithValue("$g", groupRound);
        var id = Convert.ToInt32(cmd.ExecuteScalar());
        return new Match
        {
            Id = id, TournamentId = tournamentId, RoundId = roundId, SlotIndex = slotIndex,
            PlayerAId = aId, PlayerBId = bId, State = state, GroupRound = groupRound
        };
    }

    public List<Match> GetMatches(int tournamentId)
    {
        var list = new List<Match>();
        using var scope = new CommandScope(this,
            @"SELECT m.id, m.tournament_id, m.round_id, m.slot_index, m.player_a_id, m.player_b_id,
                     m.winner_to_match_id, m.loser_to_match_id, m.winner_participant_id, m.loser_participant_id,
                     m.score, m.state, m.group_round,
                     COALESCE(pa.name,''), COALESCE(pb.name,''), COALESCE(w.name,''), COALESCE(l.name,''),
                     COALESCE(r.name,'')
              FROM matches m
              LEFT JOIN participants pa ON pa.id = m.player_a_id
              LEFT JOIN participants pb ON pb.id = m.player_b_id
              LEFT JOIN participants w  ON w.id  = m.winner_participant_id
              LEFT JOIN participants l  ON l.id  = m.loser_participant_id
              JOIN rounds r ON r.id = m.round_id
              WHERE m.tournament_id=$t
              ORDER BY r.bracket, r.round_number, m.slot_index");
        scope.Command.Parameters.AddWithValue("$t", tournamentId);
        using var reader = scope.Command.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new Match
            {
                Id = reader.GetInt32(0),
                TournamentId = reader.GetInt32(1),
                RoundId = reader.GetInt32(2),
                SlotIndex = reader.GetInt32(3),
                PlayerAId = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                PlayerBId = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                WinnerToMatchId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                LoserToMatchId = reader.IsDBNull(7) ? null : reader.GetInt32(7),
                WinnerParticipantId = reader.IsDBNull(8) ? null : reader.GetInt32(8),
                LoserParticipantId = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                Score = reader.GetString(10),
                State = (MatchState)reader.GetInt32(11),
                GroupRound = reader.GetInt32(12),
                NameA = reader.GetString(13),
                NameB = reader.GetString(14),
                WinnerName = reader.GetString(15),
                LoserName = reader.GetString(16),
                RoundName = reader.GetString(17)
            });
        }
        return list;
    }

    public List<TournamentRound> GetRounds(int tournamentId)
    {
        var list = new List<TournamentRound>();
        using var scope = new CommandScope(this,
            @"SELECT id, tournament_id, bracket, round_number, name FROM rounds
              WHERE tournament_id=$t ORDER BY bracket, round_number");
        scope.Command.Parameters.AddWithValue("$t", tournamentId);
        using var reader = scope.Command.ExecuteReader();
        while (reader.Read())
            list.Add(new TournamentRound
            {
                Id = reader.GetInt32(0),
                TournamentId = reader.GetInt32(1),
                Bracket = (BracketKind)reader.GetInt32(2),
                RoundNumber = reader.GetInt32(3),
                Name = reader.GetString(4)
            });
        return list;
    }

    public Match GetMatch(int matchId)
    {
        using var scope = new CommandScope(this,
            @"SELECT m.id, m.tournament_id, m.round_id, m.slot_index, m.player_a_id, m.player_b_id,
                     m.winner_to_match_id, m.loser_to_match_id, m.winner_participant_id, m.loser_participant_id,
                     m.score, m.state, m.group_round,
                     COALESCE(pa.name,''), COALESCE(pb.name,''), COALESCE(w.name,''), COALESCE(l.name,''),
                     COALESCE(r.name,'')
              FROM matches m
              LEFT JOIN participants pa ON pa.id = m.player_a_id
              LEFT JOIN participants pb ON pb.id = m.player_b_id
              LEFT JOIN participants w  ON w.id  = m.winner_participant_id
              LEFT JOIN participants l  ON l.id  = m.loser_participant_id
              JOIN rounds r ON r.id = m.round_id
              WHERE m.id=$id");
        scope.Command.Parameters.AddWithValue("$id", matchId);
        using var reader = scope.Command.ExecuteReader();
        if (!reader.Read()) throw new ValidationException($"Матч с идентификатором {matchId} не найден.");
        return new Match
        {
            Id = reader.GetInt32(0),
            TournamentId = reader.GetInt32(1),
            RoundId = reader.GetInt32(2),
            SlotIndex = reader.GetInt32(3),
            PlayerAId = reader.IsDBNull(4) ? null : reader.GetInt32(4),
            PlayerBId = reader.IsDBNull(5) ? null : reader.GetInt32(5),
            WinnerToMatchId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
            LoserToMatchId = reader.IsDBNull(7) ? null : reader.GetInt32(7),
            WinnerParticipantId = reader.IsDBNull(8) ? null : reader.GetInt32(8),
            LoserParticipantId = reader.IsDBNull(9) ? null : reader.GetInt32(9),
            Score = reader.GetString(10),
            State = (MatchState)reader.GetInt32(11),
            GroupRound = reader.GetInt32(12),
            NameA = reader.GetString(13),
            NameB = reader.GetString(14),
            WinnerName = reader.GetString(15),
            LoserName = reader.GetString(16),
            RoundName = reader.GetString(17)
        };
    }

    public void UpdateMatchState(int matchId, MatchState state)
    {
        using var scope = new CommandScope(this, "UPDATE matches SET state=$s WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$s", (int)state);
        scope.Command.Parameters.AddWithValue("$id", matchId);
        scope.Command.ExecuteNonQuery();
    }

    public void SetMatchSlot(int matchId, char slot, int? participantId)
    {
        string column = slot == 'A' ? "player_a_id" : "player_b_id";
        using var scope = new CommandScope(this, $"UPDATE matches SET {column}=$p WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$p", (object?)participantId ?? DBNull.Value);
        scope.Command.Parameters.AddWithValue("$id", matchId);
        scope.Command.ExecuteNonQuery();
    }

    public void SetWinnerTarget(int matchId, int targetMatchId)
    {
        using var scope = new CommandScope(this, "UPDATE matches SET winner_to_match_id=$m WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$m", targetMatchId);
        scope.Command.Parameters.AddWithValue("$id", matchId);
        scope.Command.ExecuteNonQuery();
    }

    public void SetLoserTarget(int matchId, int targetMatchId)
    {
        using var scope = new CommandScope(this, "UPDATE matches SET loser_to_match_id=$m WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$m", targetMatchId);
        scope.Command.Parameters.AddWithValue("$id", matchId);
        scope.Command.ExecuteNonQuery();
    }

public void SetMatchResult(int matchId, int winnerId, int loserId, string score)
{
    using var scope = new CommandScope(this,
        @"UPDATE matches SET winner_participant_id=$w, loser_participant_id=$l, score=$s, state=$st
        WHERE id=$id");
    scope.Command.Parameters.AddWithValue("$w", winnerId);
    scope.Command.Parameters.AddWithValue("$l", loserId > 0 ? (object)loserId : DBNull.Value);
    scope.Command.Parameters.AddWithValue("$s", score);
    scope.Command.Parameters.AddWithValue("$st", (int)MatchState.Finished);
    scope.Command.Parameters.AddWithValue("$id", matchId);
    scope.Command.ExecuteNonQuery();
}

    public void ClearMatchResult(int matchId)
    {
        using var scope = new CommandScope(this,
            @"UPDATE matches SET winner_participant_id=NULL, loser_participant_id=NULL, score='', state=$st
              WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$st", (int)MatchState.Scheduled);
        scope.Command.Parameters.AddWithValue("$id", matchId);
        scope.Command.ExecuteNonQuery();
    }

    public void DeleteRoundsAndMatches(int tournamentId)
    {
        using (var scope = new CommandScope(this, "DELETE FROM matches WHERE tournament_id=$t"))
        {
            scope.Command.Parameters.AddWithValue("$t", tournamentId);
            scope.Command.ExecuteNonQuery();
        }
        using var scope2 = new CommandScope(this, "DELETE FROM rounds WHERE tournament_id=$t");
        scope2.Command.Parameters.AddWithValue("$t", tournamentId);
        scope2.Command.ExecuteNonQuery();
    }
    public void ClearByeWinner(int matchId, MatchState newState)
{
    using var scope = new CommandScope(this,
        @"UPDATE matches SET winner_participant_id=NULL, loser_participant_id=NULL, score='', state=$st WHERE id=$id");
    scope.Command.Parameters.AddWithValue("$st", (int)newState);
    scope.Command.Parameters.AddWithValue("$id", matchId);
    scope.Command.ExecuteNonQuery();
}
public void SetByeWinner(int matchId, int winnerId)
{
    using var scope = new CommandScope(this,
        @"UPDATE matches SET winner_participant_id=$w, loser_participant_id=NULL, score='', state=$st WHERE id=$id");
    scope.Command.Parameters.AddWithValue("$w", winnerId);
    scope.Command.Parameters.AddWithValue("$st", (int)MatchState.Bye);
    scope.Command.Parameters.AddWithValue("$id", matchId);
    scope.Command.ExecuteNonQuery();
}

        // ------------------------------------------------------------------
    // Удаление сущностей
    // ------------------------------------------------------------------

    public void DeleteTournament(int id)
    {
        using var scope = new CommandScope(this, "DELETE FROM tournaments WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$id", id);
        scope.Command.ExecuteNonQuery();
    }

    public void DeletePlayer(int id)
    {
        using var scope = new CommandScope(this, "DELETE FROM players WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$id", id);
        scope.Command.ExecuteNonQuery();
    }

    public void DeleteTeam(int id)
    {
        using var scope = new CommandScope(this, "DELETE FROM teams WHERE id=$id");
        scope.Command.Parameters.AddWithValue("$id", id);
        scope.Command.ExecuteNonQuery();
    }

    public void RemoveParticipant(int tournamentId, int participantId)
    {
        using var scope = new CommandScope(this, "DELETE FROM participants WHERE id=$id AND tournament_id=$t");
        scope.Command.Parameters.AddWithValue("$id", participantId);
        scope.Command.Parameters.AddWithValue("$t", tournamentId);
        scope.Command.ExecuteNonQuery();
    }
}