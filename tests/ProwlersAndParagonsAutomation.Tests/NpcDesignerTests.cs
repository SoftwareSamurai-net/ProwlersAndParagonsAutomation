using System.Text.Json.Nodes;
using ProwlersAndParagonsAutomation.Cli.Headless;
using ProwlersAndParagonsAutomation.Engine;
using ProwlersAndParagonsAutomation.Npc;

namespace ProwlersAndParagonsAutomation.Tests;

/// <summary>
/// The NPC designer (<c>npc/</c>) and its headless command. Every figure asserted here is the
/// engine's own — <see cref="CostCalculator.TotalCost"/> and <see cref="CharacterValidator.Validate"/>
/// on the sheet the designer handed back — never the designer's account of what it spent.
/// </summary>
[Collection(SharedRules.Name)]
public sealed class NpcDesignerTests
{
    private readonly RulesFixture _f;

    public NpcDesignerTests(RulesFixture f) => _f = f;

    private NpcDesigner Designer => new(_f.Rules, _f.Costs, _f.Validator);

    private static NpcRequest Mindbender(string tier, int seed = 7) => new()
    {
        Name = "Test Foe",
        Kind = "foe",
        Tier = tier,
        Seed = seed,
        Powers = ["Cloud Minds", "blast", "Lightning Reflexes"],
        Talents = ["charm"]
    };

    [Theory]
    [InlineData("street_level")]
    [InlineData("low_level")]
    [InlineData("standard")]
    [InlineData("high_level")]
    [InlineData("legendary")]
    [InlineData("iconic")]
    public void EveryTierDesignsALegalSheetThatSpendsTheWholeBudget(string tier)
    {
        var design = Designer.Design(Mindbender(tier));
        var budget = _f.Rules.GetTier(tier)!.HeroPoints;

        // The positive control: the requested Powers are on the sheet and the first has been
        // raised, so "legal" is not the verdict on a sheet that bought nothing.
        Assert.Contains(design.Sheet.SelectedPowers, p => p.PowerId == "cloud_minds" && p.PurchasedRanks > 1);
        Assert.Equal(budget, _f.Costs.TotalCost(design.Sheet));
        Assert.True(_f.Validator.Validate(design.Sheet).IsValid,
            string.Join("; ", _f.Validator.Validate(design.Sheet).Errors.Select(e => e.Code)));
    }

    /// <summary>
    /// Spending the whole budget is not enough on its own: a sheet with every point in one Power
    /// and every Ability at the package floor spends it too. A designed NPC is rounded: the first
    /// Power at the Trait Cap, Edge's two Abilities near it, and every Ability above the floor.
    /// </summary>
    [Fact]
    public void TheSheetIsRoundedNotOneSpike()
    {
        var sheet = Designer.Design(Mindbender("standard")).Sheet;
        var cap = _f.Rules.GetTier("standard")!.TraitCapRank;
        var floor = _f.Rules.CreationRules.OptionalPackages.Single(p => p.Id == sheet.SelectedPackageId).AbilitiesRank;

        Assert.Equal(cap, sheet.GetPower("cloud_minds")!.PurchasedRanks);
        Assert.InRange(sheet.GetAbilityRank("perception"), cap - 2, cap);
        Assert.InRange(sheet.GetAbilityRank("agility"), cap - 2, cap);
        Assert.All(_f.Rules.Abilities, a => Assert.True(sheet.GetAbilityRank(a.Id) > floor, $"{a.Id} left at the floor"));
    }

    [Fact]
    public void AGodTierSheetSpendsItsOwnBudgetAndCarriesOnlyTheOverspend()
    {
        var design = Designer.Design(Mindbender(NpcDesigner.GodTier) with { Budget = 260 });
        var errors = _f.Validator.Validate(design.Sheet).Errors.Select(e => e.Code).Distinct().ToList();

        Assert.Equal(260, _f.Costs.TotalCost(design.Sheet));
        Assert.True(design.Sheet.UnlimitedBudget);
        Assert.Equal([NpcDesigner.OverBudget], errors);
        Assert.True(design.IsUsable);
    }

