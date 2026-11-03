using TournamentApp.Core;

namespace TournamentApp.Tests.Integration;

[Trait("Category", "Integration")]
public class BracketTests : TournamentFixture
{
    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    public void DoubleElimination_PowerOfTwoPool_ReachesAndCompletesFinal(int count)
    {
        var (tournament, _) = Create(TournamentFormat.DoubleElimination, count);
        int played = 0;
        while (Repo.GetMatches(tournament.Id).FirstOrDefault(m => m.State == MatchState.Scheduled) is { } match)
        {
            Assert.True(played++ < 2 * count, "Сетка не завершается");
            Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        }
        var finalRound = Repo.GetRounds(tournament.Id).Single(r => r.Bracket == BracketKind.Final);
        Assert.Equal(MatchState.Finished, Repo.GetMatches(tournament.Id).Single(m => m.RoundId == finalRound.Id).State);
        Assert.Equal(2 * count - 2, played);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(8)]
    public void RoundRobin_EveryUnorderedPairOccursExactlyOnce(int count)
    {
        var (tournament, players) = Create(TournamentFormat.RoundRobin, count);
        var matches = Repo.GetMatches(tournament.Id);
        Assert.Equal(count * (count - 1) / 2, matches.Count);
        var pairs = matches.Select(m => (Math.Min(m.PlayerAId!.Value, m.PlayerBId!.Value), Math.Max(m.PlayerAId!.Value, m.PlayerBId!.Value))).ToList();
        Assert.Equal(matches.Count, pairs.Distinct().Count());
        Assert.All(matches, m =>
        {
            Assert.NotEqual(m.PlayerAId, m.PlayerBId);
            Assert.Equal(MatchState.Scheduled, m.State);
        });
        foreach (var player in players)
            Assert.Equal(count - 1, matches.Count(m => m.PlayerAId == player.Id || m.PlayerBId == player.Id));
        foreach (var round in matches.GroupBy(m => m.RoundId))
        {
            var ids = round.SelectMany(m => new[] { m.PlayerAId, m.PlayerBId }).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(8)]
    public void SingleElimination_CompletesWithNMinusOneRealMatches_ByeDoesNotChangeRatings(int count)
    {
        var (tournament, players) = Create(TournamentFormat.SingleElimination, count);
        Assert.All(Repo.GetAllPlayers(), p => Assert.Equal(1000, p.Rating));
        Assert.All(Repo.GetParticipants(tournament.Id), p => Assert.Equal(0, p.TournamentPoints));
        int played = 0;
        while (Repo.GetMatches(tournament.Id).FirstOrDefault(m => m.State == MatchState.Scheduled) is { } match)
        {
            Assert.True(played++ < count, "Сетка не завершается");
            Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        }
        Assert.Equal(count - 1, played);
        Assert.All(Repo.GetMatches(tournament.Id), m => Assert.Contains(m.State, new[] { MatchState.Finished, MatchState.Bye }));
        Assert.Single(Repo.GetParticipants(tournament.Id), p => !p.IsEliminated);
        Assert.Equal(count * 1000, Repo.GetAllPlayers().Sum(p => p.Rating));
    }

    [Theory]
    [InlineData(TournamentFormat.SingleElimination)]
    [InlineData(TournamentFormat.DoubleElimination)]
    [InlineData(TournamentFormat.RoundRobin)]
    public void Rebuild_RemovesOldResultsAndResetsTournamentState(TournamentFormat format)
    {
        var (tournament, _) = Create(format, 4);
        var match = Repo.GetMatches(tournament.Id).First(m => m.State == MatchState.Scheduled);
        Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        var ratings = Repo.GetAllPlayers().Select(p => (p.Id, p.Rating)).ToList();
        Results.RebuildBracket(tournament.Id);
        Assert.DoesNotContain(Repo.GetMatches(tournament.Id), m => m.State == MatchState.Finished);
        Assert.All(Repo.GetParticipants(tournament.Id), p => { Assert.Equal(0, p.TournamentPoints); Assert.Equal(0, p.Losses); Assert.False(p.IsEliminated); });
        Assert.Equal(ratings, Repo.GetAllPlayers().Select(p => (p.Id, p.Rating)).ToList());
    }
}
