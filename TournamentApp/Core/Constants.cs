namespace TournamentApp.Core;

/// <summary>Базовые текстовые константы интерфейса и форматов.</summary>
public static class Constants
{
    /// <summary>Базовый рейтинг вновь зарегистрированного игрока (п. 5.1.5 ТЗ).</summary>
    public const int BaseRating = 1000;

    /// <summary>Коэффициент изменения рейтинга за одну победу/поражение (п. 5.1.19 ТЗ).</summary>
    public const int RatingDeltaPerMatch = 25;

    /// <summary>Названия форматов, отображаемые в интерфейсе (п. 5.6.2 ТЗ).</summary>
    public static string FormatName(TournamentFormat format) => format switch
    {
        TournamentFormat.SingleElimination => "Single elimination",
        TournamentFormat.DoubleElimination => "Double elimination",
        TournamentFormat.RoundRobin => "Round robin",
        _ => format.ToString()
    };

    public static string ParticipantTypeName(ParticipantType type) =>
        type == ParticipantType.Player ? "Игрок" : "Команда";

    public static string StateName(MatchState state) => state switch
    {
        MatchState.Pending => "Не сформирован",
        MatchState.Scheduled => "Запланирован",
        MatchState.Finished => "Завершён",
        MatchState.Bye => "Bye (свободный проход)",
        _ => state.ToString()
    };

    public static string BracketName(BracketKind kind, int round) => kind switch
    {
        BracketKind.Winners => $"Сетка победителей, этап {round}",
        BracketKind.Losers => $"Сетка проигравших, этап {round}",
        BracketKind.Final => "Финал",
        _ => $"Этап {round}"
    };
}
namespace TournamentApp.Core;

/// <summary>Базовые текстовые константы интерфейса и форматов.</summary>
public static class Constants
{
    /// <summary>Базовый рейтинг вновь зарегистрированного игрока (п. 5.1.5 ТЗ).</summary>
    public const int BaseRating = 1000;

    /// <summary>Коэффициент изменения рейтинга за одну победу/поражение (п. 5.1.19 ТЗ).</summary>
    public const int RatingDeltaPerMatch = 25;

    /// <summary>Названия форматов, отображаемые в интерфейсе (п. 5.6.2 ТЗ).</summary>
    public static string FormatName(TournamentFormat format) => format switch
    {
        TournamentFormat.SingleElimination => "Single elimination",
        TournamentFormat.DoubleElimination => "Double elimination",
        TournamentFormat.RoundRobin => "Round robin",
        _ => format.ToString()
    };

    public static string ParticipantTypeName(ParticipantType type) =>
        type == ParticipantType.Player ? "Игрок" : "Команда";

    public static string StateName(MatchState state) => state switch
    {
        MatchState.Pending => "Не сформирован",
        MatchState.Scheduled => "Запланирован",
        MatchState.Finished => "Завершён",
        MatchState.Bye => "Bye (свободный проход)",
        _ => state.ToString()
    };

    public static string BracketName(BracketKind kind, int round) => kind switch
    {
        BracketKind.Winners => $"Сетка победителей, этап {round}",
        BracketKind.Losers => $"Сетка проигравших, этап {round}",
        BracketKind.Final => "Финал",
        _ => $"Этап {round}"
    };
}
