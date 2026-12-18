using TournamentApp.Core;
using Lab7.Tests.Regression.Integration;

namespace Lab7.Tests.Regression;

[Category("KnownDefect")]
public class KnownDefectsTests : TournamentFixture
{

    [TestCase(":3:1")]
    [TestCase("3::1")]
    [TestCase("3:1:")]
    [TestCase("-1:2")]
    [TestCase("1:-2")]
    public void BUG001_ScoreWithExtraSeparators_ShouldBeRejected(string score) =>
        Assert.Throws<ValidationException>(() => Validator.NormalizeScore(score));

    [Test]
    public void BUG002_DoubleElimination_TwoPlayers_LoserMustReachFinal()
    {
        var (tournament, _) = Create(TournamentFormat.DoubleElimination, 2);
        var match = Repo.GetMatches(tournament.Id).First(m => m.State == MatchState.Scheduled);
        Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        var finalRound = Repo.GetRounds(tournament.Id).Single(r => r.Bracket == BracketKind.Final);
        var final = Repo.GetMatches(tournament.Id).Single(m => m.RoundId == finalRound.Id);
        Assert.That(final.State, Is.EqualTo(MatchState.Scheduled));
        Assert.That(final.PlayerAId, Is.Not.Null);
        Assert.That(final.PlayerBId, Is.Not.Null);
    }

    [Test]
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
        Assert.That(Repo.GetMatch(final.Id).State, Is.Not.EqualTo(MatchState.Finished));
        Assert.That(Repo.GetMatch(final.Id).WinnerParticipantId, Is.Null);
    }
}
