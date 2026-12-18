using TournamentApp.Core;

using TournamentApp.Tests.Integration;
using TournamentApp.ViewModels;

namespace Lab7.Tests.Integration;

[Trait("Category", "Integration")]
public class LatestVersionTests : TournamentFixture
{
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(9)]
    public void DoubleElimination_IrregularPoolsReachFinishedFinal(int count)
    {
        var (tournament, _) = Create(TournamentFormat.DoubleElimination, count);
        var played = Complete(tournament.Id, count * 3);
        var finalId = Repo.GetRounds(tournament.Id).Single(r => r.Bracket == BracketKind.Final).Id;
        Assert.Equal(MatchState.Finished, Repo.GetMatches(tournament.Id).Single(m => m.RoundId == finalId).State);
        Assert.Equal(2 * count - 2, played);
        Assert.Equal(count * 1000, Repo.GetAllPlayers().Sum(p => p.Rating));
    }

    [Theory]
    [InlineData(TournamentFormat.SingleElimination)]
    [InlineData(TournamentFormat.DoubleElimination)]
    [InlineData(TournamentFormat.RoundRobin)]
    public void StabilizeByes_IsIdempotentAndDoesNotChangeRatings(TournamentFormat format)
    {
        var (tournament, _) = Create(format, 5);
        var before = Snapshot(tournament.Id);
        Brackets.StabilizeByes(tournament.Id);
        Brackets.StabilizeByes(tournament.Id);
        Assert.Equal(before, Snapshot(tournament.Id));
        Assert.All(Repo.GetAllPlayers(), p => Assert.Equal(1000, p.Rating));
    }

    [Theory]
    [InlineData(TournamentFormat.SingleElimination)]
    [InlineData(TournamentFormat.DoubleElimination)]
    [InlineData(TournamentFormat.RoundRobin)]
    public void ClearFirstResult_ReturnsUnplayedTournamentState(TournamentFormat format)
    {
        var (tournament, _) = Create(format, 5);
        var match = Repo.GetMatches(tournament.Id).First(m => m.State == MatchState.Scheduled);
        var before = Snapshot(tournament.Id);
        Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        Results.ClearResult(match.Id);
        Assert.Equal(before, Snapshot(tournament.Id));
        Assert.All(Repo.GetAllPlayers(), p => Assert.Equal(1000, p.Rating));
    }

    [Theory]
    [InlineData(TournamentFormat.SingleElimination)]
    [InlineData(TournamentFormat.DoubleElimination)]
    [InlineData(TournamentFormat.RoundRobin)]
    public void FinishedTournament_ViewModelDisplaysStandings(TournamentFormat format)
    {
        var (tournament, _) = Create(format, 4);
        var vm = new MainViewModel(new TournamentApp.Data.Db(DatabasePath));
        vm.SelectedTournament = vm.Tournaments.Single(t => t.Id == tournament.Id);
        Assert.False(vm.IsTournamentFinished);
        Complete(tournament.Id, 20);
        vm.ReloadAll();
        Assert.True(vm.IsTournamentFinished);
        Assert.Equal(4, vm.FinishedStandings.Count);
        Assert.Equal(1, vm.FinishedStandings[0].Rank);
        Assert.Equal(vm.FinishedStandings.OrderByDescending(x => x.Points).Select(x => x.Points), vm.FinishedStandings.Select(x => x.Points));
        Assert.Equal(Repo.GetParticipants(tournament.Id).Sum(p => p.TournamentPoints), vm.FinishedStandings.Sum(p => p.Points));
    }

    [Fact]
    public void NewTournament_ViewModelDisablesMatchCommands()
    {
        var vm = new MainViewModel(new TournamentApp.Data.Db(DatabasePath));
        Assert.False(vm.SaveMatchResultCommand.CanExecute(null));
        Assert.False(vm.ClearMatchResultCommand.CanExecute(null));
        Assert.False(vm.AddParticipantToTournamentCommand.CanExecute(null));
        Assert.False(vm.IsTournamentFinished);
    }

    [Fact]
    public void SelectingAnotherMatch_ClearsUnsavedScore()
    {
        var (tournament, _) = Create(TournamentFormat.RoundRobin, 3);
        var vm = new MainViewModel(new TournamentApp.Data.Db(DatabasePath));
        vm.SelectedTournament = vm.Tournaments.Single(t => t.Id == tournament.Id);
        vm.SelectedMatch = vm.Matches[0];
        vm.ScoreA = "99";
        vm.ScoreB = "77";
        vm.SelectedMatch = vm.Matches[1];
        Assert.Equal("", vm.ScoreA);
        Assert.Equal("", vm.ScoreB);
    }

    private int Complete(int tournamentId, int limit)
    {
        var played = 0;
        while (Repo.GetMatches(tournamentId).FirstOrDefault(m => m.State == MatchState.Scheduled) is { } match)
        {
            Assert.True(played++ < limit, "Турнир не завершается");
            Results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        }
        return played;
    }

    private string[] Snapshot(int tournamentId) => Repo.GetMatches(tournamentId)
        .Select(m => $"{m.Id}/{m.PlayerAId}/{m.PlayerBId}/{m.State}/{m.WinnerParticipantId}/{m.LoserParticipantId}/{m.Score}").ToArray();
}
