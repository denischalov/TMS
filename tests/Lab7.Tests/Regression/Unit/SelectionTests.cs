using TournamentApp.Core;

namespace Lab7.Tests.Regression.Unit;

[Category("Unit")]
public class SelectionTests
{
    private readonly BracketGenerator _generator = new(null!);

    [Test]
    public void Bye_PrioritizesPointsThenRating_WithoutChangingInput()
    {
        var candidates = new List<Participant>
        {
            new() { Id = 1, TournamentPoints = 0, Rating = 2000 },
            new() { Id = 2, TournamentPoints = 1, Rating = 900 },
            new() { Id = 3, TournamentPoints = 1, Rating = 1100 }
        };
        var selected = _generator.ChooseByeParticipants(candidates, 2);
        Assert.That(selected.Select(p => p.Id), Is.EqualTo(new[] { 3, 2 }));
        Assert.That(candidates.Select(p => p.Id), Is.EqualTo(new[] { 1, 2, 3 }));
    }

    [TestCase(0, 0)]
    [TestCase(1, 1)]
    [TestCase(3, 3)]
    [TestCase(4, 3)]
    public void Bye_RespectsRequestedCountAndNeverRepeats(int count, int expected)
    {
        var candidates = Enumerable.Range(1, 3).Select(id => new Participant { Id = id, Rating = 1000 }).ToList();
        var result = _generator.ChooseByeParticipants(candidates, count);
        Assert.That(result.Count, Is.EqualTo(expected));
        Assert.That(result.Select(p => p.Id).Distinct().Count(), Is.EqualTo(expected));
        foreach (var p in result) { Assert.That(candidates, Does.Contain(p)); }
    }

    [Test]
    public void Bye_EmptyPool_ReturnsEmpty() => Assert.That(_generator.ChooseByeParticipants([], 1), Is.Empty);

    [TestCase(1000, 1000, 1000)]
    [TestCase(1000, 1025, 1012.5)]
    [TestCase(0, 1, 0.5)]
    public void TeamRating_IsAverageOfCurrentRatings(int first, int second, double expected)
    {
        var team = new Team { MemberRatings = [first, second] };
        Assert.That(team.GetRating(), Is.EqualTo(expected));
    }

    [Test]
    public void TeamRating_EmptyRosterIsZero_AndRoundsToTwoDecimals()
    {
        Assert.That(new Team().GetRating(), Is.EqualTo(0));
        Assert.That(new Team { MemberRatings = [1000, 1000, 1001] }.GetRating(), Is.EqualTo(1000.33));
    }
}
