namespace TournamentApp.Core;

/// <summary>Игрок — базовая сущность реестра системы. Рейтинг общий для всех турниров (п. 5.1.18 ТЗ).</summary>
public class Player
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Rating { get; set; } = Constants.BaseRating;
}

/// <summary>Команда, составленная из зарегистрированных игроков (п. 5.1.7 ТЗ).</summary>
public class Team
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    /// <summary>Идентификаторы игроков, входящих в состав.</summary>
    public List<int> MemberPlayerIds { get; set; } = new();

    /// <summary>
    /// Рейтинг команды = среднее арифметическое текущих рейтингов игроков состава (п. 5.1.21 ТЗ).
    /// Пустой состав трактуется как рейтинг 0.
    /// </summary>
    public double GetRating()
    {
        if (MemberRatings.Count == 0) return 0;
        return Math.Round(MemberRatings.Average(), 2);
    }

    /// <summary>Рейтинги игроков состава (заполняются репозиторием при загрузке).</summary>
    public List<int> MemberRatings { get; set; } = new();

    /// <summary>Имена игроков состава (заполняются репозиторием при загрузке).</summary>
    public List<string> MemberNames { get; set; } = new();
}

/// <summary>Турнир: название, формат, вид участника.</summary>
public class Tournament
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public TournamentFormat Format { get; set; }
    public ParticipantType ParticipantType { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Участник турнира (ссылка на игрока или команду).</summary>
public class Participant
{
    public int Id { get; set; }
    public int TournamentId { get; set; }

    /// <summary>Тип участника наследуется от настройки турнира.</summary>
    public ParticipantType Type { get; set; }

    public int RefId { get; set; }

    /// <summary>Наименование участника (название игрока или команды).</summary>
    public string Name { get; set; } = "";

    /// <summary>Текущий рейтинг (рейтинг игрока или средний рейтинг команды).</summary>
    public double Rating { get; set; }

    /// <summary>Количество поражений в формате double elimination.</summary>
    public int Losses { get; set; }

    /// <summary>Признак выбывания (для single/double elimination).</summary>
    public bool IsEliminated { get; set; }

    /// <summary>Турнирные очки участника = количество побед в матчах данного турнира (п. 5.1.22 ТЗ).</summary>
    public int TournamentPoints { get; set; }
}

/// <summary>Этап турнира (раунд сетки).</summary>
public class TournamentRound
{
    public int Id { get; set; }
    public int TournamentId { get; set; }
    public BracketKind Bracket { get; set; }

    /// <summary>Порядковый номер этапа внутри своей сетки, начиная с 1.</summary>
    public int RoundNumber { get; set; }

    public string Name { get; set; } = "";
}

/// <summary>Матч турнира. Счёт хранится, но не используется при расчётах (п. 5.1.17 ТЗ).</summary>
public class Match
{
    public int Id { get; set; }
    public int TournamentId { get; set; }
    public int RoundId { get; set; }

    /// <summary>Позиция матча в этапе (нумерация с 1).</summary>
    public int SlotIndex { get; set; }

    public int? PlayerAId { get; set; }
    public int? PlayerBId { get; set; }

    /// <summary>Ссылка на матч следующего этапа, куда попадает победитель.</summary>
    public int? WinnerToMatchId { get; set; }

    /// <summary>Ссылка на матч сетки проигравших, куда попадает проигравший (double elimination).</summary>
    public int? LoserToMatchId { get; set; }

    public int? WinnerParticipantId { get; set; }
    public int? LoserParticipantId { get; set; }

    /// <summary>Сохранённый счёт матча, например "3:1". Отображается рядом с результатом (п. 5.6.5 ТЗ).</summary>
    public string Score { get; set; } = "";

    public MatchState State { get; set; } = MatchState.Pending;

    /// <summary>Номер тура для формата round robin.</summary>
    public int GroupRound { get; set; }

    // Имена участников заполняются репозиторием для отображения в интерфейсе.
    public string NameA { get; set; } = "";
    public string NameB { get; set; } = "";
    public string WinnerName { get; set; } = "";
    public string LoserName { get; set; } = "";
    public string RoundName { get; set; } = "";
}