    [Fact]
    public void TheSameRequestAndSeedDesignTheSameSheet()
    {
        var a = CharacterSheetJson.Write(Designer.Design(Mindbender("standard", 3)).Sheet);
        var b = CharacterSheetJson.Write(Designer.Design(Mindbender("standard", 3)).Sheet);

        Assert.Equal(a, b);
    }

    [Fact]
    public void AFoeIsAVillainWithTwoFlawsAndAHeroIsNotAndHasOne()
    {
        var foe = Designer.Design(Mindbender("standard")).Sheet;
        var hero = Designer.Design(Mindbender("standard") with { Kind = "hero" }).Sheet;

        Assert.True(foe.IsVillain);
        Assert.Equal(2, foe.Flaws.Count);
        Assert.False(hero.IsVillain);
        Assert.Single(hero.Flaws);
    }

    [Fact]
    public void APowerThatIsNotInTheRulesIsDroppedAndSaidSo()
    {
        var design = Designer.Design(Mindbender("standard") with { Powers = ["Cloud Minds", "Pyrokinetic Yodel"] });

        Assert.Contains(design.Dropped, d => d.StartsWith("Pyrokinetic Yodel", StringComparison.Ordinal));
        Assert.Contains(design.Sheet.SelectedPowers, p => p.PowerId == "cloud_minds");
    }

    [Fact]
    public void ATierThatDoesNotExistIsRefusedRatherThanGuessed()
    {
        Assert.Throws<ArgumentException>(() => Designer.Design(Mindbender("cosmic")));
    }

    // ── The headless command ──────────────────────────────────────────────

    private (int Exit, JsonNode Report) Npc(string request, params string[] extra)
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        var build = new BuildCommand(_f.Rules, _f.Costs, _f.Derived, _f.Validator);
        var exit = new CommandLine(
                build,
                new PushCommand(build, _f.Costs, new HeadlessPushTests.NoDatabase()),
                () => { },
                () => false,
                new NpcCommand(_f.Rules, _f.Costs, _f.Derived, _f.Validator))
            .Run(["npc", "--from", "-", .. extra], RulesFixture.RepoRoot, stdout, stderr, new StringReader(request));

        return (exit, JsonNode.Parse(stdout.ToString())!);
    }

    [Fact]
    public void TheCommandReportsTheEnginesFiguresAndTheSheet()
    {
        var (exit, report) = Npc("""{"name": "Test Foe", "kind": "foe", "tier": "high_level", "powers": ["blast"]}""");

        Assert.Equal(NpcCommand.Ok, exit);
        Assert.True(report["ok"]!.GetValue<bool>());
        Assert.Equal(150, report["hero_points"]!["spent"]!.GetValue<int>());
        Assert.Equal(0, report["hero_points"]!["remaining"]!.GetValue<int>());

        // The sheet in the report is one build would take: read it back strictly and cost it.
        var sheet = CharacterSheetJson.Read(report["character"]!.ToJsonString(), strict: true)!;
        Assert.Equal(150, _f.Costs.TotalCost(sheet));
    }

    [Fact]
    public void AnUnknownTierIsExitTwoWithAReport()
    {
        var (exit, report) = Npc("""{"kind": "foe", "tier": "cosmic"}""");

        Assert.Equal(NpcCommand.InputUnusable, exit);
        Assert.Equal("REQUEST_REFUSED", report["issues"]![0]!["code"]!.GetValue<string>());
    }

    [Fact]
    public void AnUnknownFieldInTheRequestIsRefusedNotIgnored()
    {
        var (exit, report) = Npc("""{"kind": "foe", "tier": "standard", "powerz": ["blast"]}""");

        Assert.Equal(NpcCommand.InputUnusable, exit);
        Assert.Equal("REQUEST_UNREADABLE", report["issues"]![0]!["code"]!.GetValue<string>());
    }
}
