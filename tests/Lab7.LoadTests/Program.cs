using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TournamentApp.Core;
using TournamentApp.Data;

var output = Path.GetFullPath(args.Length > 0 ? args[0] : "artifacts/lab7/load");
Directory.CreateDirectory(output);
var runId = Guid.NewGuid().ToString("N");
var database = Path.Combine(output, $"load-{runId}.db");
var repo = new TournamentRepository(new Db(database));
using (var transaction = repo.BeginTransaction())
{
    for (var i = 0; i < 1000; i++) repo.AddPlayer($"Нагрузка {i:D4}");
    transaction.Commit();
}
var results = new MatchResultService(repo);
var tournament = repo.CreateTournament("Нагрузка RR32", TournamentFormat.RoundRobin, ParticipantType.Player);
foreach (var player in repo.GetAllPlayers().Take(32)) results.AddParticipant(tournament.Id, ParticipantType.Player, player.Id);
results.RebuildBracket(tournament.Id);
var matches = repo.GetMatches(tournament.Id);
Require(matches.Count == 496, "Неверное количество матчей RR32");
for (var i = 0; i < 10; i++) repo.GetAllPlayers();
var measurements = new List<Measurement>();
var profiles = new List<Profile>();

foreach (var workers in new[] { 1, 4, 8 })
{
    var repositories = Enumerable.Range(0, workers).Select(_ => new TournamentRepository(new Db(database))).ToArray();
    profiles.Add(await Run($"read-{workers}", workers, 150, (worker, operation) =>
    {
        var current = repositories[worker];
        Require(current.GetAllPlayers().Count == 1000, "Потерян игрок при чтении");
        Require(current.GetParticipants(tournament.Id).Count == 32, "Потерян участник");
        Require(current.GetMatch(matches[operation % matches.Count].Id).TournamentId == tournament.Id, "Чужой матч");
    }));
}

var writers = Enumerable.Range(0, 4).Select(_ => new TournamentRepository(new Db(database))).ToArray();
profiles.Add(await Run("write-4", 4, 50, (worker, operation) =>
{
    var name = $"Запись {worker}-{operation}";
    var player = writers[worker].AddPlayer(name);
    Require(writers[worker].GetPlayer(player.Id).Name == name, "Запись не сохранилась");
}));
Require(repo.GetAllPlayers().Count == 1200, "Количество игроков после параллельной записи не равно 1200");

profiles.Add(await Run("result-save-clear", 1, 40, (_, operation) =>
{
    var match = repo.GetMatch(matches[operation].Id);
    results.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
    Require(repo.GetMatch(match.Id).State == MatchState.Finished, "Результат не записан");
    results.ClearResult(match.Id);
    Require(repo.GetMatch(match.Id).State == MatchState.Scheduled, "Результат не отменён");
}));
Require(repo.GetAllPlayers().Sum(p => p.Rating) == 1_200_000, "Сумма рейтингов изменилась после отмены");

var steadyReaders = Enumerable.Range(0, 8).Select(_ => new TournamentRepository(new Db(database))).ToArray();
profiles.Add(await Run("steady-read-8", 8, 0, (worker, operation) =>
{
    Require(steadyReaders[worker].GetAllPlayers().Count == 1200, "Нарушена полнота реестра");
    Require(steadyReaders[worker].GetParticipants(tournament.Id).Count == 32, "Потерян участник");
    Require(steadyReaders[worker].GetMatch(matches[operation % matches.Count].Id).TournamentId == tournament.Id, "Чужой матч");
}, 10));

var mixedRepositories = Enumerable.Range(0, 5).Select(_ => new TournamentRepository(new Db(database))).ToArray();
var mixedResults = new MatchResultService(mixedRepositories[0]);
profiles.Add(await Run("mixed-5", 5, 0, (worker, operation) =>
{
    if (worker == 0)
    {
        var match = mixedRepositories[0].GetMatch(matches[0].Id);
        mixedResults.RecordResult(match.Id, match.PlayerAId!.Value, match.PlayerBId!.Value, "3:1");
        mixedResults.ClearResult(match.Id);
    }
    else
    {
        Require(mixedRepositories[worker].GetAllPlayers().Count == 1200, "Потеря данных при смешанной нагрузке");
        Require(mixedRepositories[worker].GetMatch(matches[operation % matches.Count].Id).TournamentId == tournament.Id, "Чужой матч");
    }
}, 10));
Require(repo.GetAllPlayers().Sum(p => p.Rating) == 1_200_000, "Смешанная нагрузка изменила сумму рейтингов");
Require(repo.GetMatches(tournament.Id).All(m => m.State == MatchState.Scheduled), "После смешанной нагрузки остался результат");

