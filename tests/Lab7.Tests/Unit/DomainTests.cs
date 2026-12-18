using TournamentApp.Core;

using TournamentApp.ViewModels;

namespace Lab7.Tests.Unit;

[Trait("Category", "Unit")]
public class DomainTests
{
    [Theory]
    [InlineData(TournamentFormat.SingleElimination, "Single elimination")]
    [InlineData(TournamentFormat.DoubleElimination, "Double elimination")]
    [InlineData(TournamentFormat.RoundRobin, "Round robin")]
    [InlineData((TournamentFormat)99, "99")]
    public void FormatLabel_PreservesMeaning(TournamentFormat format, string expected) =>
        Assert.Equal(expected, Constants.FormatName(format));

    [Theory]
    [InlineData(MatchState.Pending, "Не сформирован")]
    [InlineData(MatchState.Scheduled, "Запланирован")]
    [InlineData(MatchState.Finished, "Завершён")]
    [InlineData(MatchState.Bye, "Bye (свободный проход)")]
    [InlineData((MatchState)99, "99")]
    public void MatchLabel_CoversEveryState(MatchState state, string expected) =>
        Assert.Equal(expected, Constants.StateName(state));

    [Theory]
    [InlineData(ParticipantType.Player, "Игрок")]
    [InlineData(ParticipantType.Team, "Команда")]
    public void ParticipantLabel_DistinguishesPlayersAndTeams(ParticipantType type, string expected) =>
        Assert.Equal(expected, Constants.ParticipantTypeName(type));

    [Theory]
    [InlineData(BracketKind.Winners, 2, "Сетка победителей, этап 2")]
    [InlineData(BracketKind.Losers, 3, "Сетка проигравших, этап 3")]
    [InlineData(BracketKind.Final, 1, "Финал")]
    [InlineData((BracketKind)99, 4, "Этап 4")]
    public void BracketLabel_UsesRoundNumber(BracketKind kind, int round, string expected) =>
        Assert.Equal(expected, Constants.BracketName(kind, round));

    [Theory]
    [InlineData("  Кубок ПИН-33  ", "Кубок ПИН-33")]
    [InlineData("O'Brien", "O'Brien")]
    [InlineData("<script>test</script>", "<script>test</script>")]
    [InlineData("Игрок №1", "Игрок №1")]
    public void Names_PreserveLiteralUnicodeAndPunctuation(string value, string expected) =>
        Assert.Equal(expected, Validator.RequireTournamentName(value));

    [Theory]
    [InlineData("0:1", "0:1")]
    [InlineData("1:0", "1:0")]
    [InlineData("000:001", "0:1")]
    [InlineData("2147483647:2147483646", "2147483647:2147483646")]
    public void Score_AcceptsIntegerBoundaries(string value, string expected) =>
        Assert.Equal(expected, Validator.NormalizeScore(value));

    [Theory]
    [InlineData("1.5:2")]
    [InlineData("1,5:2")]
    [InlineData("2:2147483648")]
    [InlineData("1:word")]
    public void Score_RejectsFractionOverflowAndText(string value) =>
        Assert.Throws<ValidationException>(() => Validator.NormalizeScore(value));

    [Fact]
    public void RelayCommand_InvokesActionWithOriginalParameter()
    {
        object? actual = null;
        var command = new RelayCommand(parameter => actual = parameter);
        var parameter = new object();
        Assert.True(command.CanExecute(parameter));
        command.Execute(parameter);
        Assert.Same(parameter, actual);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RelayCommand_ExposesCanExecutePredicate(bool allowed)
    {
        var command = new RelayCommand(_ => { }, _ => allowed);
        Assert.Equal(allowed, command.CanExecute(null));
    }
}
