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

    [Given("новая изолированная база")]
    public void FreshDatabase() => Assert.That(_repo.GetAllPlayers(), Is.Empty);

    [Given("турнир формата {string} на {int} игроков")]
    [When("создаётся турнир формата {string} на {int} игроков")]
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

    [Then("зарегистрировано {int} участников")]
    public void ParticipantCount(int expected) => Assert.That(_repo.GetParticipants(_tournament!.Id).Count, Is.EqualTo(expected));

    [Then("сетка содержит запланированные матчи")]
    public void ScheduledMatches() => Assert.That((_repo.GetMatches(_tournament!.Id)).Any(m => m.State == MatchState.Scheduled), Is.True);

    [Then("создано {int} разных матчей")]
    public void DifferentMatches(int expected)
    {
        var matches = _repo.GetMatches(_tournament!.Id);
        Assert.That(matches.Count, Is.EqualTo(expected));
        Assert.That(matches.Select(m => (Math.Min(m.PlayerAId!.Value, m.PlayerBId!.Value), Math.Max(m.PlayerAId!.Value, m.PlayerBId!.Value))).Distinct().Count(), Is.EqualTo(expected));
    }

    [When("первый игрок выигрывает следующий матч со счётом {string}")]
    public void SaveResult(string score)
    {
        _match = _repo.GetMatches(_tournament!.Id).First(m => m.State == MatchState.Scheduled);
        _results.RecordResult(_match.Id, _match.PlayerAId!.Value, _match.PlayerBId!.Value, score);
    }

    [Then("рейтинг победителя {int}, а проигравшего {int}")]
    public void VerifyRatings(int winner, int loser)
    {
        Assert.That(_repo.GetPlayer(_repo.GetParticipant(_match!.PlayerAId!.Value).RefId).Rating, Is.EqualTo(winner));
        Assert.That(_repo.GetPlayer(_repo.GetParticipant(_match.PlayerBId!.Value).RefId).Rating, Is.EqualTo(loser));
    }

    [Then("у победителя {int} турнирное очко")]
    public void VerifyPoints(int expected) => Assert.That(_repo.GetParticipant(_match!.PlayerAId!.Value).TournamentPoints, Is.EqualTo(expected));

    [Then("сохранён счёт {string}")]
    public void VerifyScore(string expected) => Assert.That(_repo.GetMatch(_match!.Id).Score, Is.EqualTo(expected));

    [When("результат отменяется")]
    public void ClearResult() => _results.ClearResult(_match!.Id);

    [Then("у каждого игрока рейтинг {int}")]
    public void AllRatings(int expected)
    {
        foreach (var player in _repo.GetAllPlayers()) Assert.That(player.Rating, Is.EqualTo(expected));
    }

    [Then("у участников нет турнирных очков")]
    public void NoPoints()
    {
        foreach (var participant in _repo.GetParticipants(_tournament!.Id)) Assert.That(participant.TournamentPoints, Is.EqualTo(0));
    }

    [Then("матч снова запланирован")]
    public void ScheduledAgain() => Assert.That(_repo.GetMatch(_match!.Id).State, Is.EqualTo(MatchState.Scheduled));

    [When("существующий участник добавляется повторно")]
    public void AddDuplicate()
    {
        var participant = _repo.GetParticipants(_tournament!.Id)[0];
        try
        {
            _results.AddParticipant(_tournament.Id, ParticipantType.Player, participant.RefId);
            _error = null;
        }
        catch (Exception exception)
        {
            _error = exception;
        }
    }

    [Then("операция отклонена и список участников не изменён")]
    public void DuplicateRejected()
    {
        Assert.That(_error, Is.TypeOf<ValidationException>());
        Assert.That(_repo.GetParticipants(_tournament!.Id).Count, Is.EqualTo(_count));
    }

    [When("база открывается повторно")]
    public void Reopen()
    {
        _repo = new TournamentRepository(new Db(_path));
        _results = new MatchResultService(_repo);
    }

    [When("сыграны все доступные матчи")]
    public void PlayAll()
    {
        var played = 0;
        while (_repo.GetMatches(_tournament!.Id).FirstOrDefault(m => m.State == MatchState.Scheduled) is { } match)
        {
            Assert.That(played++ < _count * 3, Is.True);
            _results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        }
    }

    [Then("гранд-финал завершён")]
    public void FinalFinished()
    {
        var round = _repo.GetRounds(_tournament!.Id).Single(r => r.Bracket == BracketKind.Final);
        Assert.That(_repo.GetMatches(_tournament.Id).Single(m => m.RoundId == round.Id).State, Is.EqualTo(MatchState.Finished));
    }

    [Then("сумма рейтингов игроков не изменилась")]
    public void RatingSum() => Assert.That(_repo.GetAllPlayers().Sum(p => p.Rating), Is.EqualTo(_count * 1000));

    [Then("сетка содержит свободный проход")]
    public void ContainsBye() => Assert.That((_repo.GetMatches(_tournament!.Id)).Any(m => m.State == MatchState.Bye), Is.True);

    [When("игрок зарегистрирован в транзакции без фиксации")]
    public void RegisterAndRollback()
    {
        using (_repo.BeginTransaction()) _repo.AddPlayer("Откат BDD");
    }

    [Then("реестр игроков пуст")]
    public void EmptyRegistry() => Assert.That(_repo.GetAllPlayers(), Is.Empty);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(_path + suffix);
    }
}
