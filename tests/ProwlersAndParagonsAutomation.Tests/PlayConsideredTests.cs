using ProwlersAndParagonsAutomation.Play.Dice;
using ProwlersAndParagonsAutomation.Play.Encounter;
using ProwlersAndParagonsAutomation.Play.Rules;

namespace ProwlersAndParagonsAutomation.Tests;

/// <summary>
/// The three pieces a style that weighs its options needs, and the style itself:
/// <list type="bullet">
///   <item><see cref="Encounter.Preview"/> — the pools an attack would meet, from the engine,
///   without touching the fight;</item>
///   <item>the run loop asking <em>both</em> sides of the roll what they do about it
///   (<see cref="IPolicy.Respond"/>);</item>
///   <item><see cref="Considered"/>: special effects declared as effects, what is left when an
///   effect takes the body, all-out priced by the counterattack, and the pools spent where they
///   change the outcome — and only there.</item>
/// </list>
/// Each fixture's counts are worked out in its comments: a 6 is two successes, a 4 or a 5 one.
/// </summary>
[Collection(SharedPlayRules.Name)]
public sealed class PlayConsideredTests
{
    private readonly PlayRulesRepository _play;

    public PlayConsideredTests(PlayFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _play = fixture.Play;
    }

    // ── Preview ──────────────────────────────────────────────────────────────

