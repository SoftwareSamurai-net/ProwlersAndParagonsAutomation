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

    // ── Stat blocks: Chapter 8's Extras and the Super Mook rule ─────────────

    [Theory]
    [InlineData("civilian", 4, 2)]
    [InlineData("cop", 6, 3)]
    [InlineData("detective", 8, 3)]
    [InlineData("commando", 7, 4)]
    [InlineData("crime_lord", 7, 3)]
    [InlineData("mook", 5, 4)]
    public void EveryExtraReportsTheBooksPrintedEdgeAndHealth(string id, int edge, int health)
    {
        var block = Designer.DesignStatBlock(new NpcRequest { Kind = "extra", Extra = id });

        Assert.Equal(NpcDesigner.ExtraKind, block.Kind);
        Assert.Equal(edge, block.Edge);
        Assert.Equal(health, block.Health);
        Assert.Empty(block.Specialties);
    }

    [Fact]
    public void AnExtraIsFoundByNameAsWellAsById()
    {
        var byId = Designer.DesignStatBlock(new NpcRequest { Kind = "extra", Extra = "crime_lord" });
        var byName = Designer.DesignStatBlock(new NpcRequest { Kind = "extra", Extra = "Crime Lord" });

        Assert.Equal(byId.Edge, byName.Edge);
        Assert.Equal("Enemy (honest cops)", byName.Flaws);
    }

    [Fact]
    public void AnExtraFallsBackToNameWhenExtraIsUnset()
    {
        var block = Designer.DesignStatBlock(new NpcRequest { Kind = "extra", Name = "Cop" });

        Assert.Equal(6, block.Edge);
    }

    [Fact]
    public void AnUnknownExtraIsRefusedRatherThanGuessed()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            Designer.DesignStatBlock(new NpcRequest { Kind = "extra", Extra = "wizard" }));

        Assert.Contains("wizard", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCopsGearSplitsIntoItsPrintedPieces()
    {
        var block = Designer.DesignStatBlock(new NpcRequest { Kind = "extra", Extra = "cop" });

        Assert.Equal(
            ["Pistol 5d Ranged", "Baton 4d (s) Melee", "Pepper Spray Stun 6d (Close, Charges 3)", "handcuffs, radio"],
            block.Gear);
    }

    /// <summary>
    /// Nothing in <see cref="NpcDesigner.DesignStatBlock"/> prices or validates an Extra -- the
    /// positive control that a stat block is not a build: a tier that does not exist is still
    /// refused for "foe"/"hero" and has no bearing here at all.
    /// </summary>
    [Fact]
    public void AnExtraSpendsNoHeroPointsAndIsNeverValidated()
    {
        var block = Designer.DesignStatBlock(new NpcRequest { Kind = "extra", Extra = "mook", Tier = "cosmic" });

        Assert.Equal(5, block.Edge);
    }

    [Fact]
    public void ASuperMookUsesTheThreatRankForEveryAbilityByDefault()
    {
        var block = Designer.DesignStatBlock(new NpcRequest { Kind = "mook", Threat = 6 });

        Assert.Equal(6, block.Abilities.Agility);
        Assert.Equal(6, block.Abilities.Perception);
        Assert.Equal(6, block.Abilities.Intellect);
        Assert.Equal(6, block.Abilities.Toughness);
        Assert.Equal(6, block.Abilities.Might);
        Assert.Equal(6, block.Abilities.Willpower);

        // The engine's ordinary formulas, read off those six Abilities -- see the doc comment
        // on DesignStatBlock for why this is 12 and not the book's own worked-example 9.
        Assert.Equal(12, block.Edge);
        Assert.Equal(6, block.Health);
    }

    [Fact]
    public void ASuperMooksWeakTraitsHalveRoundedUp()
    {
        var block = Designer.DesignStatBlock(
            new NpcRequest { Kind = "mook", Threat = 5, WeakTraits = ["intellect", "willpower"] });

        Assert.Equal(5, block.Abilities.Agility);
        Assert.Equal(3, block.Abilities.Intellect);   // ceil(5/2) = 3, halves round up
        Assert.Equal(3, block.Abilities.Willpower);
    }

    /// <summary>
    /// Ch.8 p.111's own worked example: Jennifer's 6d-Threat fire villain, with Perception as a
    /// weak Edge Ability at half rank, comes out to "9 Edge (splitting the difference between the
    /// Abilities used to calculate Edge) and 6 Health" and "one specific 10d Trait rank for his
    /// fire powers" -- the book's own ordinary formula, not a different one. See the doc comment
    /// on DesignStatBlock.
    /// </summary>
    [Fact]
    public void ASuperMookReproducesTheBooksP111FireVillainExample()
    {
        var block = Designer.DesignStatBlock(new NpcRequest
        {
            Kind = "mook",
            Threat = 6,
            WeakTraits = ["perception"],
            Powers = ["blast"],
            SpecialtyRank = 10
        });

        Assert.Equal(9, block.Edge);
        Assert.Equal(6, block.Health);
        Assert.Equal(10, block.Specialties["blast"]);
    }

    [Fact]
    public void ASuperMooksSpecialtyIsEachRequestedPowerAtTheThreatRank()
    {
        var block = Designer.DesignStatBlock(
            new NpcRequest { Kind = "mook", Threat = 6, Powers = ["blast", "flight"] });

        Assert.Equal(6, block.Specialties["blast"]);
        Assert.Equal(6, block.Specialties["flight"]);
    }

    [Fact]
    public void ASuperMooksSpecialtyRankOverridesTheThreatRank()
    {
        var block = Designer.DesignStatBlock(
            new NpcRequest { Kind = "mook", Threat = 6, Powers = ["blast"], SpecialtyRank = 10 });

        Assert.Equal(10, block.Specialties["blast"]);
    }

    [Fact]
    public void ASuperMooksUnknownSpecialtyIsDroppedAndSaidSo()
    {
        var block = Designer.DesignStatBlock(
            new NpcRequest { Kind = "mook", Threat = 6, Powers = ["Pyrokinetic Yodel"] });

        Assert.Empty(block.Specialties);
        Assert.Contains(block.Dropped, d => d.StartsWith("Pyrokinetic Yodel", StringComparison.Ordinal));
    }

    [Fact]
    public void ASuperMookWithNoThreatRankIsRefused()
    {
        Assert.Throws<ArgumentException>(() => Designer.DesignStatBlock(new NpcRequest { Kind = "mook" }));
    }

    [Fact]
    public void AKindThatIsNeitherFoeHeroExtraNorMookIsRefused()
    {
        Assert.Throws<ArgumentException>(() => Designer.DesignStatBlock(new NpcRequest { Kind = "wizard" }));
    }

    [Fact]
    public void IsStatBlockKindTellsTheTwoFamiliesApart()
    {
        Assert.True(NpcDesigner.IsStatBlockKind("extra"));
        Assert.True(NpcDesigner.IsStatBlockKind("MOOK"));
        Assert.False(NpcDesigner.IsStatBlockKind("foe"));
        Assert.False(NpcDesigner.IsStatBlockKind("hero"));
        Assert.False(NpcDesigner.IsStatBlockKind(null));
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

    [Fact]
    public void TheCommandReportsAnExtrasStatBlockWithNoBudgetOrIssues()
    {
        var (exit, report) = Npc("""{"kind": "extra", "extra": "detective"}""");

        Assert.Equal(NpcCommand.Ok, exit);
        Assert.True(report["ok"]!.GetValue<bool>());
        Assert.Equal("extra", report["kind"]!.GetValue<string>());
        Assert.Equal(8, report["derived"]!["edge"]!.GetValue<int>());
        Assert.Equal(3, report["derived"]!["health"]!.GetValue<int>());
        Assert.Null(report["hero_points"]);
        Assert.Null(report["issues"]);
    }

    [Fact]
    public void TheCommandReportsASuperMooksStatBlock()
    {
        var (exit, report) = Npc(
            """{"kind": "mook", "threat": 6, "powers": ["blast"], "weak_traits": ["intellect"]}""");

        Assert.Equal(NpcCommand.Ok, exit);
        Assert.Equal("mook", report["kind"]!.GetValue<string>());
        Assert.Equal(3, report["abilities"]!["intellect"]!.GetValue<int>());
        Assert.Equal(6, report["specialties"]!["blast"]!.GetValue<int>());
    }

    [Fact]
    public void AStatBlockRequestWithNoThreatIsRefused()
    {
        var (exit, report) = Npc("""{"kind": "mook"}""");

        Assert.Equal(NpcCommand.InputUnusable, exit);
        Assert.Equal("REQUEST_REFUSED", report["issues"]![0]!["code"]!.GetValue<string>());
    }

    [Fact]
    public void AFoeRequestStillUsesTheBudgetedPathUnchanged()
    {
        // The positive control for "extra"/"mook" not touching the existing kinds: the same
        // request this file already proves spends the whole tier budget still does.
        var (exit, report) = Npc("""{"name": "Test Foe", "kind": "foe", "tier": "high_level", "powers": ["blast"]}""");

        Assert.Equal(NpcCommand.Ok, exit);
        Assert.Equal(150, report["hero_points"]!["spent"]!.GetValue<int>());
    }
}
