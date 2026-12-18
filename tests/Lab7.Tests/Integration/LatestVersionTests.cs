using TournamentApp.Core;

using Lab7.Tests.Regression.Integration;
using TournamentApp.ViewModels;

namespace Lab7.Tests.Integration;

[Category("Integration")]
public class LatestVersionTests : TournamentFixture
{

    [TestCase(2)]
    [TestCase(3)]
    [TestCase(5)]
    [TestCase(6)]
    [TestCase(7)]
    [TestCase(9)]
    public void DoubleElimination_IrregularPoolsReachFinishedFinal(int count)
    {
        var (tournament, _) = Create(TournamentFormat.DoubleElimination, count);
        var played = Complete(tournament.Id, count * 3);
        var finalId = Repo.GetRounds(tournament.Id).Single(r => r.Bracket == BracketKind.Final).Id;
        Assert.That(Repo.GetMatches(tournament.Id).Single(m => m.RoundId == finalId).State, Is.EqualTo(MatchState.Finished));
        Assert.That(played, Is.EqualTo(2 * count - 2));
        Assert.That(Repo.GetAllPlayers().Sum(p => p.Rating), Is.EqualTo(count * 1000));
    }

    [TestCase(TournamentFormat.SingleElimination)]
    [TestCase(TournamentFormat.DoubleElimination)]
    [TestCase(TournamentFormat.RoundRobin)]
    public void StabilizeByes_IsIdempotentAndDoesNotChangeRatings(TournamentFormat format)
    {
        var (tournament, _) = Create(format, 5);
        var before = Snapshot(tournament.Id);
        Brackets.StabilizeByes(tournament.Id);
        Brackets.StabilizeByes(tournament.Id);
        Assert.That(Snapshot(tournament.Id), Is.EqualTo(before));
        foreach (var p in Repo.GetAllPlayers()) { Assert.That(p.Rating, Is.EqualTo(1000)); }
    }

    [TestCase(TournamentFormat.SingleElimination)]
    [TestCase(TournamentFormat.DoubleElimination)]
    [TestCase(TournamentFormat.RoundRobin)]
    public void ClearFirstResult_ReturnsUnplayedTournamentState(TournamentFormat format)
    {
        var (tournament, _) = Create(format, 5);
        var match = Repo.GetMatches(tournament.Id).First(m => m.State == MatchState.Scheduled);
        var before = Snapshot(tournament.Id);
        Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        Results.ClearResult(match.Id);
        Assert.That(Snapshot(tournament.Id), Is.EqualTo(before));
        foreach (var p in Repo.GetAllPlayers()) { Assert.That(p.Rating, Is.EqualTo(1000)); }
    }

    [TestCase(TournamentFormat.SingleElimination)]
    [TestCase(TournamentFormat.DoubleElimination)]
    [TestCase(TournamentFormat.RoundRobin)]
    public void FinishedTournament_ViewModelDisplaysStandings(TournamentFormat format)
    {
        var (tournament, _) = Create(format, 4);
        var vm = new MainViewModel(new TournamentApp.Data.Db(DatabasePath));
        vm.SelectedTournament = vm.Tournaments.Single(t => t.Id == tournament.Id);
        Assert.That(vm.IsTournamentFinished, Is.False);
        Complete(tournament.Id, 20);
        vm.ReloadAll();
        Assert.That(vm.IsTournamentFinished, Is.True);
        Assert.That(vm.FinishedStandings.Count, Is.EqualTo(4));
        Assert.That(vm.FinishedStandings[0].Rank, Is.EqualTo(1));
        Assert.That(vm.FinishedStandings.Select(x => x.Points), Is.EqualTo(vm.FinishedStandings.OrderByDescending(x => x.Points).Select(x => x.Points)));
        Assert.That(vm.FinishedStandings.Sum(p => p.Points), Is.EqualTo(Repo.GetParticipants(tournament.Id).Sum(p => p.TournamentPoints)));
    }

    [Test]
    public void NewTournament_ViewModelDisablesMatchCommands()
    {
        var vm = new MainViewModel(new TournamentApp.Data.Db(DatabasePath));
        Assert.That(vm.SaveMatchResultCommand.CanExecute(null), Is.False);
        Assert.That(vm.ClearMatchResultCommand.CanExecute(null), Is.False);
        Assert.That(vm.AddParticipantToTournamentCommand.CanExecute(null), Is.False);
        Assert.That(vm.IsTournamentFinished, Is.False);
    }

    [Test]
    public void SelectingAnotherMatch_ClearsUnsavedScore()
    {
        var (tournament, _) = Create(TournamentFormat.RoundRobin, 3);
        var vm = new MainViewModel(new TournamentApp.Data.Db(DatabasePath));
        vm.SelectedTournament = vm.Tournaments.Single(t => t.Id == tournament.Id);
        vm.SelectedMatch = vm.Matches[0];
        vm.ScoreA = "99";
        vm.ScoreB = "77";
        vm.SelectedMatch = vm.Matches[1];
        Assert.That(vm.ScoreA, Is.EqualTo(""));
        Assert.That(vm.ScoreB, Is.EqualTo(""));
    }

    private int Complete(int tournamentId, int limit)
    {
        var played = 0;
        while (Repo.GetMatches(tournamentId).FirstOrDefault(m => m.State == MatchState.Scheduled) is { } match)
        {
            Assert.That(played++ < limit, Is.True, "Турнир не завершается");
            Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        }
        return played;
    }

    private string[] Snapshot(int tournamentId) => Repo.GetMatches(tournamentId)
        .Select(m => $"{m.Id}/{m.PlayerAId}/{m.PlayerBId}/{m.State}/{m.WinnerParticipantId}/{m.LoserParticipantId}/{m.Score}").ToArray();
}
