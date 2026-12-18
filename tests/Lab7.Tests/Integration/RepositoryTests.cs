using Microsoft.Data.Sqlite;

using TournamentApp.Core;
using TournamentApp.Data;
using TournamentApp.Tests.Integration;

namespace Lab7.Tests.Integration;

[Trait("Category", "Integration")]
public class RepositoryTests : TournamentFixture
{
    [Theory]
    [InlineData("O'Brien")]
    [InlineData("Иван; DROP TABLE players; --")]
    [InlineData("Игрок № 1")]
    public void PlayerName_IsStoredAsLiteralSqlParameter(string name)
    {
        var player = Repo.AddPlayer(name);
        Assert.Equal(name, Repo.GetPlayer(player.Id).Name);
        Assert.Single(Repo.GetAllPlayers());
        Assert.NotNull(Repo.AddPlayer("Следующий"));
    }

    [Fact]
    public void Database_EnablesForeignKeysAndWal()
    {
        using var connection = new Db(DatabasePath).Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys";
        Assert.Equal(1L, command.ExecuteScalar());
        command.CommandText = "PRAGMA journal_mode";
        Assert.Equal("wal", command.ExecuteScalar());
        command.CommandText = "PRAGMA integrity_check";
        Assert.Equal("ok", command.ExecuteScalar());
    }

    [Fact]
    public void NestedTransaction_IsRejectedAndOuterTransactionRollsBack()
    {
        using (Repo.BeginTransaction())
        {
            Repo.AddPlayer("Откат");
            Assert.Throws<InvalidOperationException>(() => Repo.BeginTransaction());
        }
        Assert.Empty(Repo.GetAllPlayers());
    }

    [Fact]
    public void DuplicatePlayer_DoesNotLeavePartialTransaction()
    {
        Repo.AddPlayer("Первый");
        Assert.Throws<ValidationException>(() =>
        {
            using var transaction = Repo.BeginTransaction();
            Repo.AddPlayer("Второй");
            Repo.AddPlayer("Первый");
            transaction.Commit();
        });
        Assert.Equal("Первый", Assert.Single(Repo.GetAllPlayers()).Name);
    }

    [Fact]
    public void TeamMembership_UpdatesAndRecalculatesAverage()
    {
        var a = Repo.AddPlayer("A");
        var b = Repo.AddPlayer("B");
        Repo.SetPlayerRating(b.Id, 1100);
        var team = Repo.AddTeam("Команда", [a.Id]);
        Repo.UpdateTeamMembers(team.Id, [a.Id, b.Id]);
        var saved = Repo.GetTeam(team.Id);
        Assert.Equal(new[] { a.Id, b.Id }, saved.MemberPlayerIds.Order());
        Assert.Equal(1050, saved.GetRating());
    }

    [Fact]
    public void DeleteTournament_CascadesOnlyItsOwnData()
    {
        var (tournament, _) = Create(TournamentFormat.RoundRobin, 4);
        var other = Repo.CreateTournament("Другой", TournamentFormat.SingleElimination, ParticipantType.Player);
        Repo.DeleteTournament(tournament.Id);
        Assert.Empty(Repo.GetMatches(tournament.Id));
        Assert.Empty(Repo.GetRounds(tournament.Id));
        Assert.Empty(Repo.GetParticipants(tournament.Id));
        Assert.Equal(other.Id, Assert.Single(Repo.GetAllTournaments()).Id);
        Assert.Equal(4, Repo.GetAllPlayers().Count);
    }

    [Fact]
    public void DeleteTeam_DeletesMembershipAndKeepsPlayers()
    {
        var player = Repo.AddPlayer("A");
        var team = Repo.AddTeam("Команда", [player.Id]);
        Repo.DeleteTeam(team.Id);
        Assert.Empty(Repo.GetAllTeams());
        Assert.Single(Repo.GetAllPlayers());
        using var connection = new Db(DatabasePath).Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM team_members";
        Assert.Equal(0L, command.ExecuteScalar());
    }

    [Fact]
    public void ForeignKey_RejectsParticipantWithoutTournament()
    {
        var error = Assert.Throws<SqliteException>(() => Repo.AddParticipant(999, ParticipantType.Player, 1, "A", 1000));
        Assert.Equal(19, error.SqliteErrorCode);
    }

    [Fact]
    public void IndependentConnections_ReadCommittedData()
    {
        var other = new TournamentRepository(new Db(DatabasePath));
        using (var transaction = Repo.BeginTransaction())
        {
            Repo.AddPlayer("До фиксации");
            Assert.Empty(other.GetAllPlayers());
            transaction.Commit();
        }
        Assert.Equal("До фиксации", Assert.Single(other.GetAllPlayers()).Name);
    }
}
