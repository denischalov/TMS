using System.IO;
using Microsoft.Data.Sqlite;

namespace TournamentApp.Data;

/// <summary>
/// Модуль хранения данных: локальная встраиваемая СУБД SQLite (единый файл, без сервера — п. 5.5.8 ТЗ).
/// Структура обеспечивает раздельное хранение турниров, игроков, команд, составов, матчей и рейтингов (п. 5.5.3 ТЗ).
/// </summary>
public class Db
{
    private readonly string _connectionString;

    public static string DefaultPath =>
        Path.Combine(AppContext.BaseDirectory, "tournaments.db");

    public Db(string? path = null)
    {
        path ??= DefaultPath;
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true,
            Mode = SqliteOpenMode.ReadWriteCreate
        };
        _connectionString = builder.ToString();
        CreateSchema();
    }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        // WAL + нормальная синхронизация: данные, сохранённые до завершённой операции записи,
        // остаются доступными после сбоя приложения (п. 5.2.8 ТЗ).
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL;";
        cmd.ExecuteNonQuery();
        return connection;
    }

    private void CreateSchema()
    {
        using var connection = Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
        CREATE TABLE IF NOT EXISTS players (
            id          INTEGER PRIMARY KEY AUTOINCREMENT,
            name        TEXT NOT NULL UNIQUE,
            rating      INTEGER NOT NULL DEFAULT 1000   -- текущий рейтинг игрока, общий для всех турниров
        );

        CREATE TABLE IF NOT EXISTS teams (
            id          INTEGER PRIMARY KEY AUTOINCREMENT,
            name        TEXT NOT NULL UNIQUE
        );

        CREATE TABLE IF NOT EXISTS team_members (
            team_id     INTEGER NOT NULL REFERENCES teams(id) ON DELETE CASCADE,
            player_id   INTEGER NOT NULL REFERENCES players(id) ON DELETE CASCADE,
            PRIMARY KEY (team_id, player_id)
        );

        CREATE TABLE IF NOT EXISTS tournaments (
            id              INTEGER PRIMARY KEY AUTOINCREMENT,
            name            TEXT NOT NULL UNIQUE,
            format          INTEGER NOT NULL,           -- 0 single elimination, 1 double elimination, 2 round robin
            participant_type INTEGER NOT NULL,          -- 0 игрок, 1 команда
            created_at_utc  TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS participants (
            id              INTEGER PRIMARY KEY AUTOINCREMENT,
            tournament_id   INTEGER NOT NULL REFERENCES tournaments(id) ON DELETE CASCADE,
            type            INTEGER NOT NULL,
            ref_id          INTEGER NOT NULL,
            name            TEXT NOT NULL,              -- наименования уникальны в пределах турнира (п. 5.2.3 ТЗ)
            rating          REAL NOT NULL DEFAULT 0,
            losses          INTEGER NOT NULL DEFAULT 0,
            is_eliminated   INTEGER NOT NULL DEFAULT 0,
            tournament_points INTEGER NOT NULL DEFAULT 0,
            UNIQUE (tournament_id, name)
        );

        CREATE TABLE IF NOT EXISTS rounds (
            id              INTEGER PRIMARY KEY AUTOINCREMENT,
            tournament_id   INTEGER NOT NULL REFERENCES tournaments(id) ON DELETE CASCADE,
            bracket         INTEGER NOT NULL,           -- 0 победители, 1 проигравшие, 2 финал
            round_number    INTEGER NOT NULL,
            name            TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS matches (
            id                  INTEGER PRIMARY KEY AUTOINCREMENT,
            tournament_id       INTEGER NOT NULL REFERENCES tournaments(id) ON DELETE CASCADE,
            round_id            INTEGER NOT NULL REFERENCES rounds(id) ON DELETE CASCADE,
            slot_index          INTEGER NOT NULL DEFAULT 1,
            player_a_id         INTEGER REFERENCES participants(id) ON DELETE SET NULL,
            player_b_id         INTEGER REFERENCES participants(id) ON DELETE SET NULL,
            winner_to_match_id  INTEGER REFERENCES matches(id) ON DELETE SET NULL,
            loser_to_match_id   INTEGER REFERENCES matches(id) ON DELETE SET NULL,
            winner_participant_id INTEGER REFERENCES participants(id) ON DELETE SET NULL,
            loser_participant_id  INTEGER REFERENCES participants(id) ON DELETE SET NULL,
            score               TEXT NOT NULL DEFAULT '',   -- хранится только для отображения (п. 5.1.17 ТЗ)
            state               INTEGER NOT NULL DEFAULT 0,
            group_round         INTEGER NOT NULL DEFAULT 0
        );

        CREATE INDEX IF NOT EXISTS idx_matches_tournament ON matches(tournament_id);
        CREATE INDEX IF NOT EXISTS idx_participants_tournament ON participants(tournament_id);
        ";
        cmd.ExecuteNonQuery();
    }
}
