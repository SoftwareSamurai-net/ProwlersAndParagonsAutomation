using ProwlersAndParagonsAutomation.Play.Dice;
using ProwlersAndParagonsAutomation.Play.Encounter;
using ProwlersAndParagonsAutomation.Play.Rules;

namespace ProwlersAndParagonsAutomation.Tests;

/// <summary>
/// The considered style spending everywhere a purchase helps (seizing the initiative, luring,
/// recovering from a one-page effect), and the two styles that play to the GM's written theme:
/// <see cref="Thematic"/> and <see cref="Hybrid"/>. Each fixture's counts are in its comments: a 6
/// is two successes, a 4 or a 5 one.
/// </summary>
[Collection(SharedPlayRules.Name)]
public sealed class PlayThemeAndSpendingTests
{
    private readonly PlayRulesRepository _play;

    public PlayThemeAndSpendingTests(PlayFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _play = fixture.Play;
    }

    // ── Spending everywhere ──────────────────────────────────────────────────

    /// <summary>
    /// The Villain (Edge 9) acts before the Hero (Edge 7): with nothing on the table to buy on, the
    /// Hero's point goes on p.73's seizing the initiative. First in the order already, they keep it.
    /// Watched red by never seizing.
    /// </summary>
    [Fact]
    public void ConsideredSeizesTheInitiativeWhenAnEnemyActsFirst()
    {
        var encounter = new Encounter(_play, new ScriptedDice());

        var behind = encounter.Begin([Hero(edge: 7, resolve: 1), Brute()]);
        var seize = Assert.IsType<SpendResolve>(new Considered(_play).AfterRoll(behind, behind["hero"]));
        Assert.Equal(ResolveSpend.SeizeInitiative, seize.Kind);

        var ahead = encounter.Begin([Hero(edge: 11, resolve: 1), Brute()]);
        Assert.Null(new Considered(_play).AfterRoll(ahead, ahead["hero"]));
    }

