using Microsoft.Data.Sqlite;

using Reqnroll;
using TournamentApp.Core;
using TournamentApp.Data;

namespace Lab7.Tests.Steps;

[Binding]
public sealed class TournamentSteps : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"tms-bdd-{Guid.NewGuid():N}.db");
    private TournamentRepository _repo;
    private MatchResultService _results;
    private Tournament? _tournament;
    private Match? _match;
    private int _count;
    private Exception? _error;

    public TournamentSteps()
    {
        _repo = new TournamentRepository(new Db(_path));
        _results = new MatchResultService(_repo);
    }

    [Given("a new isolated database")]
    public void FreshDatabase() => Assert.Empty(_repo.GetAllPlayers());

    [Given("a {string} tournament with {int} players")]
    [When("I create a {string} tournament with {int} players")]
    public void CreateTournament(string format, int count)
    {
        _count = count;
        _tournament = _repo.CreateTournament("BDD Кубок", Enum.Parse<TournamentFormat>(format), ParticipantType.Player);
        for (var i = 0; i < count; i++)
        {
            var player = _repo.AddPlayer($"BDD игрок {i + 1}");
            _results.AddParticipant(_tournament.Id, ParticipantType.Player, player.Id);
        }
        _results.RebuildBracket(_tournament.Id);
    }

    [Then("there are {int} registered participants")]
    public void ParticipantCount(int expected) => Assert.Equal(expected, _repo.GetParticipants(_tournament!.Id).Count);

    [Then("the bracket contains scheduled matches")]
    public void ScheduledMatches() => Assert.Contains(_repo.GetMatches(_tournament!.Id), m => m.State == MatchState.Scheduled);

    [Then("there are {int} different matches")]
    public void DifferentMatches(int expected)
    {
        var matches = _repo.GetMatches(_tournament!.Id);
        Assert.Equal(expected, matches.Count);
        Assert.Equal(expected, matches.Select(m => (Math.Min(m.PlayerAId!.Value, m.PlayerBId!.Value), Math.Max(m.PlayerAId!.Value, m.PlayerBId!.Value))).Distinct().Count());
    }

    [When("the first player wins the next match with score {string}")]
    public void SaveResult(string score)
    {
        _match = _repo.GetMatches(_tournament!.Id).First(m => m.State == MatchState.Scheduled);
        _results.RecordResult(_match.Id, _match.PlayerAId!.Value, _match.PlayerBId!.Value, score);
    }

    [Then("the winner rating is {int} and the loser rating is {int}")]
    public void VerifyRatings(int winner, int loser)
    {
        Assert.Equal(winner, _repo.GetPlayer(_repo.GetParticipant(_match!.PlayerAId!.Value).RefId).Rating);
        Assert.Equal(loser, _repo.GetPlayer(_repo.GetParticipant(_match.PlayerBId!.Value).RefId).Rating);
    }

    [Then("the winner has {int} tournament point")]
    public void VerifyPoints(int expected) => Assert.Equal(expected, _repo.GetParticipant(_match!.PlayerAId!.Value).TournamentPoints);

    [Then("the saved score is {string}")]
    public void VerifyScore(string expected) => Assert.Equal(expected, _repo.GetMatch(_match!.Id).Score);

    [When("I clear that result")]
    public void ClearResult() => _results.ClearResult(_match!.Id);

    [Then("every player has rating {int}")]
    public void AllRatings(int expected) => Assert.All(_repo.GetAllPlayers(), p => Assert.Equal(expected, p.Rating));

    [Then("no participant has tournament points")]
    public void NoPoints() => Assert.All(_repo.GetParticipants(_tournament!.Id), p => Assert.Equal(0, p.TournamentPoints));

    [Then("that match is scheduled again")]
    public void ScheduledAgain() => Assert.Equal(MatchState.Scheduled, _repo.GetMatch(_match!.Id).State);

    [When("I add an existing participant again")]
    public void AddDuplicate()
    {
        var participant = _repo.GetParticipants(_tournament!.Id)[0];
        _error = Record.Exception(() => _results.AddParticipant(_tournament.Id, ParticipantType.Player, participant.RefId));
    }

    [Then("the operation is rejected without changing the participant list")]
    public void DuplicateRejected()
    {
        Assert.IsType<ValidationException>(_error);
        Assert.Equal(_count, _repo.GetParticipants(_tournament!.Id).Count);
    }

    [When("I reopen the database")]
    public void Reopen()
    {
        _repo = new TournamentRepository(new Db(_path));
        _results = new MatchResultService(_repo);
    }

    [When("I play all available matches")]
    public void PlayAll()
    {
        var played = 0;
        while (_repo.GetMatches(_tournament!.Id).FirstOrDefault(m => m.State == MatchState.Scheduled) is { } match)
        {
            Assert.True(played++ < _count * 3);
            _results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        }
    }

    [Then("the grand final is finished")]
    public void FinalFinished()
    {
        var round = _repo.GetRounds(_tournament!.Id).Single(r => r.Bracket == BracketKind.Final);
        Assert.Equal(MatchState.Finished, _repo.GetMatches(_tournament.Id).Single(m => m.RoundId == round.Id).State);
    }

    [Then("the sum of player ratings is unchanged")]
    public void RatingSum() => Assert.Equal(_count * 1000, _repo.GetAllPlayers().Sum(p => p.Rating));

    [Then("the bracket contains a free pass")]
    public void ContainsBye() => Assert.Contains(_repo.GetMatches(_tournament!.Id), m => m.State == MatchState.Bye);

    [When("I register a player in an uncommitted transaction")]
    public void RegisterAndRollback()
    {
        using (_repo.BeginTransaction()) _repo.AddPlayer("Откат BDD");
    }

    [Then("the player registry is empty")]
    public void EmptyRegistry() => Assert.Empty(_repo.GetAllPlayers());

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(_path + suffix);
    }
}
