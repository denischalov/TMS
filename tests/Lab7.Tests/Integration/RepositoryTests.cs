using Microsoft.Data.Sqlite;

using TournamentApp.Core;
using TournamentApp.Data;
using Lab7.Tests.Regression.Integration;

namespace Lab7.Tests.Integration;

[Category("Integration")]
public class RepositoryTests : TournamentFixture
{

    [TestCase("O'Brien")]
    [TestCase("Иван; DROP TABLE players; --")]
    [TestCase("Игрок № 1")]
    public void PlayerName_IsStoredAsLiteralSqlParameter(string name)
    {
        var player = Repo.AddPlayer(name);
        Assert.That(Repo.GetPlayer(player.Id).Name, Is.EqualTo(name));
        (Repo.GetAllPlayers()).Single();
        Assert.That(Repo.AddPlayer("Следующий"), Is.Not.Null);
    }

    [Test]
    public void Database_EnablesForeignKeysAndWal()
    {
        using var connection = new Db(DatabasePath).Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys";
        Assert.That(command.ExecuteScalar(), Is.EqualTo(1L));
        command.CommandText = "PRAGMA journal_mode";
        Assert.That(command.ExecuteScalar(), Is.EqualTo("wal"));
        command.CommandText = "PRAGMA integrity_check";
        Assert.That(command.ExecuteScalar(), Is.EqualTo("ok"));
    }

    [Test]
    public void NestedTransaction_IsRejectedAndOuterTransactionRollsBack()
    {
        using (Repo.BeginTransaction())
        {
            Repo.AddPlayer("Откат");
            Assert.Throws<InvalidOperationException>(() => Repo.BeginTransaction());
        }
        Assert.That(Repo.GetAllPlayers(), Is.Empty);
    }

    [Test]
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
        Assert.That((Repo.GetAllPlayers()).Single().Name, Is.EqualTo("Первый"));
    }

    [Test]
    public void TeamMembership_UpdatesAndRecalculatesAverage()
    {
        var a = Repo.AddPlayer("A");
        var b = Repo.AddPlayer("B");
        Repo.SetPlayerRating(b.Id, 1100);
        var team = Repo.AddTeam("Команда", [a.Id]);
        Repo.UpdateTeamMembers(team.Id, [a.Id, b.Id]);
        var saved = Repo.GetTeam(team.Id);
        Assert.That(saved.MemberPlayerIds.Order(), Is.EqualTo(new[] { a.Id, b.Id }));
        Assert.That(saved.GetRating(), Is.EqualTo(1050));
    }

    [Test]
    public void DeleteTournament_CascadesOnlyItsOwnData()
    {
        var (tournament, _) = Create(TournamentFormat.RoundRobin, 4);
        var other = Repo.CreateTournament("Другой", TournamentFormat.SingleElimination, ParticipantType.Player);
        Repo.DeleteTournament(tournament.Id);
        Assert.That(Repo.GetMatches(tournament.Id), Is.Empty);
        Assert.That(Repo.GetRounds(tournament.Id), Is.Empty);
        Assert.That(Repo.GetParticipants(tournament.Id), Is.Empty);
        Assert.That((Repo.GetAllTournaments()).Single().Id, Is.EqualTo(other.Id));
        Assert.That(Repo.GetAllPlayers().Count, Is.EqualTo(4));
    }

    [Test]
    public void DeleteTeam_DeletesMembershipAndKeepsPlayers()
    {
        var player = Repo.AddPlayer("A");
        var team = Repo.AddTeam("Команда", [player.Id]);
        Repo.DeleteTeam(team.Id);
        Assert.That(Repo.GetAllTeams(), Is.Empty);
        (Repo.GetAllPlayers()).Single();
        using var connection = new Db(DatabasePath).Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM team_members";
        Assert.That(command.ExecuteScalar(), Is.EqualTo(0L));
    }

    [Test]
    public void ForeignKey_RejectsParticipantWithoutTournament()
    {
        var error = Assert.Throws<SqliteException>(() => Repo.AddParticipant(999, ParticipantType.Player, 1, "A", 1000));
        Assert.That(error!.SqliteErrorCode, Is.EqualTo(19));
    }

    [Test]
    public void IndependentConnections_ReadCommittedData()
    {
        var other = new TournamentRepository(new Db(DatabasePath));
        using (var transaction = Repo.BeginTransaction())
        {
            Repo.AddPlayer("До фиксации");
            Assert.That(other.GetAllPlayers(), Is.Empty);
            transaction.Commit();
        }
        Assert.That((other.GetAllPlayers()).Single().Name, Is.EqualTo("До фиксации"));
    }
}
