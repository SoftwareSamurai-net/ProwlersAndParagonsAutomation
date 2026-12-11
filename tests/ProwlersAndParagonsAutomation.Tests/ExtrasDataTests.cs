using ProwlersAndParagonsAutomation.Engine;

namespace ProwlersAndParagonsAutomation.Tests;

/// <summary>
/// Chapter 8's six Extras (pp.121-123), transcribed from the book into
/// <c>data/rules/npc_extras.json</c>. Every figure here is the printed one; a failure means the
/// data drifted from the page named in <c>source_ref</c>, not that the test is stale.
/// </summary>
[Collection(SharedRules.Name)]
public sealed class ExtrasDataTests
{
    private readonly RulesFixture _f;

    public ExtrasDataTests(RulesFixture fixture) => _f = fixture;

    [Fact]
    public void ThereAreSixExtras() => Assert.Equal(6, _f.Rules.Extras.Count);

    [Theory]
    [InlineData("civilian", "Civilian", 4, 2, 2, 2, 2, 2, 2, 2, 2, null)]
    [InlineData("cop", "Cop", 6, 3, 3, 3, 2, 3, 3, 2, 3, "Shooters")]
    [InlineData("detective", "Cop, Detective", 8, 3, 3, 4, 4, 3, 3, 3, 3, "Shooters")]
    [InlineData("commando", "Commando", 7, 4, 4, 3, 2, 4, 4, 3, 5, "Shooters")]
    [InlineData("crime_lord", "Crime Lord", 7, 3, 3, 3, 4, 3, 3, 3, 3, "Shooters")]
    [InlineData("mook", "Mook", 5, 4, 3, 2, 2, 4, 4, 2, 3, "Shooters")]
    public void EveryExtraMatchesItsPrintedStatBlock(
        string id, string name, int edge, int health,
        int agility, int perception, int intellect, int toughness, int might, int willpower,
        int minionThreat, string? minionThreatNote)
    {
        var e = _f.Rules.GetExtra(id);

        Assert.NotNull(e);
        Assert.Equal(name, e.Name);
        Assert.Equal(edge, e.Edge);
        Assert.Equal(health, e.Health);
        Assert.Equal(agility, e.Abilities.Agility);
        Assert.Equal(perception, e.Abilities.Perception);
        Assert.Equal(intellect, e.Abilities.Intellect);
        Assert.Equal(toughness, e.Abilities.Toughness);
        Assert.Equal(might, e.Abilities.Might);
        Assert.Equal(willpower, e.Abilities.Willpower);
        Assert.Equal(minionThreat, e.MinionThreat);
        Assert.Equal(minionThreatNote, e.MinionThreatNote);
    }

    /// <summary>
    /// Only the Crime Lord carries a Flaws line; every other Extra prints "None". This is the
    /// one field the table above leaves out because it is a string rather than a number.
    /// </summary>
    [Theory]
    [InlineData("civilian", null)]
    [InlineData("cop", null)]
    [InlineData("detective", null)]
    [InlineData("commando", null)]
    [InlineData("crime_lord", "Enemy (honest cops)")]
    [InlineData("mook", null)]
    public void OnlyTheCrimeLordCarriesAFlawsLine(string id, string? flaws) =>
        Assert.Equal(flaws, _f.Rules.GetExtra(id)!.Flaws);

    /// <summary>
    /// The printed Edge and Health are not transcribed in isolation: they are what the engine's
    /// own Edge and Health formulas answer for the printed Abilities, exactly as
    /// <c>PrebuiltHeroTests</c> rebuilds the twenty published Heroes. An Extra is never put
    /// through the engine by <c>npc/</c> (it is a stat block, not a build) -- this is the test's
    /// own corroboration that the two numbers agree, not a claim about how the sheet is used.
    /// </summary>
    [Theory]
    [InlineData("civilian")]
    [InlineData("cop")]
    [InlineData("detective")]
    [InlineData("commando")]
    [InlineData("crime_lord")]
    [InlineData("mook")]
    public void ThePrintedEdgeAndHealthAreWhatTheEnginesFormulasAnswer(string id)
    {
        var e = _f.Rules.GetExtra(id)!;
        var sheet = new CharacterSheet();
        sheet.AbilityRanks["agility"] = e.Abilities.Agility;
        sheet.AbilityRanks["perception"] = e.Abilities.Perception;
        sheet.AbilityRanks["intellect"] = e.Abilities.Intellect;
        sheet.AbilityRanks["toughness"] = e.Abilities.Toughness;
        sheet.AbilityRanks["might"] = e.Abilities.Might;
        sheet.AbilityRanks["willpower"] = e.Abilities.Willpower;

        Assert.Equal(e.Edge, _f.Derived.CalculateEdge(sheet));
        Assert.Equal(e.Health, _f.Derived.CalculateHealth(sheet));
    }

    [Fact]
    public void EveryExtraNamesItsPageAndEveryFieldItVerified()
    {
        foreach (var e in _f.Rules.Extras)
        {
            Assert.False(string.IsNullOrWhiteSpace(e.SourceRef));
            Assert.NotEmpty(e.VerifiedFields);
        }
    }

    /// <summary>
    /// The six ids this project reads elsewhere (<c>NpcDesigner.DesignStatBlock</c>'s "extra"
    /// kind). A seventh entry added to the data without a line added here is the shape of drift
    /// this file exists to catch.
    /// </summary>
    [Fact]
    public void TheSixIdsAreExactlyThoseSix() =>
        Assert.Equal(
            new List<string> { "civilian", "cop", "detective", "commando", "crime_lord", "mook" },
            _f.Rules.Extras.Select(e => e.Id).ToList());
}
