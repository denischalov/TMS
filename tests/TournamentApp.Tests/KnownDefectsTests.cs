using TournamentApp.Core;
using TournamentApp.Tests.Integration;

namespace TournamentApp.Tests;

[Trait("Category", "KnownDefect")]
public class KnownDefectsTests : TournamentFixture
{
    [Theory]
    [InlineData(":3:1")]
    [InlineData("3::1")]
    [InlineData("3:1:")]
    [InlineData("-1:2")]
    [InlineData("1:-2")]
    public void BUG001_ScoreWithExtraSeparators_ShouldBeRejected(string score) =>
        Assert.Throws<ValidationException>(() => Validator.NormalizeScore(score));

    [Fact]
    public void BUG002_DoubleElimination_TwoPlayers_LoserMustReachFinal()
    {
        var (tournament, _) = Create(TournamentFormat.DoubleElimination, 2);
        var match = Repo.GetMatches(tournament.Id).First(m => m.State == MatchState.Scheduled);
        Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        var finalRound = Repo.GetRounds(tournament.Id).Single(r => r.Bracket == BracketKind.Final);
        var final = Repo.GetMatches(tournament.Id).Single(m => m.RoundId == finalRound.Id);
        Assert.Equal(MatchState.Scheduled, final.State);
        Assert.NotNull(final.PlayerAId);
        Assert.NotNull(final.PlayerBId);
    }

    [Fact]
    public void BUG003_CorrectingSemifinal_MustInvalidateDependentFinal()
    {
        var (tournament, _) = Create(TournamentFormat.SingleElimination, 4);
        var firstRound = Repo.GetMatches(tournament.Id).Where(m => m.State == MatchState.Scheduled).ToList();
        foreach (var match in firstRound)
            Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        var final = Repo.GetMatches(tournament.Id).Single(m => m.State == MatchState.Scheduled);
        Results.RecordResult(final.Id, final.PlayerAId!.Value, final.PlayerBId!.Value, "3:1");
        var semifinal = firstRound[0];
        Results.RecordResult(semifinal.Id, semifinal.PlayerBId!.Value, semifinal.PlayerAId!.Value, "1:3");
        Assert.NotEqual(MatchState.Finished, Repo.GetMatch(final.Id).State);
        Assert.Null(Repo.GetMatch(final.Id).WinnerParticipantId);
    }
}
