using TournamentApp.Core;

using TournamentApp.ViewModels;
using Moq;

namespace Lab7.Tests.Unit;

[Category("Unit")]
public class DomainTests
{

    [TestCase(TournamentFormat.SingleElimination, "Single elimination")]
    [TestCase(TournamentFormat.DoubleElimination, "Double elimination")]
    [TestCase(TournamentFormat.RoundRobin, "Round robin")]
    [TestCase((TournamentFormat)99, "99")]
    public void FormatLabel_PreservesMeaning(TournamentFormat format, string expected) =>
        Assert.That(Constants.FormatName(format), Is.EqualTo(expected));

    [TestCase(MatchState.Pending, "Не сформирован")]
    [TestCase(MatchState.Scheduled, "Запланирован")]
    [TestCase(MatchState.Finished, "Завершён")]
    [TestCase(MatchState.Bye, "Bye (свободный проход)")]
    [TestCase((MatchState)99, "99")]
    public void MatchLabel_CoversEveryState(MatchState state, string expected) =>
        Assert.That(Constants.StateName(state), Is.EqualTo(expected));

    [TestCase(ParticipantType.Player, "Игрок")]
    [TestCase(ParticipantType.Team, "Команда")]
    public void ParticipantLabel_DistinguishesPlayersAndTeams(ParticipantType type, string expected) =>
        Assert.That(Constants.ParticipantTypeName(type), Is.EqualTo(expected));

    [TestCase(BracketKind.Winners, 2, "Сетка победителей, этап 2")]
    [TestCase(BracketKind.Losers, 3, "Сетка проигравших, этап 3")]
    [TestCase(BracketKind.Final, 1, "Финал")]
    [TestCase((BracketKind)99, 4, "Этап 4")]
    public void BracketLabel_UsesRoundNumber(BracketKind kind, int round, string expected) =>
        Assert.That(Constants.BracketName(kind, round), Is.EqualTo(expected));

    [TestCase("  Кубок ПИН-33  ", "Кубок ПИН-33")]
    [TestCase("O'Brien", "O'Brien")]
    [TestCase("<script>test</script>", "<script>test</script>")]
    [TestCase("Игрок №1", "Игрок №1")]
    public void Names_PreserveLiteralUnicodeAndPunctuation(string value, string expected) =>
        Assert.That(Validator.RequireTournamentName(value), Is.EqualTo(expected));

    [TestCase("0:1", "0:1")]
    [TestCase("1:0", "1:0")]
    [TestCase("000:001", "0:1")]
    [TestCase("2147483647:2147483646", "2147483647:2147483646")]
    public void Score_AcceptsIntegerBoundaries(string value, string expected) =>
        Assert.That(Validator.NormalizeScore(value), Is.EqualTo(expected));

    [TestCase("1.5:2")]
    [TestCase("1,5:2")]
    [TestCase("2:2147483648")]
    [TestCase("1:word")]
    public void Score_RejectsFractionOverflowAndText(string value) =>
        Assert.Throws<ValidationException>(() => Validator.NormalizeScore(value));

    [Test]
    [Category("Mock")]
    public void RelayCommand_InvokesActionWithOriginalParameter()
    {
        var parameter = new object();
        var action = new Mock<Action<object?>>(MockBehavior.Strict);
        action.Setup(callback => callback(parameter));
        var command = new RelayCommand(action.Object);
        Assert.That(command.CanExecute(parameter), Is.True);
        command.Execute(parameter);
        action.Verify(callback => callback(parameter), Times.Once);
        action.VerifyNoOtherCalls();
    }

    [TestCase(false)]
    [TestCase(true)]
    [Category("Mock")]
    public void RelayCommand_ExposesCanExecutePredicate(bool allowed)
    {
        var parameter = new object();
        var predicate = new Mock<Func<object?, bool>>(MockBehavior.Strict);
        predicate.Setup(callback => callback(parameter)).Returns(allowed);
        var command = new RelayCommand(_ => { }, predicate.Object);
        Assert.That(command.CanExecute(parameter), Is.EqualTo(allowed));
        predicate.Verify(callback => callback(parameter), Times.Once);
        predicate.VerifyNoOtherCalls();
    }

    [Test]
    [Category("Mock")]
    public void RelayCommand_ExecutePassesNullToAction()
    {
        var action = new Mock<Action<object?>>(MockBehavior.Strict);
        action.Setup(callback => callback(null));
        var command = new RelayCommand(action.Object);
        command.Execute(null);
        action.Verify(callback => callback(null), Times.Once);
        action.VerifyNoOtherCalls();
    }

    [Test]
    [Category("Mock")]
    public void RelayCommand_CanExecuteDoesNotInvokeAction()
    {
        var action = new Mock<Action<object?>>(MockBehavior.Strict);
        var command = new RelayCommand(action.Object);
        Assert.That(command.CanExecute(null), Is.True);
        action.Verify(callback => callback(It.IsAny<object?>()), Times.Never);
    }
}