foreach (var size in new[] { 16, 32, 64 })
{
    var scaleTournament = repo.CreateTournament($"Масштаб {size}", TournamentFormat.RoundRobin, ParticipantType.Player);
    foreach (var player in repo.GetAllPlayers().Take(size)) results.AddParticipant(scaleTournament.Id, ParticipantType.Player, player.Id);
    profiles.Add(await Run($"rebuild-{size}", 1, 5, (_, _) =>
    {
        results.RebuildBracket(scaleTournament.Id);
        Require(repo.GetMatches(scaleTournament.Id).Count == size * (size - 1) / 2, "Неполная круговая сетка");
    }));
}

using (var connection = new Db(database).Open())
using (var command = connection.CreateCommand())
{
    command.CommandText = "PRAGMA integrity_check";
    Require((string?)command.ExecuteScalar() == "ok", "Нарушена целостность SQLite");
    command.CommandText = "PRAGMA foreign_key_check";
    using var reader = command.ExecuteReader();
    Require(!reader.Read(), "Нарушены внешние ключи");
}

var report = new
{
    runId,
    executedAtUtc = DateTimeOffset.UtcNow,
    environment = new { os = Environment.OSVersion.ToString(), framework = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription, cpuCount = Environment.ProcessorCount, machine = Environment.MachineName },
    dataset = new { initialPlayers = 1000, finalPlayers = 1200, participants = 32, matches = 496, warmupReads = 10 },
    integrityCheck = "ok",
    foreignKeyCheck = "ok",
    profiles,
    passed = profiles.All(p => p.Passed)
};
File.WriteAllText(Path.Combine(output, "summary.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
var rows = new List<string> { "profile,worker,operation,latency_ms,success,error" };
rows.AddRange(measurements.OrderBy(x => x.Profile).ThenBy(x => x.Worker).ThenBy(x => x.Operation)
    .Select(x => $"{x.Profile},{x.Worker},{x.Operation},{x.LatencyMs.ToString("F4", CultureInfo.InvariantCulture)},{x.Success},\"{x.Error.Replace("\"", "\"\"")}\""));
File.WriteAllLines(Path.Combine(output, "measurements.csv"), rows, Encoding.UTF8);
Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
SqliteConnection.ClearAllPools();
return report.passed ? 0 : 1;

async Task<Profile> Run(string name, int workers, int operationsPerWorker, Action<int, int> action, int durationSeconds = 0)
{
    var samples = Enumerable.Range(0, workers).Select(_ => new List<Measurement>()).ToArray();
    using var gate = new CountdownEvent(1);
    var errors = 0;
    var tasks = Enumerable.Range(0, workers).Select(worker => Task.Run(() =>
    {
        gate.Wait();
        var workerTime = Stopwatch.StartNew();
        for (var operation = 0; durationSeconds > 0 ? workerTime.Elapsed.TotalSeconds < durationSeconds : operation < operationsPerWorker; operation++)
        {
            var watch = Stopwatch.StartNew();
            var success = true;
            var error = "";
            try { action(worker, operation); }
            catch (Exception exception)
            {
                success = false;
                error = exception.GetType().Name + ": " + exception.Message;
                Interlocked.Increment(ref errors);
            }
            samples[worker].Add(new Measurement(name, worker, operation, watch.Elapsed.TotalMilliseconds, success, error));
        }
    })).ToArray();
    using var process = Process.GetCurrentProcess();
    var cpuBefore = process.TotalProcessorTime;
    var allocatedBefore = GC.GetTotalAllocatedBytes(true);
    var elapsed = Stopwatch.StartNew();
    gate.Signal();
    await Task.WhenAll(tasks);
    elapsed.Stop();
    var cpuTime = (process.TotalProcessorTime - cpuBefore).TotalMilliseconds;
    var allocatedBytes = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
    var completed = samples.SelectMany(items => items).ToArray();
    measurements.AddRange(completed);
    var result = new Profile(name, workers, operationsPerWorker, durationSeconds, completed.Length, errors, elapsed.Elapsed.TotalSeconds,
        completed.Average(item => item.LatencyMs), completed.Max(item => item.LatencyMs), completed.Length / elapsed.Elapsed.TotalSeconds,
        cpuTime, allocatedBytes, errors == 0);
    Console.Error.WriteLine($"{name}: {completed.Length} операций, ошибок {errors}, среднее={result.MeanMs:F2} мс");
    return result;
}

static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
record Measurement(string Profile, int Worker, int Operation, double LatencyMs, bool Success, string Error);
record Profile(string Name, int Workers, int OperationsPerWorker, int RequestedDurationSeconds, int Total, int Errors, double DurationSeconds,
    double MeanMs, double MaxMs, double ThroughputPerSecond, double CpuTimeMs, long AllocatedBytes, bool Passed);