    /// <summary>
    /// The Hero's 4d of Might against a Villain whose best defence is 6d of Agility, and the same
    /// swing all-out for 6d. The real attack afterwards still gets the first dice of the script —
    /// so the preview threw none of them.
    /// </summary>
    [Fact]
    public void APreviewReadsBothPoolsFromTheEngineAndThrowsNoneOfTheFightsDice()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 6, 4, 1, 1, 1, 1, 1, 1, 1));
        var state = encounter.Begin([Swinger(), Dodger()]);

        var swing = new Attack("hero", "villain", "might", DamageKind.Subdual);
        var preview = encounter.Preview(state, swing)!;

        Assert.Equal(4, preview.AttackPool);
        Assert.Equal("agility", preview.DefenceTrait);
        Assert.Equal(6, preview.DefencePool);
        Assert.True(preview.DefenceIsActive);
        Assert.Null(state.LastAttack);

        Assert.Equal(6, encounter.Preview(state, swing with { AllOut = true })!.AttackPool);

        var real = encounter.Step(state, swing).State.LastAttack!;
        Assert.Equal(5, real.AttackSuccesses);
    }

    /// <summary>
    /// An attack the engine would refuse has no preview. The Hero stuns the Villain (5 net, three
    /// pages), and the Villain's swing back is then nothing to preview — though the stun is still
    /// the last attack on the table. Watched red by reading that stale attack as the preview.
    /// </summary>
    [Fact]
    public void AnAttackTheEngineWouldRefuseHasNoPreview()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 6, 4, 1, 1, 1, 1, 1, 1, 1));
        var state = encounter.Begin([Stunner(), Dodger()]);

        state = encounter.Step(state, StunTheVillain()).State;
        Assert.NotNull(state.LastAttack);

        Assert.Null(encounter.Preview(state, new Attack("villain", "hero", "might", DamageKind.Subdual)));
        Assert.Null(encounter.Preview(state, new Attack("nobody", "hero", "might", DamageKind.Subdual)));
    }

    // ── The run loop asks the defence ────────────────────────────────────────

    /// <summary>
    /// The Villain's 4d for 5 (6,6,4,1) against the Hero's 4d of Toughness for 1 would be four
    /// damage; asked, the Hero buys two dice on their defence (6,6) and the blow misses. Watched
    /// red by asking the attacker both times.
    /// </summary>
    [Fact]
    public void TheRunLoopAsksTheTargetWhatTheyDoAboutTheRoll()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 6, 4, 1, 4, 1, 1, 1, 6, 6));
        var hero = Swinger(resolve: 3, edge: 7).WithHealth(10);

        var run = encounter.RunToEnd(encounter.Begin([hero, Brute()]), new BuysOnDefence(), maxPages: 1);

        Assert.Equal(10, run["hero"].CurrentHealth);
        Assert.Equal(1, run["hero"].Resolve);
        Assert.Contains(run.Ledger.Lines, l => l.Text.Contains("after the defence roll", StringComparison.Ordinal));
    }

    /// <summary>The four styles that came before answer nothing, so their runs are as they were.</summary>
    [Theory]
    [InlineData(PlayStyle.ManoAMano)]
    [InlineData(PlayStyle.Standard)]
    [InlineData(PlayStyle.MinMax)]
    [InlineData(PlayStyle.Reckless)]
    public void TheEarlierStylesLetEveryRollStand(PlayStyle style)
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 6, 4, 1, 4, 1, 1, 1));
        var state = encounter.Begin([Swinger(resolve: 3, edge: 7).WithLuck(5), Brute()]);
        state = encounter.Step(state, new Attack("villain", "hero", "might", DamageKind.Subdual)).State;

        var policy = StylePolicy.For(style, Targeting.Weakest, _play);

        Assert.Null(policy.Respond(state, state["hero"]));
        Assert.Null(policy.Respond(state, state["villain"]));
    }

    // ── Choosing ─────────────────────────────────────────────────────────────

    /// <summary>
    /// A Hero with 8d of Stun and 2d of Might against a Villain who hits hard and dodges badly:
    /// the Stun is declared as the effect it is (p.76), on the Physical Power row. Watched red by
    /// listing the Power without its effect.
    /// </summary>
    [Fact]
    public void AStunIsDeclaredAsTheEffectItIs()
    {
        var encounter = new Encounter(_play, new SeededDice(1));
        var hero = Combatant.Hero("hero", "the Hero", edge: 11, health: 10, resolve: 0,
            Ranks(("stun", 8), ("might", 2), ("toughness", 3)), ["toughness"],
            attackPowers: new HashSet<string>(StringComparer.Ordinal) { "stun" });

        var state = encounter.Begin([hero, Brute()]);
        var choice = Assert.IsType<Attack>(new Considered(_play).Choose(state, state["hero"]));

        Assert.Equal("stun", choice.TraitId);
        Assert.Equal("Stun", choice.Effect);
        Assert.Equal(AttackType.PhysicalPower, choice.Type);
    }

    /// <summary>
    /// Ensnared (5 net, three pages), a Villain with Mind Control still has their mind, and uses it
    /// — a Mental Power on its own row, declared as its effect. One without tries to break free with
    /// the first defence Ensnare's page names, Might, against the rank of the Hero's Ensnare.
    /// </summary>
    [Fact]
    public void UnderAnEnsnareWhatIsLeftIsTheMindAndThenBreakingFree()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 6, 4, 1, 1, 1, 1, 1, 1, 1));
        var hero = Combatant.Hero("hero", "the Hero", edge: 11, health: 10, resolve: 0,
            Ranks(("ensnare", 4), ("willpower", 2)), ["willpower"]);

        var mind = Dodger().WithPowerKinds(
            new HashSet<string>(StringComparer.Ordinal) { "mind_control" },
            new HashSet<string>(StringComparer.Ordinal));

        var state = encounter.Begin([hero, mind]);
        state = encounter.Step(state, new Attack(
            "hero", "villain", "ensnare", DamageKind.Lethal, AttackType.PhysicalPower, Effect: "Ensnare")).State;

        var considered = new Considered(_play);

        var thought = Assert.IsType<Attack>(considered.Choose(state, state["villain"]));
        Assert.Equal(AttackType.MentalPower, thought.Type);
        Assert.Equal("Mind Control", thought.Effect);

        var bare = state.With(state["villain"].WithPowerKinds(
            new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal)));

        var escape = Assert.IsType<BreakFree>(considered.Choose(bare, bare["villain"]));
        Assert.Equal("might", escape.TraitId);
        Assert.Equal(4, escape.Threshold);
    }

    /// <summary>
    /// Going all-out is +2d for nothing against an enemy who cannot hit back, and is taken; against
    /// one who would put the Hero down through halved defences, it is not. Watched red by leaving
    /// the counterattack's price out.
    /// </summary>
    [Fact]
    public void GoingAllOutIsTakenOnlyWhereTheCounterattackDoesNotPriceItOut()
    {
        var encounter = new Encounter(_play, new SeededDice(1));
        var considered = new Considered(_play);

        var hero = Combatant.Hero("hero", "the Hero", edge: 11, health: 4, resolve: 0,
            Ranks(("might", 4), ("toughness", 6)), ["toughness"]);

        var harmless = Combatant.Villain("villain", "the Villain", edge: 9, health: 10,
            Ranks(("toughness", 4)), ["toughness"]);

        var safe = encounter.Begin([hero, harmless]);
        Assert.True(Assert.IsType<Attack>(considered.Choose(safe, safe["hero"])).AllOut);

        var danger = encounter.Begin([hero, Brute(might: 8)]);
        Assert.False(Assert.IsType<Attack>(considered.Choose(danger, danger["hero"])).AllOut);
    }

    /// <summary>
    /// An enemy whose one attack is a Stun of 10 is not harmless: halved, the Hero's Toughness of
    /// 6 lets far more of it through, and that is priced against going all-out just as a fist
    /// would be. Watched red by counting only damaging attacks as a threat, which read this enemy
    /// as one who cannot hit back.
    /// </summary>
    [Fact]
    public void AStunIsAThreatWhenGoingAllOutIsPriced()
    {
        var encounter = new Encounter(_play, new SeededDice(1));
        var considered = new Considered(_play);

        var hero = Combatant.Hero("hero", "the Hero", edge: 11, health: 4, resolve: 0,
            Ranks(("might", 4), ("toughness", 6)), ["toughness"]);

        var stunner = Combatant.Villain("villain", "the Villain", edge: 9, health: 10,
            Ranks(("stun", 10), ("toughness", 4)), ["toughness"],
            attackPowers: new HashSet<string>(StringComparer.Ordinal) { "stun" });

        var state = encounter.Begin([hero, stunner]);
        Assert.False(Assert.IsType<Attack>(considered.Choose(state, state["hero"])).AllOut);
    }

    // ── Spending ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Four damage coming (6,6,4,1 against 4,1,1,1): the Hero has Luck, and each die of it is
    /// worth more on the defence than it costs — so they add it to their own roll. Watched red by
    /// scoring the defender's gain the attacker's way round.
    /// </summary>
    [Fact]
    public void ADefenderSpendsLuckWhereItCutsTheDamage()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 6, 4, 1, 4, 1, 1, 1));
        var state = encounter.Begin([Swinger(resolve: 0, edge: 7).WithLuck(4), Brute()]);
        state = encounter.Step(state, new Attack("villain", "hero", "might", DamageKind.Subdual)).State;

        var luck = Assert.IsType<SpendLuck>(new Considered(_play).Respond(state, state["hero"]));

        Assert.Equal("hero", luck.Actor);
        Assert.False(luck.Oppose);
        Assert.InRange(luck.Dice, 1, 4);
    }

    /// <summary>
    /// A miss by ten (1,1,1,1 against twelve successes of Toughness) cannot be turned by the two
    /// Luck dice the Villain holds, so not one is thrown after it.
    /// </summary>
    [Fact]
    public void NothingIsSpentWhereNothingCanChange()
    {
        var encounter = new Encounter(_play, new ScriptedDice(1, 1, 1, 1, 6, 6, 6, 6, 6, 6));
        var wall = Combatant.Hero("hero", "the Hero", edge: 7, health: 10, resolve: 0,
            Ranks(("toughness", 6)), ["toughness"]);

        var state = encounter.Begin([wall, Brute().WithLuck(2)]);
        state = encounter.Step(state, new Attack("villain", "hero", "might", DamageKind.Subdual)).State;
        Assert.Equal(-12, state.LastAttack!.AttackSuccesses - state.LastAttack.DefenceSuccesses);

        Assert.Null(new Considered(_play).Respond(state, state["villain"]));
    }

    /// <summary>
    /// Twelve damage (six 6s against four 1s) on a Hero with 4 Health: a point buys one die, which
    /// cannot save them, and a reroll of 4d cannot either — so the point goes on p.76's instant
    /// recovery. Watched red by never reaching for it.
    /// </summary>
    [Fact]
    public void ADefenderTheDiceCannotSaveBuysInstantRecovery()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 6, 6, 6, 6, 6, 1, 1, 1, 1));
        var hero = Combatant.Hero("hero", "the Hero", edge: 7, health: 4, resolve: 1,
            Ranks(("might", 4), ("toughness", 4)), ["toughness"]);

        var state = encounter.Begin([hero, Brute(might: 6)]);
        state = encounter.Step(state, new Attack("villain", "hero", "might", DamageKind.Lethal)).State;
        Assert.True(state["hero"].Defeated(0));

        var recover = Assert.IsType<SpendResolve>(new Considered(_play).Respond(state, state["hero"]));
        Assert.Equal(ResolveSpend.InstantRecovery, recover.Kind);
    }

    // ── Whole fights ─────────────────────────────────────────────────────────

    /// <summary>
    /// Twenty seeded fights between two powered sides under the considered style: every one ends,
    /// and no pool is ever spent below nothing.
    /// </summary>
    [Fact]
    public void ConsideredFightsEndWithEveryPoolWhole()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var encounter = new Encounter(_play, new SeededDice(seed));
            var hero = Combatant.Hero("hero", "the Hero", edge: 11, health: 10, resolve: 3,
                    Ranks(("stun", 6), ("blast", 5), ("might", 3), ("agility", 4), ("toughness", 3)),
                    ["agility", "toughness"],
                    attackPowers: new HashSet<string>(StringComparer.Ordinal) { "stun", "blast" })
                .WithLuck(4);

            var villain = Combatant.Villain("villain", "the Villain", edge: 10, health: 12,
                    Ranks(("ensnare", 6), ("blast", 6), ("might", 4), ("agility", 3), ("toughness", 4)),
                    ["agility", "toughness"],
                    attackPowers: new HashSet<string>(StringComparer.Ordinal) { "ensnare", "blast" })
                .WithLuck(3)
                .WithPowerKinds(
                    new HashSet<string>(StringComparer.Ordinal),
                    new HashSet<string>(StringComparer.Ordinal) { "blast" });

            var run = encounter.RunToEnd(
                encounter.Begin([hero, villain], challengeLevel: 1), new Considered(_play), maxPages: 20);

            Assert.True(run.Over);
            Assert.InRange(run["hero"].Resolve, 0, 3);
            Assert.InRange(run["hero"].Luck, 0, 4);
            Assert.InRange(run["villain"].Luck, 0, 3);
            Assert.True(run.Adversity >= 0);
        }
    }

    // ── Fixtures ─────────────────────────────────────────────────────────────

    private static Dictionary<string, int> Ranks(params (string Trait, int Rank)[] ranks) =>
        ranks.ToDictionary(r => r.Trait, r => r.Rank, StringComparer.Ordinal);

    private static Combatant Swinger(int resolve = 0, int edge = 11) =>
        Combatant.Hero("hero", "the Hero", edge, health: 10, resolve,
            Ranks(("might", 4), ("toughness", 4)), ["toughness"]);

    private static Combatant Stunner() =>
        Combatant.Hero("hero", "the Hero", edge: 11, health: 10, resolve: 0,
            Ranks(("stun", 4), ("might", 4)), ["toughness"]);

    private static Attack StunTheVillain() =>
        new("hero", "villain", "stun", DamageKind.Lethal, AttackType.PhysicalPower, Effect: "Stun");

    /// <summary>A Villain who hits hard and has no active defence to speak of.</summary>
    private static Combatant Brute(int might = 4) =>
        Combatant.Villain("villain", "the Villain", edge: 9, health: 10,
            Ranks(("might", might), ("toughness", 4)), ["toughness"]);

    /// <summary>A Villain whose best defence is an active one.</summary>
    private static Combatant Dodger() =>
        Combatant.Villain("villain", "the Villain", edge: 9, health: 10,
            Ranks(("might", 4), ("toughness", 2), ("agility", 6), ("willpower", 2), ("mind_control", 3)),
            ["agility", "toughness", "willpower"]);

    /// <summary>The Villain swings; the Hero holds, and buys two dice on any defence of theirs.</summary>
    private sealed class BuysOnDefence : IPolicy
    {
        public string Name => "buys on defence";

        public Intent Choose(EncounterState state, Combatant actor) =>
            actor.Id == "villain"
                ? new Attack("villain", "hero", "might", DamageKind.Subdual)
                : new Hold(actor.Id);

        public Intent? Respond(EncounterState state, Combatant combatant) =>
            combatant.Id == "hero" && state.LastAttack?.Target == "hero" && combatant.Resolve == 3
                ? new SpendResolve("hero", ResolveSpend.ExtraDice, Points: 2)
                : null;
    }
}
