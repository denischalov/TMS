using TournamentApp.Core;
using TournamentApp.Data;

namespace TournamentApp.Tests.Integration;

[Trait("Category", "Integration")]
public class ResultTests : TournamentFixture
{
    [Fact]
    public void RecordCorrectAndClear_RestoresRatingsPointsAndSlots()
    {
        var (tournament, _) = Create(TournamentFormat.SingleElimination, 4);
        var match = Repo.GetMatches(tournament.Id).First(m => m.State == MatchState.Scheduled);
        int a = match.PlayerAId!.Value, b = match.PlayerBId!.Value;
        Results.RecordResult(match.Id, a, b, "0:99"); // Winner is explicit; score is informational.
        Assert.Equal(a, Repo.GetMatch(match.Id).WinnerParticipantId);
        Assert.Equal(1025, Repo.GetPlayer(Repo.GetParticipant(a).RefId).Rating);
        Assert.Equal(975, Repo.GetPlayer(Repo.GetParticipant(b).RefId).Rating);
        Assert.Equal(1, Repo.GetParticipant(a).TournamentPoints);
        Assert.True(Repo.GetParticipant(b).IsEliminated);

        Results.RecordResult(match.Id, b, a, null);
        Assert.Equal(b, Repo.GetMatch(match.Id).WinnerParticipantId);
        Assert.Equal(975, Repo.GetPlayer(Repo.GetParticipant(a).RefId).Rating);
        Assert.Equal(1025, Repo.GetPlayer(Repo.GetParticipant(b).RefId).Rating);
        Assert.Equal(0, Repo.GetParticipant(a).TournamentPoints);
        Assert.Equal(1, Repo.GetParticipant(b).TournamentPoints);
        Assert.False(Repo.GetParticipant(b).IsEliminated);

        Results.ClearResult(match.Id);
        Assert.Equal(MatchState.Scheduled, Repo.GetMatch(match.Id).State);
        Assert.All(Repo.GetAllPlayers(), p => Assert.Equal(1000, p.Rating));
        Assert.All(Repo.GetParticipants(tournament.Id), p => { Assert.Equal(0, p.TournamentPoints); Assert.False(p.IsEliminated); });
        var next = Repo.GetMatch(match.WinnerToMatchId!.Value);
        Assert.Null(next.PlayerAId);
        Assert.Null(next.PlayerBId);
    }

    [Fact]
    public void InvalidResult_DoesNotChangeSavedData()
    {
        var (tournament, players) = Create(TournamentFormat.RoundRobin, 3);
        var match = Repo.GetMatches(tournament.Id).First();
        int outsider = players.Single(p => p.Id != match.PlayerAId && p.Id != match.PlayerBId).Id;
        Assert.Throws<ValidationException>(() => Results.RecordResult(match.Id, outsider, match.PlayerBId!.Value, "3:1"));
        Assert.Throws<ValidationException>(() => Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "abc"));
        Assert.Throws<ValidationException>(() => Results.ClearResult(match.Id));
        Assert.Equal(MatchState.Scheduled, Repo.GetMatch(match.Id).State);
        Assert.All(Repo.GetAllPlayers(), p => Assert.Equal(1000, p.Rating));
    }

    [Fact]
    public void Participant_RejectsWrongTypeAndDuplicates()
    {
        var (tournament, players) = Create(TournamentFormat.RoundRobin, 2);
        Assert.Throws<ValidationException>(() => Results.AddParticipant(tournament.Id, ParticipantType.Team, 1));
        Assert.Throws<ValidationException>(() => Results.AddParticipant(tournament.Id, ParticipantType.Player, players[0].RefId));
        Assert.Equal(2, Repo.GetParticipants(tournament.Id).Count);
    }

    [Fact]
    public void TeamResult_UpdatesEveryMemberAndCanBeUndone()
    {
        var players = Enumerable.Range(1, 4).Select(i => Repo.AddPlayer($"P{i}")).ToArray();
        var a = Repo.AddTeam("A", [players[0].Id, players[1].Id]);
        var b = Repo.AddTeam("B", [players[2].Id, players[3].Id]);
        var tournament = Repo.CreateTournament("Команды", TournamentFormat.RoundRobin, ParticipantType.Team);
        var pa = Results.AddParticipant(tournament.Id, ParticipantType.Team, a.Id);
        var pb = Results.AddParticipant(tournament.Id, ParticipantType.Team, b.Id);
        Results.RebuildBracket(tournament.Id);
        var match = Assert.Single(Repo.GetMatches(tournament.Id));
        Results.RecordResult(match.Id, pa.Id, pb.Id, "3:1");
        Assert.All(a.MemberPlayerIds, id => Assert.Equal(1025, Repo.GetPlayer(id).Rating));
        Assert.All(b.MemberPlayerIds, id => Assert.Equal(975, Repo.GetPlayer(id).Rating));
        Assert.Equal(1025, Repo.GetTeam(a.Id).GetRating());
        Assert.Equal(1, Repo.GetParticipant(pa.Id).TournamentPoints);
        Results.ClearResult(match.Id);
        Assert.All(Repo.GetAllPlayers(), p => Assert.Equal(1000, p.Rating));
    }

    [Fact]
    public void ReopenDatabase_PreservesTournamentAndResults()
    {
        var (tournament, _) = Create(TournamentFormat.RoundRobin, 2);
        var match = Assert.Single(Repo.GetMatches(tournament.Id));
        Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "5:2");
        var reopened = new TournamentRepository(new Db(DatabasePath));
        Assert.Equal(tournament.Name, reopened.GetTournament(tournament.Id).Name);
        Assert.Equal("5:2", reopened.GetMatch(match.Id).Score);
        Assert.Equal(MatchState.Finished, reopened.GetMatch(match.Id).State);
        Assert.Equal(1, reopened.GetParticipant(match.PlayerAId.Value).TournamentPoints);
    }

    [Fact]
    public void Transaction_DisposeRollsBack_CommitPersists()
    {
        using (Repo.BeginTransaction()) Repo.AddPlayer("Rollback");
        Assert.Empty(Repo.GetAllPlayers());
        using (var tx = Repo.BeginTransaction()) { Repo.AddPlayer("Commit"); tx.Commit(); }
        Assert.Equal("Commit", Assert.Single(Repo.GetAllPlayers()).Name);
    }
}
