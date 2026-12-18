using TournamentApp.Core;
using TournamentApp.Data;

namespace Lab7.Tests.Regression.Integration;

[Category("Integration")]
public class ResultTests : TournamentFixture
{
    [Test]
    public void RecordCorrectAndClear_RestoresRatingsPointsAndSlots()
    {
        var (tournament, _) = Create(TournamentFormat.SingleElimination, 4);
        var match = Repo.GetMatches(tournament.Id).First(m => m.State == MatchState.Scheduled);
        int a = match.PlayerAId!.Value, b = match.PlayerBId!.Value;
        Results.RecordResult(match.Id, a, b, "0:99");
        Assert.That(Repo.GetMatch(match.Id).WinnerParticipantId, Is.EqualTo(a));
        Assert.That(Repo.GetPlayer(Repo.GetParticipant(a).RefId).Rating, Is.EqualTo(1025));
        Assert.That(Repo.GetPlayer(Repo.GetParticipant(b).RefId).Rating, Is.EqualTo(975));
        Assert.That(Repo.GetParticipant(a).TournamentPoints, Is.EqualTo(1));
        Assert.That(Repo.GetParticipant(b).IsEliminated, Is.True);

        Results.RecordResult(match.Id, b, a, null);
        Assert.That(Repo.GetMatch(match.Id).WinnerParticipantId, Is.EqualTo(b));
        Assert.That(Repo.GetPlayer(Repo.GetParticipant(a).RefId).Rating, Is.EqualTo(975));
        Assert.That(Repo.GetPlayer(Repo.GetParticipant(b).RefId).Rating, Is.EqualTo(1025));
        Assert.That(Repo.GetParticipant(a).TournamentPoints, Is.EqualTo(0));
        Assert.That(Repo.GetParticipant(b).TournamentPoints, Is.EqualTo(1));
        Assert.That(Repo.GetParticipant(b).IsEliminated, Is.False);

        Results.ClearResult(match.Id);
        Assert.That(Repo.GetMatch(match.Id).State, Is.EqualTo(MatchState.Scheduled));
        foreach (var p in Repo.GetAllPlayers()) { Assert.That(p.Rating, Is.EqualTo(1000)); }
        foreach (var p in Repo.GetParticipants(tournament.Id)) { Assert.That(p.TournamentPoints, Is.EqualTo(0)); Assert.That(p.IsEliminated, Is.False); }
        var next = Repo.GetMatch(match.WinnerToMatchId!.Value);
        Assert.That(next.PlayerAId, Is.Null);
        Assert.That(next.PlayerBId, Is.Null);
    }

    [Test]
    public void InvalidResult_DoesNotChangeSavedData()
    {
        var (tournament, players) = Create(TournamentFormat.RoundRobin, 3);
        var match = Repo.GetMatches(tournament.Id).First();
        int outsider = players.Single(p => p.Id != match.PlayerAId && p.Id != match.PlayerBId).Id;
        Assert.Throws<ValidationException>(() => Results.RecordResult(match.Id, outsider, match.PlayerBId!.Value, "3:1"));
        Assert.Throws<ValidationException>(() => Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "abc"));
        Assert.Throws<ValidationException>(() => Results.ClearResult(match.Id));
        Assert.That(Repo.GetMatch(match.Id).State, Is.EqualTo(MatchState.Scheduled));
        foreach (var p in Repo.GetAllPlayers()) { Assert.That(p.Rating, Is.EqualTo(1000)); }
    }

    [Test]
    public void Participant_RejectsWrongTypeAndDuplicates()
    {
        var (tournament, players) = Create(TournamentFormat.RoundRobin, 2);
        Assert.Throws<ValidationException>(() => Results.AddParticipant(tournament.Id, ParticipantType.Team, 1));
        Assert.Throws<ValidationException>(() => Results.AddParticipant(tournament.Id, ParticipantType.Player, players[0].RefId));
        Assert.That(Repo.GetParticipants(tournament.Id).Count, Is.EqualTo(2));
    }

    [Test]
    public void TeamResult_UpdatesEveryMemberAndCanBeUndone()
    {
        var players = Enumerable.Range(1, 4).Select(i => Repo.AddPlayer($"P{i}")).ToArray();
        var a = Repo.AddTeam("A", [players[0].Id, players[1].Id]);
        var b = Repo.AddTeam("B", [players[2].Id, players[3].Id]);
        var tournament = Repo.CreateTournament("Команды", TournamentFormat.RoundRobin, ParticipantType.Team);
        var pa = Results.AddParticipant(tournament.Id, ParticipantType.Team, a.Id);
        var pb = Results.AddParticipant(tournament.Id, ParticipantType.Team, b.Id);
        Results.RebuildBracket(tournament.Id);
        var match = (Repo.GetMatches(tournament.Id)).Single();
        Results.RecordResult(match.Id, pa.Id, pb.Id, "3:1");
        foreach (var id in a.MemberPlayerIds) { Assert.That(Repo.GetPlayer(id).Rating, Is.EqualTo(1025)); }
        foreach (var id in b.MemberPlayerIds) { Assert.That(Repo.GetPlayer(id).Rating, Is.EqualTo(975)); }
        Assert.That(Repo.GetTeam(a.Id).GetRating(), Is.EqualTo(1025));
        Assert.That(Repo.GetParticipant(pa.Id).TournamentPoints, Is.EqualTo(1));
        Results.ClearResult(match.Id);
        foreach (var p in Repo.GetAllPlayers()) { Assert.That(p.Rating, Is.EqualTo(1000)); }
    }

    [Test]
    public void ReopenDatabase_PreservesTournamentAndResults()
    {
        var (tournament, _) = Create(TournamentFormat.RoundRobin, 2);
        var match = (Repo.GetMatches(tournament.Id)).Single();
        Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "5:2");
        var reopened = new TournamentRepository(new Db(DatabasePath));
        Assert.That(reopened.GetTournament(tournament.Id).Name, Is.EqualTo(tournament.Name));
        Assert.That(reopened.GetMatch(match.Id).Score, Is.EqualTo("5:2"));
        Assert.That(reopened.GetMatch(match.Id).State, Is.EqualTo(MatchState.Finished));
        Assert.That(reopened.GetParticipant(match.PlayerAId.Value).TournamentPoints, Is.EqualTo(1));
    }

    [Test]
    public void Transaction_DisposeRollsBack_CommitPersists()
    {
        using (Repo.BeginTransaction()) Repo.AddPlayer("Rollback");
        Assert.That(Repo.GetAllPlayers(), Is.Empty);
        using (var tx = Repo.BeginTransaction()) { Repo.AddPlayer("Commit"); tx.Commit(); }
        Assert.That((Repo.GetAllPlayers()).Single().Name, Is.EqualTo("Commit"));
    }
}
