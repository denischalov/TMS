using TournamentApp.Core;

namespace TournamentApp.Tests.Unit;

[Trait("Category", "Unit")]
public class ValidatorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n ")]
    public void RequiredNames_RejectMissingInput(string? value)
    {
        Assert.Throws<ValidationException>(() => Validator.RequirePlayerName(value));
        Assert.Throws<ValidationException>(() => Validator.RequireTeamName(value));
        Assert.Throws<ValidationException>(() => Validator.RequireTournamentName(value));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(99)]
    [InlineData(100)]
    public void RequiredName_AcceptsBoundaryLengthsAndTrims(int length)
    {
        var name = new string('А', length);
        Assert.Equal(name, Validator.RequireName($"  {name}\t", "Имя"));
    }

    [Theory]
    [InlineData(101)]
    [InlineData(102)]
    public void RequiredName_RejectsTooLongInput(int length) =>
        Assert.Throws<ValidationException>(() => Validator.RequireName(new string('a', length), "Имя"));

    [Theory]
    [InlineData("Alice", "ALICE")]
    [InlineData("Артём", "АРТЁМ")]
    public void DuplicateNames_AreCaseInsensitive(string original, string duplicate)
    {
        Assert.Throws<ValidationException>(() => Validator.EnsureNoDuplicateParticipant([original], duplicate));
        Assert.Throws<ValidationException>(() => Validator.EnsureNoDuplicatePlayerName([original], duplicate));
        Assert.Throws<ValidationException>(() => Validator.EnsureNoDuplicateTeamName([original], duplicate));
        Validator.EnsureNoDuplicateParticipant([original], "Другой");
        Validator.EnsureNoDuplicatePlayerName([], original);
        Validator.EnsureNoDuplicateTeamName([], original);
    }

    [Fact]
    public void Team_RequiresAtLeastOneMember()
    {
        Assert.Throws<ValidationException>(() => Validator.EnsureTeamHasMembers([]));
        Validator.EnsureTeamHasMembers([1]);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(0, 2)]
    [InlineData(-1, 2)]
    [InlineData(1, null)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    [InlineData(1, 1)]
    public void MatchResult_RejectsMissingOrIdenticalParticipants(int? winner, int? loser) =>
        Assert.Throws<ValidationException>(() => Validator.EnsureMatchResult(winner, loser));

    [Fact]
    public void MatchResult_AcceptsDistinctParticipants() => Validator.EnsureMatchResult(1, 2);

    [Theory]
    [InlineData(null, "")]
    [InlineData(" ", "")]
    [InlineData("3:1", "3:1")]
    [InlineData(" 03 : 01 ", "3:1")]
    [InlineData("3-1", "3:1")]
    [InlineData("3.1", "3:1")]
    [InlineData("0:0", "0:0")]
    [InlineData("2147483647:0", "2147483647:0")]
    public void Score_NormalizesSupportedInput(string? value, string expected) =>
        Assert.Equal(expected, Validator.NormalizeScore(value));

    [Theory]
    [InlineData("abc")]
    [InlineData("3:")]
    [InlineData("1:2:3")]
    [InlineData("2147483648:0")]
    public void Score_RejectsInvalidInput(string value) =>
        Assert.Throws<ValidationException>(() => Validator.NormalizeScore(value));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeletionGuard_ExhaustiveBooleanDomain(bool used)
    {
        var error = Record.Exception(() => Validator.EnsureEntityNotUsedInTournaments(used, "Игрок", "А"));
        if (used) Assert.IsType<ValidationException>(error);
        else Assert.Null(error);
    }
}
