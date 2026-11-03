using TournamentApp.Core;

namespace TournamentApp.Tests.Unit;

[Trait("Category", "Unit")]
public class SelectionTests
{
    private readonly BracketGenerator _generator = new(null!);

    [Fact]
    public void Bye_PrioritizesPointsThenRating_WithoutChangingInput()
    {
        var candidates = new List<Participant>
        {
            new() { Id = 1, TournamentPoints = 0, Rating = 2000 },
            new() { Id = 2, TournamentPoints = 1, Rating = 900 },
            new() { Id = 3, TournamentPoints = 1, Rating = 1100 }
        };
        var selected = _generator.ChooseByeParticipants(candidates, 2);
        Assert.Equal(new[] { 3, 2 }, selected.Select(p => p.Id));
        Assert.Equal(new[] { 1, 2, 3 }, candidates.Select(p => p.Id));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(4, 3)]
    public void Bye_RespectsRequestedCountAndNeverRepeats(int count, int expected)
    {
        var candidates = Enumerable.Range(1, 3).Select(id => new Participant { Id = id, Rating = 1000 }).ToList();
        var result = _generator.ChooseByeParticipants(candidates, count);
        Assert.Equal(expected, result.Count);
        Assert.Equal(expected, result.Select(p => p.Id).Distinct().Count());
        Assert.All(result, p => Assert.Contains(p, candidates));
    }

    [Fact]
    public void Bye_EmptyPool_ReturnsEmpty() => Assert.Empty(_generator.ChooseByeParticipants([], 1));

    [Theory]
    [InlineData(1000, 1000, 1000)]
    [InlineData(1000, 1025, 1012.5)]
    [InlineData(0, 1, 0.5)]
    public void TeamRating_IsAverageOfCurrentRatings(int first, int second, double expected)
    {
        var team = new Team { MemberRatings = [first, second] };
        Assert.Equal(expected, team.GetRating());
    }

    [Fact]
    public void TeamRating_EmptyRosterIsZero_AndRoundsToTwoDecimals()
    {
        Assert.Equal(0, new Team().GetRating());
        Assert.Equal(1000.33, new Team { MemberRatings = [1000, 1000, 1001] }.GetRating());
    }
}
