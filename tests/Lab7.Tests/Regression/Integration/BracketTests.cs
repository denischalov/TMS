using TournamentApp.Core;

namespace Lab7.Tests.Regression.Integration;

[Category("Integration")]
public class BracketTests : TournamentFixture
{

    [TestCase(4)]
    [TestCase(8)]
    public void DoubleElimination_PowerOfTwoPool_ReachesAndCompletesFinal(int count)
    {
        var (tournament, _) = Create(TournamentFormat.DoubleElimination, count);
        int played = 0;
        while (Repo.GetMatches(tournament.Id).FirstOrDefault(m => m.State == MatchState.Scheduled) is { } match)
        {
            Assert.That(played++ < 2 * count, Is.True, "Сетка не завершается");
            Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        }
        var finalRound = Repo.GetRounds(tournament.Id).Single(r => r.Bracket == BracketKind.Final);
        Assert.That(Repo.GetMatches(tournament.Id).Single(m => m.RoundId == finalRound.Id).State, Is.EqualTo(MatchState.Finished));
        Assert.That(played, Is.EqualTo(2 * count - 2));
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(8)]
    public void RoundRobin_EveryUnorderedPairOccursExactlyOnce(int count)
    {
        var (tournament, players) = Create(TournamentFormat.RoundRobin, count);
        var matches = Repo.GetMatches(tournament.Id);
        Assert.That(matches.Count, Is.EqualTo(count * (count - 1) / 2));
        var pairs = matches.Select(m => (Math.Min(m.PlayerAId!.Value, m.PlayerBId!.Value), Math.Max(m.PlayerAId!.Value, m.PlayerBId!.Value))).ToList();
        Assert.That(pairs.Distinct().Count(), Is.EqualTo(matches.Count));
        foreach (var m in matches) {
            Assert.That(m.PlayerBId, Is.Not.EqualTo(m.PlayerAId));
            Assert.That(m.State, Is.EqualTo(MatchState.Scheduled));
        }
        foreach (var player in players)
            Assert.That(matches.Count(m => m.PlayerAId == player.Id || m.PlayerBId == player.Id), Is.EqualTo(count - 1));
        foreach (var round in matches.GroupBy(m => m.RoundId))
        {
            var ids = round.SelectMany(m => new[] { m.PlayerAId, m.PlayerBId }).ToList();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count));
        }
    }

    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(8)]
    public void SingleElimination_CompletesWithNMinusOneRealMatches_ByeDoesNotChangeRatings(int count)
    {
        var (tournament, players) = Create(TournamentFormat.SingleElimination, count);
        foreach (var p in Repo.GetAllPlayers()) { Assert.That(p.Rating, Is.EqualTo(1000)); }
        foreach (var p in Repo.GetParticipants(tournament.Id)) { Assert.That(p.TournamentPoints, Is.EqualTo(0)); }
        int played = 0;
        while (Repo.GetMatches(tournament.Id).FirstOrDefault(m => m.State == MatchState.Scheduled) is { } match)
        {
            Assert.That(played++ < count, Is.True, "Сетка не завершается");
            Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        }
        Assert.That(played, Is.EqualTo(count - 1));
        foreach (var m in Repo.GetMatches(tournament.Id)) { Assert.That(new[] { MatchState.Finished, MatchState.Bye }, Does.Contain(m.State)); }
        (Repo.GetParticipants(tournament.Id)).Single(p => !p.IsEliminated);
        Assert.That(Repo.GetAllPlayers().Sum(p => p.Rating), Is.EqualTo(count * 1000));
    }

    [TestCase(TournamentFormat.SingleElimination)]
    [TestCase(TournamentFormat.DoubleElimination)]
    [TestCase(TournamentFormat.RoundRobin)]
    public void Rebuild_RemovesOldResultsAndResetsTournamentState(TournamentFormat format)
    {
        var (tournament, _) = Create(format, 4);
        var match = Repo.GetMatches(tournament.Id).First(m => m.State == MatchState.Scheduled);
        Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        var ratings = Repo.GetAllPlayers().Select(p => (p.Id, p.Rating)).ToList();
        Results.RebuildBracket(tournament.Id);
        Assert.That((Repo.GetMatches(tournament.Id)).Any(m => m.State == MatchState.Finished), Is.False);
        foreach (var p in Repo.GetParticipants(tournament.Id)) { Assert.That(p.TournamentPoints, Is.EqualTo(0)); Assert.That(p.Losses, Is.EqualTo(0)); Assert.That(p.IsEliminated, Is.False); }
        Assert.That(Repo.GetAllPlayers().Select(p => (p.Id, p.Rating)).ToList(), Is.EqualTo(ratings));
    }
}
