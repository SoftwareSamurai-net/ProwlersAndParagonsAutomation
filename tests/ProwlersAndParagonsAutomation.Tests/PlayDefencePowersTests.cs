using ProwlersAndParagonsAutomation.Play.Dice;
using ProwlersAndParagonsAutomation.Play.Encounter;
using ProwlersAndParagonsAutomation.Play.Rules;

namespace ProwlersAndParagonsAutomation.Tests;

/// <summary>
/// The two Powers p.75's "Power" column makes room for: Evasion (p.28), rolled instead of Agility
/// for an active defence, and Deflection (p.26), an active defence against ranged attacks of the
/// one kind, physical or energy, it was bought for — never against an area attack. Each fixture
/// reads which trait the defender answered with off the engine's own ledger line.
/// </summary>
[Collection(SharedPlayRules.Name)]
public sealed class PlayDefencePowersTests
{
    private readonly PlayRulesRepository _play;

    public PlayDefencePowersTests(PlayFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _play = fixture.Play;
    }

    // ── Evasion ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Agility 4 and Evasion 10: a fist is answered with Evasion's 10d, and a blast's area, which
    /// halves an active defence (p.78), takes it to 5d. Watched red by leaving Evasion out of the
    /// candidates.
    /// </summary>
    [Fact]
    public void EvasionAnswersWhereAgilityWouldAndIsHalvedWhereAgilityWouldBe()
    {
        var fist = Defends(Evader(), new Attack("villain", "hero", "might", DamageKind.Subdual));
        Assert.Equal("evasion 10d", fist);

        var blast = Defends(Evader(), Blast(area: true));
        Assert.Equal("evasion 5d", blast);
    }

    // ── Deflection ───────────────────────────────────────────────────────────

    /// <summary>
    /// Deflection 10 bought for physical attacks answers a physical ranged Power at 10d, and
    /// nothing else on p.26's terms: an energy one, an area one, one the setup gave no kind, and a
    /// fist, which is not ranged, are all answered with Agility 4 — each with the ledger's reason.
    /// Bought for both, it answers the energy one too. Watched red by dropping each condition.
    /// </summary>
    [Theory]
    [InlineData("physical", false, "physical", "deflection 10d", null)]
    [InlineData("energy", false, "physical", "agility 4d", "is energy, and it deflects physical")]
    [InlineData("physical", true, "physical", "agility 2d", "never answers area attacks")]
    [InlineData(null, false, "physical", "agility 4d", "does not say which")]
    [InlineData("energy", false, "both", "deflection 10d", null)]
    [InlineData("energy", false, "none", "agility 4d", "it deflects no kind the setup gave")]
    public void DeflectionAnswersOnlyARangedAttackOfItsOwnKindAndNeverAnArea(
        string? attackKind, bool area, string deflects, string answer, string? reason)
    {
        var kinds = deflects switch
        {
            "both" => new HashSet<PhysicalOrEnergy> { PhysicalOrEnergy.Physical, PhysicalOrEnergy.Energy },
            "none" => [],
            _ => new HashSet<PhysicalOrEnergy> { PhysicalOrEnergy.Physical },
        };

        var attacker = attackKind is null
            ? Blaster()
            : Blaster().WithAttackKinds(new Dictionary<string, PhysicalOrEnergy>(StringComparer.Ordinal)
            {
                ["blast"] = Enum.Parse<PhysicalOrEnergy>(attackKind, ignoreCase: true),
            });

        var encounter = new Encounter(_play, new SeededDice(1));
        var state = encounter.Begin([Deflector().WithDeflects(kinds), attacker]);
        var result = encounter.Step(state with { TurnIndex = state.TurnOrder.ToList().IndexOf("villain") }, Blast(area));

        Assert.Equal(answer, DefenceIn(result));

        if (reason is null)
            Assert.DoesNotContain(result.Added, l => l.Rule == "deflection");
        else
            Assert.Contains(result.Added, l => l.Rule == "deflection" && l.Text.Contains(reason, StringComparison.Ordinal));
    }

    /// <summary>
    /// A fist is not a ranged attack, so Deflection keeps out of it whatever kind it was bought for.
    /// </summary>
    [Fact]
    public void DeflectionNeverAnswersAnAttackThatIsNotRanged()
    {
        var both = Deflector().WithDeflects(
            new HashSet<PhysicalOrEnergy> { PhysicalOrEnergy.Physical, PhysicalOrEnergy.Energy });

        var answer = Defends(both, new Attack("villain", "hero", "might", DamageKind.Subdual),
            Blaster().WithAttackKinds(new Dictionary<string, PhysicalOrEnergy>(StringComparer.Ordinal)
            {
                ["might"] = PhysicalOrEnergy.Physical,
            }));

        Assert.Equal("agility 4d", answer);
    }

    // ── Fixtures ─────────────────────────────────────────────────────────────

    private string Defends(Combatant defender, Attack attack, Combatant? attacker = null)
    {
        var encounter = new Encounter(_play, new SeededDice(1));
        var state = encounter.Begin([defender, attacker ?? Blaster()]);
        var result = encounter.Step(state with { TurnIndex = state.TurnOrder.ToList().IndexOf("villain") }, attack);
        return DefenceIn(result);
    }

    /// <summary>"evasion 10d" out of "… defends with evasion 10d for 3".</summary>
    private static string DefenceIn(StepResult result)
    {
        var line = Assert.Single(result.Added, l => l.Text.Contains(" defends with ", StringComparison.Ordinal));
        var after = line.Text[(line.Text.IndexOf(" defends with ", StringComparison.Ordinal) + 14)..];
        return after[..after.IndexOf(" for ", StringComparison.Ordinal)];
    }

    private static Attack Blast(bool area = false) =>
        new("villain", "hero", "blast", DamageKind.Lethal, AttackType.PhysicalPower, Area: area);

    private static Dictionary<string, int> Ranks(params (string Trait, int Rank)[] ranks) =>
        ranks.ToDictionary(r => r.Trait, r => r.Rank, StringComparer.Ordinal);

    private static Combatant Evader() =>
        Combatant.Hero("hero", "the Evader", edge: 9, health: 10, resolve: 0,
            Ranks(("agility", 4), ("evasion", 10), ("toughness", 3)), ["agility", "toughness"]);

    private static Combatant Deflector() =>
        Combatant.Hero("hero", "the Deflector", edge: 9, health: 10, resolve: 0,
            Ranks(("agility", 4), ("deflection", 10), ("toughness", 3)), ["agility", "toughness"]);

    private static Combatant Blaster() =>
        Combatant.Villain("villain", "the Blaster", edge: 12, health: 10,
            Ranks(("blast", 8), ("might", 4), ("toughness", 4)), ["toughness"],
            rangedPowers: new HashSet<string>(StringComparer.Ordinal) { "blast" },
            attackPowers: new HashSet<string>(StringComparer.Ordinal) { "blast" });
}
