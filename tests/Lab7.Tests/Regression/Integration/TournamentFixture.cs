using Microsoft.Data.Sqlite;
using TournamentApp.Core;
using TournamentApp.Data;

namespace Lab7.Tests.Regression.Integration;

public abstract class TournamentFixture
{
    private string _path = null!;
    protected TournamentRepository Repo { get; private set; } = null!;
    protected MatchResultService Results { get; private set; } = null!;
    protected BracketGenerator Brackets { get; private set; } = null!;
    protected string DatabasePath => _path;

    [SetUp]
    public void SetUp()
    {
        _path = Path.Combine(Path.GetTempPath(), $"tms-test-{Guid.NewGuid():N}.db");
        Repo = new(new Db(_path));
        Results = new(Repo);
        Brackets = new(Repo);
    }

    protected (Tournament Tournament, List<Participant> Players) Create(TournamentFormat format, int count)
    {
        var tournament = Repo.CreateTournament("Кубок", format, ParticipantType.Player);
        var players = Enumerable.Range(1, count).Select(i =>
        {
            var player = Repo.AddPlayer($"Игрок {i}");
            return Results.AddParticipant(tournament.Id, ParticipantType.Player, player.Id);
        }).ToList();
        Results.RebuildBracket(tournament.Id);
        return (tournament, players);
    }

    [TearDown]
    public void TearDown()
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _path, ForeignKeys = true, Mode = SqliteOpenMode.ReadWriteCreate }.ToString());
        SqliteConnection.ClearPool(connection);
        foreach (var suffix in new[] { "", "-wal", "-shm" })
            File.Delete(_path + suffix);
    }
}