    /// <summary>
    /// The Villain's 4d for 6 (6,6,4,4) against the Hero's 6d of Agility for 10 (five 6s and a 1):
    /// dodged by four, past p.79's three. The Henchman (4 Health, 1d of Toughness) is standing behind
    /// the Hero, and six successes are expected to put them down — worth far more than the turn the
    /// lure costs, so the point goes on it, and the engine takes it. Watched red by never luring.
    /// </summary>
    [Fact]
    public void ADodgedAttackIsLuredIntoTheOtherSide()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 6, 4, 4, 6, 6, 6, 6, 6, 1, 1, 1, 1, 1));
        var dodger = Combatant.Hero("hero", "the Hero", edge: 7, health: 10, resolve: 1,
            Ranks(("might", 1), ("agility", 6), ("toughness", 2)), ["agility", "toughness"]);
        var henchman = Combatant.Villain("henchman", "the Henchman", edge: 3, health: 4,
            Ranks(("might", 1), ("toughness", 1)), ["toughness"]);

        var state = encounter.Begin([dodger, Brute(), henchman]);
        state = encounter.Step(state, new Attack("villain", "hero", "might", DamageKind.Lethal)).State;
        Assert.Equal(4, state.LastAttack!.DefenceSuccesses - state.LastAttack.AttackSuccesses);

        var lure = Assert.IsType<SpendResolve>(new Considered(_play).Respond(state, state["hero"]));
        Assert.Equal(ResolveSpend.Luring, lure.Kind);
        Assert.Equal("henchman", lure.Target);

        var after = encounter.Step(state, lure).State;
        Assert.True(after["henchman"].CurrentHealth < 4);
    }

    /// <summary>
    /// A one-page Stun (the Villain's 4d for 2 against the Hero's 1d of Toughness for none) is a
    /// turn lost, and p.76's instant recovery shakes it off. The Hero's theme spends Resolve on
    /// recovery and nothing else, so the dice are not bought first. Watched red by asking for two
    /// pages, as the style once did.
    /// </summary>
    [Fact]
    public void AOnePageStunIsShakenOffWhereTheThemeKeepsResolveForRecovery()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 1, 1, 1, 1));
        var hero = Combatant.Hero("hero", "the Hero", edge: 7, health: 10, resolve: 1,
                Ranks(("might", 2), ("toughness", 1)), ["toughness"])
            .WithTheme(new Theme([], Spends(SpendPool.Points, SpendUse.Recovery)));
        var stunner = Combatant.Villain("villain", "the Villain", edge: 9, health: 10,
            Ranks(("stun", 4), ("toughness", 4)), ["toughness"],
            attackPowers: new HashSet<string>(StringComparer.Ordinal) { "stun" });

        var state = encounter.Begin([hero, stunner]);
        state = encounter.Step(state, new Attack(
            "villain", "hero", "stun", DamageKind.Lethal, AttackType.PhysicalPower, Effect: "Stun")).State;
        Assert.Equal(1, Assert.Single(state.Effects).RemainingPages);

        var recover = Assert.IsType<SpendResolve>(new Thematic(_play).Respond(state, state["hero"]));
        Assert.Equal(ResolveSpend.InstantRecovery, recover.Kind);
    }

    /// <summary>
    /// Four damage coming, and Luck in hand: the considered Hero adds it to their defence, and the
    /// same Hero whose theme spends no Luck at all lets the roll stand. Watched red by ignoring the
    /// theme's spends.
    /// </summary>
    [Fact]
    public void AThemeThatSpendsNoLuckKeepsIt()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 6, 4, 1, 4, 1, 1, 1));
        var hero = Hero(edge: 7, resolve: 0).WithLuck(4);

        var state = encounter.Begin([hero, Brute()]);
        state = encounter.Step(state, new Attack("villain", "hero", "might", DamageKind.Subdual)).State;

        Assert.IsType<SpendLuck>(new Thematic(_play).Respond(state, state["hero"]));

        var thrifty = state.With(state["hero"].WithTheme(new Theme([], Spends(SpendPool.Luck))));
        Assert.Null(new Thematic(_play).Respond(thrifty, thrifty["hero"]));
    }

    // ── Thematic ─────────────────────────────────────────────────────────────

    /// <summary>
    /// The Villain's theme: Blast (they have none), hold on page one, then an all-out swing. On page
    /// one the Blast is passed over and they hold; on page two the hold is out of its pages and the
    /// all-out swing is made, and a swing written as not all-out is made that way. Watched red by
    /// ignoring the pages and by ignoring all-out.
    /// </summary>
    [Fact]
    public void AThemeMoveIsTakenTheFirstTimeItIsLegalAndInItsPages()
    {
        var encounter = new Encounter(_play, new ScriptedDice());
        var theme = new Theme([
            new ThemeMove(ThemeAction.Attack, Trait: "blast"),
            new ThemeMove(ThemeAction.Hold, UntilPage: 1),
            new ThemeMove(ThemeAction.Attack, Trait: "might", AllOut: true)
        ]);

        var state = encounter.Begin([Hero(edge: 7, resolve: 0), Brute().WithTheme(theme)]);

        Assert.IsType<Hold>(new Thematic(_play).Choose(state, state["villain"]));
        Assert.IsNotType<Hold>(new Considered(_play).Choose(state, state["villain"]));

        var later = state with { Page = 2 };
        var swing = Assert.IsType<Attack>(new Thematic(_play).Choose(later, later["villain"]));
        Assert.Equal("might", swing.TraitId);
        Assert.True(swing.AllOut);

        // And the same swing written as not all-out is made that way, whichever the arithmetic prefers.
        var careful = later.With(later["villain"].WithTheme(
            new Theme([new ThemeMove(ThemeAction.Attack, Trait: "might", AllOut: false)])));
        Assert.False(Assert.IsType<Attack>(new Thematic(_play).Choose(careful, careful["villain"])).AllOut);
    }

    /// <summary>With no theme written, the thematic and hybrid styles are the considered style.</summary>
    [Fact]
    public void WithNoThemeTheThemedStylesAreConsidered()
    {
        for (var seed = 1; seed <= 5; seed++)
        {
            var runs = new[] { PlayStyle.Considered, PlayStyle.Thematic, PlayStyle.Hybrid }
                .Select(style =>
                {
                    var encounter = new Encounter(_play, new SeededDice(seed));
                    var start = encounter.Begin([Hero(edge: 7, resolve: 2).WithLuck(3), Brute()]);
                    var end = encounter.RunToEnd(start, StylePolicy.For(style, Targeting.Weakest, _play), 20);
                    // Every line but the one naming the policy.
                    return string.Join("\n", end.Ledger.Lines
                        .Where(l => !l.Text.Contains("under the policy", StringComparison.Ordinal))
                        .Select(l => l.Text));
                })
                .ToList();

            Assert.Equal(runs[0], runs[1]);
            Assert.Equal(runs[0], runs[2]);
        }
    }

    // ── Hybrid ───────────────────────────────────────────────────────────────

    /// <summary>
    /// The Villain's theme is to hold. Ahead — the Hero on 3 of 10 — they hold; behind — on 3 of 10
    /// themselves — they swing as considered would. The Hero's own theme, to hold, is followed
    /// either way. Watched red by switching both sides and by never switching.
    /// </summary>
    [Fact]
    public void TheGmSidePlaysToThemeWhileAheadAndToTheArithmeticWhileBehind()
    {
        var encounter = new Encounter(_play, new ScriptedDice());
        var hold = new Theme([new ThemeMove(ThemeAction.Hold)]);

        var start = encounter.Begin([Hero(edge: 7, resolve: 0).WithTheme(hold), Brute().WithTheme(hold)]);

        var ahead = start.With(start["hero"].WithHealth(3));
        Assert.True(Hybrid.GmSideAhead(ahead));
        Assert.IsType<Hold>(new Hybrid(_play).Choose(ahead, ahead["villain"]));

        var behind = start.With(start["villain"].WithHealth(3));
        Assert.False(Hybrid.GmSideAhead(behind));
        Assert.IsType<Attack>(new Hybrid(_play).Choose(behind, behind["villain"]));
        Assert.IsType<Hold>(new Hybrid(_play).Choose(behind, behind["hero"]));
    }

    /// <summary>
    /// A Villain on full Health under eight pages of Stun is as good as down (p.76): their standing
    /// is none, so the GM's side is behind. Watched red by counting Health alone.
    /// </summary>
    [Fact]
    public void StandingCountsAnEffectThatWouldDefeat()
    {
        var encounter = new Encounter(_play, new ScriptedDice());
        var start = encounter.Begin([Hero(edge: 7, resolve: 0).WithHealth(6), Brute()]);

        Assert.True(Hybrid.GmSideAhead(start));

        var stunned = start with { Effects = [new SpecialEffect("villain", "hero", "Stun", 10)] };
        Assert.Equal(0, Hybrid.Standing(stunned, [stunned["villain"]]));
        Assert.False(Hybrid.GmSideAhead(stunned));
    }

    // ── Fixtures ─────────────────────────────────────────────────────────────

    private static Dictionary<string, int> Ranks(params (string Trait, int Rank)[] ranks) =>
        ranks.ToDictionary(r => r.Trait, r => r.Rank, StringComparer.Ordinal);

    private static Dictionary<SpendPool, IReadOnlySet<SpendUse>> Spends(SpendPool pool, params SpendUse[] uses) =>
        new() { [pool] = new HashSet<SpendUse>(uses) };

    private static Combatant Hero(int edge, int resolve) =>
        Combatant.Hero("hero", "the Hero", edge, health: 10, resolve,
            Ranks(("might", 4), ("toughness", 4)), ["toughness"]);

    /// <summary>A Villain who hits hard and has no active defence to speak of.</summary>
    private static Combatant Brute() =>
        Combatant.Villain("villain", "the Villain", edge: 9, health: 10,
            Ranks(("might", 4), ("toughness", 4)), ["toughness"]);
}
