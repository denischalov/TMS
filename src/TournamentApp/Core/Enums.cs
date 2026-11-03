namespace TournamentApp.Core;

/// <summary>Формат проведения турнира (п. 5.1.2 ТЗ).</summary>
public enum TournamentFormat
{
    /// <summary>Одиночный выбывание: проигравший покидает сетку.</summary>
    SingleElimination,

    /// <summary>Двойное выбывание: поражение отправляет в сетку проигравших.</summary>
    DoubleElimination,

    /// <summary>Круговая система: каждый играет с каждым.</summary>
    RoundRobin
}

/// <summary>Вид участника турнира: игрок или команда (п. 5.1.1 ТЗ).</summary>
public enum ParticipantType
{
    Player,
    Team
}

/// <summary>Стадия сетки double elimination.</summary>
public enum BracketKind
{
    /// <summary>Сетка победителей (winners bracket).</summary>
    Winners,

    /// <summary>Сетка проигравших (losers bracket).</summary>
    Losers,

    /// <summary>Финал.</summary>
    Final
}

/// <summary>Состояние матча.</summary>
public enum MatchState
{
    /// <summary>Матч ещё не сформирован (участники не определены).</summary>
    Pending,

    /// <summary>Участники определены, результат не зафиксирован.</summary>
    Scheduled,

    /// <summary>Результат зафиксирован.</summary>
    Finished,

    /// <summary>Свободный проход (bye). Не считается победой (п. 5.1.14 ТЗ).</summary>
    Bye
}
