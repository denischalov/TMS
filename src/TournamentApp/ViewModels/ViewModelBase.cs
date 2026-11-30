using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace TournamentApp.ViewModels;

/// <summary>Базовый класс для ViewModel (паттерн MVVM, объектный подход — п. 5.6.8 ТЗ).</summary>
public abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

/// <summary>Команда-делегат для кнопок интерфейса.</summary>
public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    public void Execute(object? parameter) => _execute(parameter);

    public event EventHandler? CanExecuteChanged
    {
        add { CommandManager.RequerySuggested += value; }
        remove { CommandManager.RequerySuggested -= value; }
    }
}

/// <summary>Элемент списка «участники турнира» с рейтингом и турнирными очками (п. 5.1.23 ТЗ).</summary>
public sealed class ParticipantRow
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string RatingText { get; init; } = "";
    public int TournamentPoints { get; init; }
    public string Status { get; init; } = "";
    public string Display => $"{Name}";
}

/// <summary>Команда, отображаемая в списках матчей/сетки.</summary>
public sealed class MatchRow
{
    public int Id { get; init; }
    public int RoundId { get; init; }
    public string RoundName { get; init; } = "";
    public string Participants { get; init; } = "";
    public string State { get; init; } = "";
    public string Result { get; init; } = "";
    public bool CanSetResult { get; init; }
    public bool IsFinished { get; init; }
    public int? PlayerAId { get; init; }
    public int? PlayerBId { get; init; }
}

/// <summary>Строка итоговой классификации: место, участник, очки.</summary>
public sealed class StandingRow
{
    public int Rank { get; init; }
    public string Name { get; init; } = "";
    public int Points { get; init; }
}