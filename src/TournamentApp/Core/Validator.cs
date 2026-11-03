namespace TournamentApp.Core;

/// <summary>Исключение корректности данных (модуль проверки данных, раздел 5.2 ТЗ).</summary>
public class ValidationException : Exception
{
    public ValidationException(string message) : base(message) { }
}

/// <summary>
/// Модуль проверки данных: проверяет корректность пользовательского ввода,
/// наличие обязательных наименований и отсутствие дублирования участников.
/// </summary>
public static class Validator
{
    /// <summary>Проверяет обязательное идентифицирующее наименование (п. 5.2.2 ТЗ).</summary>
    public static string RequireName(string? value, string caption)
    {
        var trimmed = (value ?? "").Trim();
        if (trimmed.Length == 0)
            throw new ValidationException($"Не указано обязательное наименование: {caption.ToLowerInvariant()}.");
        if (trimmed.Length > 100)
            throw new ValidationException($"Наименование «{caption.ToLowerInvariant()}» не должно превышать 100 символов.");
        return trimmed;
    }

    /// <summary>Проверяет название турнира (п. 5.1.1, 5.2.2 ТЗ).</summary>
    public static string RequireTournamentName(string? value) => RequireName(value, "название турнира");

    /// <summary>Проверяет имя игрока (п. 5.1.4, 5.2.2 ТЗ).</summary>
    public static string RequirePlayerName(string? value) => RequireName(value, "имя игрока");

    /// <summary>Проверяет название команды (п. 5.1.7, 5.2.2 ТЗ).</summary>
    public static string RequireTeamName(string? value) => RequireName(value, "название команды");

    /// <summary>Запрещает дублирование наименований участников в пределах одного турнира (п. 5.2.3 ТЗ).</summary>
    public static void EnsureNoDuplicateParticipant(IEnumerable<string> existingNames, string newName)
    {
        if (existingNames.Any(n => string.Equals(n, newName, StringComparison.OrdinalIgnoreCase)))
            throw new ValidationException($"Участник с наименованием «{newName}» уже добавлен в этот турнир.");
    }

    /// <summary>Запрещает дублирование имён игроков в общем реестре.</summary>
    public static void EnsureNoDuplicatePlayerName(IEnumerable<string> existingNames, string newName)
    {
        if (existingNames.Any(n => string.Equals(n, newName, StringComparison.OrdinalIgnoreCase)))
            throw new ValidationException($"Игрок с именем «{newName}» уже зарегистрирован в системе.");
    }

    /// <summary>Запрещает дублирование названий команд в общем реестре.</summary>
    public static void EnsureNoDuplicateTeamName(IEnumerable<string> existingNames, string newName)
    {
        if (existingNames.Any(n => string.Equals(n, newName, StringComparison.OrdinalIgnoreCase)))
            throw new ValidationException($"Команда с названием «{newName}» уже зарегистрирована в системе.");
    }

    /// <summary>Команда должна иметь хотя бы одного игрока в составе (п. 5.1.7 ТЗ).</summary>
    public static void EnsureTeamHasMembers(IReadOnlyList<int> memberIds)
    {
        if (memberIds.Count == 0)
            throw new ValidationException("Состав команды должен содержать хотя бы одного зарегистрированного игрока.");
    }

    /// <summary>Матч должен иметь победителя и проигравшего, различные между собой (п. 5.2.4 ТЗ).</summary>
    public static void EnsureMatchResult(int? winnerId, int? loserId)
    {
        if (winnerId is null || winnerId <= 0)
            throw new ValidationException("Результат матча не может быть сохранён без указания победителя.");
        if (loserId is null || loserId <= 0)
            throw new ValidationException("Результат матча не может быть сохранён без указания проигравшего.");
        if (winnerId == loserId)
            throw new ValidationException("Победитель и проигравший должны быть разными участниками матча.");
    }

    /// <summary>
    /// Счёт матча необязателен; если указан — должен иметь вид «число:число» (п. 5.1.16 ТЗ).
    /// Сохранённый счёт никогда не используется для определения победителя (п. 5.1.17 ТЗ).
    /// </summary>
    public static string NormalizeScore(string? value)
    {
        var trimmed = (value ?? "").Trim().Replace('.', ':').Replace('-', ':');
        if (trimmed.Length == 0) return "";
        var parts = trimmed.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !int.TryParse(parts[0], out var a) || !int.TryParse(parts[1], out var b) || a < 0 || b < 0)
            throw new ValidationException("Счёт матча должен быть указан в формате «числа через двоеточие», например 3:1.");
        return $"{a}:{b}";
    }
        /// <summary>Запрещает удаление сущности, если она используется в активных турнирах.</summary>
    public static void EnsureEntityNotUsedInTournaments(bool isUsed, string entityType, string entityName)
    {
        if (isUsed)
            throw new ValidationException($"Нельзя удалить {entityType.ToLower()} «{entityName}», так как он(а) участвует в одном из турниров. Сначала исключите участника из турнира.");
    }
}
