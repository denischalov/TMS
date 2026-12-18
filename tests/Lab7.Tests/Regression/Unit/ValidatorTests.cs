using TournamentApp.Core;

namespace Lab7.Tests.Regression.Unit;

[Category("Unit")]
public class ValidatorTests
{

    [TestCase(null)]
    [TestCase("")]
    [TestCase(" \t\r\n ")]
    public void RequiredNames_RejectMissingInput(string? value)
    {
        Assert.Throws<ValidationException>(() => Validator.RequirePlayerName(value));
        Assert.Throws<ValidationException>(() => Validator.RequireTeamName(value));
        Assert.Throws<ValidationException>(() => Validator.RequireTournamentName(value));
    }

    [TestCase(1)]
    [TestCase(99)]
    [TestCase(100)]
    public void RequiredName_AcceptsBoundaryLengthsAndTrims(int length)
    {
        var name = new string('А', length);
        Assert.That(Validator.RequireName($"  {name}\t", "Имя"), Is.EqualTo(name));
    }

    [TestCase(101)]
    [TestCase(102)]
    public void RequiredName_RejectsTooLongInput(int length) =>
        Assert.Throws<ValidationException>(() => Validator.RequireName(new string('a', length), "Имя"));

    [TestCase("Alice", "ALICE")]
    [TestCase("Артём", "АРТЁМ")]
    public void DuplicateNames_AreCaseInsensitive(string original, string duplicate)
    {
        Assert.Throws<ValidationException>(() => Validator.EnsureNoDuplicateParticipant([original], duplicate));
        Assert.Throws<ValidationException>(() => Validator.EnsureNoDuplicatePlayerName([original], duplicate));
        Assert.Throws<ValidationException>(() => Validator.EnsureNoDuplicateTeamName([original], duplicate));
        Validator.EnsureNoDuplicateParticipant([original], "Другой");
        Validator.EnsureNoDuplicatePlayerName([], original);
        Validator.EnsureNoDuplicateTeamName([], original);
    }

    [Test]
    public void Team_RequiresAtLeastOneMember()
    {
        Assert.Throws<ValidationException>(() => Validator.EnsureTeamHasMembers([]));
        Validator.EnsureTeamHasMembers([1]);
    }

    [TestCase(null, 2)]
    [TestCase(0, 2)]
    [TestCase(-1, 2)]
    [TestCase(1, null)]
    [TestCase(1, 0)]
    [TestCase(1, -1)]
    [TestCase(1, 1)]
    public void MatchResult_RejectsMissingOrIdenticalParticipants(int? winner, int? loser) =>
        Assert.Throws<ValidationException>(() => Validator.EnsureMatchResult(winner, loser));

    [Test]
    public void MatchResult_AcceptsDistinctParticipants() => Validator.EnsureMatchResult(1, 2);

    [TestCase(null, "")]
    [TestCase(" ", "")]
    [TestCase("3:1", "3:1")]
    [TestCase(" 03 : 01 ", "3:1")]
    [TestCase("3-1", "3:1")]
    [TestCase("3.1", "3:1")]
    [TestCase("0:0", "0:0")]
    [TestCase("2147483647:0", "2147483647:0")]
    public void Score_NormalizesSupportedInput(string? value, string expected) =>
        Assert.That(Validator.NormalizeScore(value), Is.EqualTo(expected));

    [TestCase("abc")]
    [TestCase("3:")]
    [TestCase("1:2:3")]
    [TestCase("2147483648:0")]
    public void Score_RejectsInvalidInput(string value) =>
        Assert.Throws<ValidationException>(() => Validator.NormalizeScore(value));

    [TestCase(false)]
    [TestCase(true)]
    public void DeletionGuard_ExhaustiveBooleanDomain(bool used)
    {
        if (used) Assert.Throws<ValidationException>(() => Validator.EnsureEntityNotUsedInTournaments(used, "Игрок", "А"));
        else Assert.DoesNotThrow(() => Validator.EnsureEntityNotUsedInTournaments(used, "Игрок", "А"));
    }
}
