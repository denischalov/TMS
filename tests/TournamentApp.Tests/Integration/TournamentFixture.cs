using Microsoft.Data.Sqlite;
using TournamentApp.Core;
using TournamentApp.Data;

namespace TournamentApp.Tests.Integration;

public abstract class TournamentFixture : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"tms-test-{Guid.NewGuid():N}.db");
    protected TournamentRepository Repo { get; }
    protected MatchResultService Results { get; }
    protected BracketGenerator Brackets { get; }
    protected string DatabasePath => _path;

    protected TournamentFixture()
    {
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

    public void Dispose()
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _path, ForeignKeys = true, Mode = SqliteOpenMode.ReadWriteCreate }.ToString());
        SqliteConnection.ClearPool(connection);
        foreach (var suffix in new[] { "", "-wal", "-shm" })
            File.Delete(_path + suffix);
    }
}
