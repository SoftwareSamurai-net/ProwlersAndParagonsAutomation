using ProwlersAndParagonsAutomation.Engine;
using ProwlersAndParagonsAutomation.Play.Dice;
using ProwlersAndParagonsAutomation.Play.Encounter;
using ProwlersAndParagonsAutomation.Play.Rules;

namespace ProwlersAndParagonsAutomation.Tests;

/// <summary>
/// Three things a fight could not do before, each driven on scripted dice with the counts worked
/// out in the comments:
/// <list type="bullet">
///   <item>p.84's two purchases on the <em>defence</em> side of the roll — a Hero's Resolve, or
///   the GM's Adversity on behalf of an NPC (p.85);</item>
///   <item>Ch.2 p.33's Luck, both of its uses, on either side;</item>
///   <item>what Stun, Ensnare and Mind Control take away (Ch.2 pp.28, 35, 42), and p.76's clock
///   timed by the source's turns rather than by the page.</item>
/// </list>
/// </summary>
[Collection(SharedPlayRules.Name)]
public sealed class PlayLuckAndConditionTests
{
    private readonly PlayRulesRepository _play;

    public PlayLuckAndConditionTests(PlayFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _play = fixture.Play;
    }

    // ── Buying on the defence ────────────────────────────────────────────────

    /// <summary>
    /// The Villain's 4d of Might for 5 (6,6,4,1) against the Hero's 4d of Toughness for 1 (4,1,1,1):
    /// four net, four subdual damage. Then the Hero pays two Resolve for two dice on their defence
    /// (6,6, four more successes), and the attack misses.
    ///
    /// <para><b>The Resolve stays paid, and that is the half a recomputation could lose.</b> The
    /// outcome is decided again from the Hero as the attack found them, and that snapshot still
    /// holds the Resolve they have just spent. Watched red by leaving the pools out of the
    /// recomputation: the Hero ends on 3 Resolve, with the dice bought for nothing.</para>
    /// </summary>
    [Fact]
    public void AHeroBuysDiceOnTheirOwnDefenceAndKeepsWhatTheyPaid()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 6, 4, 1, 4, 1, 1, 1, 6, 6));
        var state = encounter.Begin([Defender(resolve: 3), Attacker()]);

        state = encounter.Step(state, VillainSwings()).State;
        Assert.Equal(6, state["hero"].CurrentHealth);   // the control: the blow landed first

        var bought = encounter.Step(state, new SpendResolve("hero", ResolveSpend.ExtraDice, Points: 2));
        state = bought.State;

        Assert.Equal(10, state["hero"].CurrentHealth);
        Assert.Equal(1, state["hero"].Resolve);

        var last = state.LastAttack!;
        Assert.Equal(6, last.DefencePool);
        Assert.Equal(5, last.DefenceSuccesses);
        Assert.Equal([4, 1, 1, 1, 6, 6], last.DefenceFaces);
        Assert.Contains(bought.Added, l =>
            l.Rule == "spend_challenge_roll_dice" && l.Text.Contains("after the defence roll", StringComparison.Ordinal));
    }

    /// <summary>
    /// The same blow, and a point of Resolve to pick the defence back up: 6,6,6,1 is six against the
    /// first roll's one, so the attack misses. Then the floor — p.85's tip — on a second fight: a
    /// reroll of 1,1,1,1 is worse than the one it replaces and the first stands.
    /// </summary>
    [Fact]
    public void AHeroRerollsTheirDefenceAndTheFloorHoldsForThemToo()
    {
        var better = new Encounter(_play, new ScriptedDice(6, 6, 4, 1, 4, 1, 1, 1, 6, 6, 6, 1));
        var state = better.Begin([Defender(resolve: 3), Attacker()]);
        state = better.Step(state, VillainSwings()).State;
        state = better.Step(state, new SpendResolve("hero", ResolveSpend.Reroll)).State;

        Assert.Equal(6, state.LastAttack!.DefenceSuccesses);
        Assert.Equal(10, state["hero"].CurrentHealth);
        Assert.Equal(2, state["hero"].Resolve);

        var worse = new Encounter(_play, new ScriptedDice(6, 6, 4, 1, 4, 1, 1, 1, 1, 1, 1, 1));
        state = worse.Begin([Defender(resolve: 3), Attacker()]);
        state = worse.Step(state, VillainSwings()).State;
        state = worse.Step(state, new SpendResolve("hero", ResolveSpend.Reroll)).State;

        Assert.Equal(1, state.LastAttack!.DefenceSuccesses);
        Assert.Equal([4, 1, 1, 1], state.LastAttack.DefenceFaces);
        Assert.Equal(6, state["hero"].CurrentHealth);
    }

    /// <summary>
    /// p.85: the GM's point does "whatever a point of Resolve could have done, on behalf of any
    /// NPC" — so it buys a die on an NPC's defence too. The Hero's 4d for 4 (6,4,4,1) against the
    /// Villain's 4d for none is four damage; the GM's die comes up 6 and two of it is taken back.
    /// </summary>
    [Fact]
    public void TheGmBuysADieOnAnNpcsDefenceOutOfAdversity()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 4, 4, 1, 1, 1, 1, 1, 6));

        var hero = Defender(resolve: 3, edge: 11);
        var state = encounter.Begin([hero, Attacker()]);
        Assert.Equal(1, state.Adversity);   // one per Hero, and there is one

        state = encounter.Step(state, new Attack("hero", "villain", "might", DamageKind.Subdual)).State;
        Assert.Equal(6, state["villain"].CurrentHealth);

        state = encounter.Step(state, new SpendAdversity(
            "villain", AdversitySpend.AnythingResolveCan, AsResolve: ResolveSpend.ExtraDice)).State;

        Assert.Equal(8, state["villain"].CurrentHealth);
        Assert.Equal(0, state.Adversity);
        Assert.Equal(2, state.LastAttack!.DefenceSuccesses);
    }

    // ── Luck ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// The Villain's 4d for 1 against the Hero's 4d for 1 misses; two Luck dice on the Villain's own
    /// roll come up 6,6 and the attack lands for four. One die of three is left.
    /// </summary>
    [Fact]
    public void LuckAddsDiceToTheSpendersOwnRoll()
    {
        var encounter = new Encounter(_play, new ScriptedDice(4, 1, 1, 1, 4, 1, 1, 1, 6, 6));
        var state = encounter.Begin([Defender(resolve: 0), Attacker().WithLuck(3)]);

        state = encounter.Step(state, VillainSwings()).State;
        Assert.Equal(10, state["hero"].CurrentHealth);

        var spent = encounter.Step(state, new SpendLuck("villain", 2));
        state = spent.State;

        Assert.Equal(6, state["hero"].CurrentHealth);
        Assert.Equal(1, state["villain"].Luck);
        Assert.Equal(6, state.LastAttack!.AttackPool);

        var line = Assert.Single(spent.Added, l => l.Rule == "luck");
        Assert.Equal(_play.GetPowerEffect("luck").SourceRef, line.SourceRef);
    }

    /// <summary>
    /// The page's other use, by the defender: three Luck dice rolled against the Villain's 5
    /// successes come up 6,6,6, six to take off — and the roll goes to nothing, no lower, so the
    /// four damage it had done is undone. The Luck stays spent through the recomputation.
    /// </summary>
    [Fact]
    public void LuckOpposesTheOtherSidesRollAndTakesItNoLowerThanNothing()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 6, 4, 1, 4, 1, 1, 1, 6, 6, 6));
        var state = encounter.Begin([Defender(resolve: 0).WithLuck(3), Attacker()]);

        state = encounter.Step(state, VillainSwings()).State;
        Assert.Equal(6, state["hero"].CurrentHealth);

        state = encounter.Step(state, new SpendLuck("hero", 3, Oppose: true)).State;

        Assert.Equal(0, state.LastAttack!.AttackSuccesses);
        Assert.Equal(10, state["hero"].CurrentHealth);
        Assert.Equal(0, state["hero"].Luck);
    }

    /// <summary>
    /// Four refusals, each with nothing rolled and nothing spent: no Luck at all, more dice than
    /// are held, fewer than one, and no roll on the table.
    /// </summary>
    [Fact]
    public void LuckIsRefusedWhenThereIsNoneToSpendOrNothingToSpendItOn()
    {
        var dice = new ScriptedDice(4, 1, 1, 1, 4, 1, 1, 1);
        var encounter = new Encounter(_play, dice);
        var state = encounter.Begin([Defender(resolve: 0).WithLuck(2), Attacker()]);

        var early = encounter.Step(state, new SpendLuck("hero", 1));
        Assert.Contains(early.Added, l => l.Rule == "luck" && l.Text.Contains("no roll on the table", StringComparison.Ordinal));
        Assert.Equal(2, early.State["hero"].Luck);

        state = encounter.Step(state, VillainSwings()).State;

        foreach (var (who, count, says) in new[]
                 {
                     ("villain", 1, "has no Luck dice"),
                     ("hero", 3, "has 2 Luck dice and asked to spend 3"),
                     ("hero", 0, "fewer than one")
                 })
        {
            var refused = encounter.Step(state, new SpendLuck(who, count));
            Assert.Contains(refused.Added, l => l.Rule == "luck" && l.Text.Contains(says, StringComparison.Ordinal));
            Assert.Equal(state["hero"].Luck, refused.State["hero"].Luck);
        }

        Assert.Equal(0, dice.Remaining);
    }

    /// <summary>
    /// p.33's pool is the Power's rank, through the character engine — and a sheet without the
    /// Power has none. The same read fills the two sets a considered policy chooses from: the
    /// Mental Powers (Ch.2's own category) and the Powers bought with Area/Burst.
    /// </summary>
    [Fact]
    public void TheFactoryReadsTheLuckPoolAndThePowerKindsOffTheSheet()
    {
        var rules = new RulesFixture();
        var sheet = rules.LegalSheet();

        sheet.Name = "Lucky";
        sheet.SelectedPowers.Add(new SelectedPower("luck", 5));
        sheet.SelectedPowers.Add(new SelectedPower("mind_control", 4));
        sheet.SelectedPowers.Add(new SelectedPower("blast", 6, [new SelectedProCon("area_burst", "area")], []));
        sheet.SelectedPowers.Add(new SelectedPower("stun", 4));

        var lucky = CombatantFactory.From(sheet, rules.Rules, rules.Derived, _play, CombatantKind.Villain);

        var rank = rules.Derived.GetEffectiveRank(sheet.SelectedPowers[^4], sheet);
        Assert.True(rank > 0);
        Assert.Equal(rank, lucky.Luck);
        Assert.Equal(["mind_control"], lucky.MentalPowers.Order(StringComparer.Ordinal));
        Assert.Equal(["blast"], lucky.AreaPowers.Order(StringComparer.Ordinal));

        var plain = rules.LegalSheet();
        plain.Name = "Plain";
        Assert.Equal(0, CombatantFactory.From(plain, rules.Rules, rules.Derived, _play, CombatantKind.Villain).Luck);
    }

    // ── What an effect takes away ────────────────────────────────────────────

    /// <summary>
    /// The Hero's 4d of Stun for 5 (6,6,4,1) against the Villain's Agility 6d for none: five net is
    /// three pages of Stun on a Villain with 10 Health. On their turn the Villain may not attack or
    /// move, may try to break free (2d of Toughness, 1,1: nothing off), and on the Hero's next turn
    /// has no active defence — the Hero's 4d meets 1d of halved Toughness, not 6d of Agility.
    /// </summary>
    [Fact]
    public void AStunnedCharacterCanOnlyTryToBreakFreeAndCannotDodge()
    {
        var encounter = new Encounter(_play, new ScriptedDice(
            6, 6, 4, 1, 1, 1, 1, 1, 1, 1,   // the Stun, and the Agility that fails to meet it
            1, 1,                           // the Villain's try at breaking free
            4, 1, 1, 1, 1));                // the Hero's next blow, and 1d of halved Toughness

        var hero = Combatant.Hero("hero", "the Hero", edge: 11, health: 10, resolve: 0,
            new Dictionary<string, int>(StringComparer.Ordinal) { ["stun"] = 4, ["might"] = 4 },
            ["toughness"]);

        var state = encounter.Begin([hero, Dodger()]);

        state = encounter.Step(state, new Attack(
            "hero", "villain", "stun", DamageKind.Lethal, AttackType.PhysicalPower, Effect: "Stun")).State;

        Assert.Equal(3, Assert.Single(state.Effects).RemainingPages);
        state = encounter.Step(state, new EndTurn("hero")).State;

        var swing = encounter.Step(state, new Attack("villain", "hero", "might", DamageKind.Subdual));
        Assert.Contains(swing.Added, l => l.Rule == "stun" && l.Text.Contains("takes them out of the action", StringComparison.Ordinal));
        Assert.Same(state.Combatants, swing.State.Combatants);

        var walk = encounter.Step(state, new Move("villain", "hero", Closer: false));
        Assert.Contains(walk.Added, l => l.Rule == "stun");

        var held = encounter.Step(state, new Hold("villain"));
        Assert.Contains(held.Added, l => l.Rule == "stun");

        state = encounter.Step(state, new BreakFree("villain", "toughness", 4)).State;
        Assert.Equal(3, Assert.Single(state.Effects).RemainingPages);

        state = encounter.Step(state, new EndTurn("villain")).State;
        state = encounter.Step(state, new EndPage("")).State;

        var blow = encounter.Step(state, new Attack("hero", "villain", "might", DamageKind.Lethal));
        Assert.Contains(blow.Added, l => l.Rule == "stun" && l.Text.Contains("active defence", StringComparison.Ordinal));
        Assert.Contains(blow.Added, l => l.Text.Contains("defends with toughness 1d", StringComparison.Ordinal));
    }

    /// <summary>
    /// Ensnare takes physical actions only: the Villain's fist and their move are refused, and a
    /// Mental Power attack and holding an action are not. Five net is three pages again.
    /// </summary>
    [Fact]
    public void AnEnsnaredCharacterKeepsTheirMindButNotTheirBody()
    {
        var encounter = new Encounter(_play, new ScriptedDice(
            6, 6, 4, 1, 1, 1, 1, 1, 1, 1,   // the Ensnare, and the Agility that fails to meet it
            1, 1, 1,                        // the Villain's 3d of Telepathy
            1, 1));                         // and the Hero's 2d of Willpower

        var hero = Combatant.Hero("hero", "the Hero", edge: 11, health: 10, resolve: 0,
            new Dictionary<string, int>(StringComparer.Ordinal) { ["ensnare"] = 4, ["willpower"] = 2 },
            ["willpower"]);

        var state = encounter.Begin([hero, Dodger()]);

        state = encounter.Step(state, new Attack(
            "hero", "villain", "ensnare", DamageKind.Lethal, AttackType.PhysicalPower, Effect: "Ensnare")).State;
        state = encounter.Step(state, new EndTurn("hero")).State;

        var fist = encounter.Step(state, new Attack("villain", "hero", "might", DamageKind.Subdual));
        Assert.Contains(fist.Added, l => l.Rule == "ensnare" && l.Text.Contains("physical actions", StringComparison.Ordinal));

        var walk = encounter.Step(state, new Move("villain", "hero", Closer: false));
        Assert.Contains(walk.Added, l => l.Rule == "ensnare");

        var held = encounter.Step(state, new Hold("villain"));
        Assert.DoesNotContain(held.Added, l => l.Rule == "ensnare");

        var mind = encounter.Step(state, new Attack(
            "villain", "hero", "telepathy", DamageKind.Psychic, AttackType.MentalPower));
        Assert.DoesNotContain(mind.Added, l => l.Rule == "ensnare");
        Assert.NotNull(mind.State.LastAttack);
    }

    /// <summary>
    /// Mind Control takes every action of the target's own — nothing here chooses for the
    /// controller — and, unlike Stun and Ensnare, leaves their active defence alone: the Hero's next
    /// blow meets 6d of Agility.
    /// </summary>
    [Fact]
    public void AMindControlledCharacterTakesNoActionOfTheirOwnButStillDodges()
    {
        var encounter = new Encounter(_play, new ScriptedDice(
            6, 6, 4, 1, 1, 1,               // the Mind Control, and 2d of Willpower
            4, 1, 1, 1, 1, 1, 1, 1, 1, 1)); // the Hero's blow, and 6d of Agility

        var hero = Combatant.Hero("hero", "the Hero", edge: 11, health: 10, resolve: 0,
            new Dictionary<string, int>(StringComparer.Ordinal) { ["mind_control"] = 4, ["might"] = 4 },
            ["toughness"]);

        var state = encounter.Begin([hero, Dodger()]);

        state = encounter.Step(state, new Attack(
            "hero", "villain", "mind_control", DamageKind.Psychic, AttackType.MentalPower,
            Effect: "Mind Control")).State;
        state = encounter.Step(state, new EndTurn("hero")).State;

        var held = encounter.Step(state, new Hold("villain"));
        Assert.Contains(held.Added, l => l.Rule == "mind_control" && l.Text.Contains("do what you wish", StringComparison.Ordinal));

        state = encounter.Step(state, new EndTurn("villain")).State;
        state = encounter.Step(state, new EndPage("")).State;

        var blow = encounter.Step(state, new Attack("hero", "villain", "might", DamageKind.Lethal));
        Assert.DoesNotContain(blow.Added, l => l.Rule == "mind_control");
        Assert.Contains(blow.Added, l => l.Text.Contains("defends with agility 6d", StringComparison.Ordinal));
    }

    /// <summary>
    /// <b>p.76's clock runs on the source's turns, and the order of the two characters is what
    /// that decides.</b> The Villain acts first; the Hero, second, stuns them for one page (4d for
    /// 1 against 1d of halved Toughness for none). The page the Stun went on is not counted — the
    /// worked example's Parthian is free "after Heartbreaker's next turn to act" — so it runs to
    /// the end of the Hero's <em>next</em> turn, and the Villain, who acts before that, loses their
    /// turn on page two.
    ///
    /// <para>Watched red by ticking the clock at the page's end instead, which is what this engine
    /// used to do: the one-page Stun ran out as page one closed, and a Villain faster than the Hero
    /// who stunned them never lost a turn to it at all.</para>
    /// </summary>
    [Fact]
    public void AnEffectRunsOutAtTheEndOfItsSourcesTurnAndNotAtTheEndOfThePage()
    {
        var encounter = new Encounter(_play, new ScriptedDice(4, 1, 1, 1, 1));

        var hero = Combatant.Hero("hero", "the Hero", edge: 7, health: 10, resolve: 0,
            new Dictionary<string, int>(StringComparer.Ordinal) { ["stun"] = 4 },
            ["toughness"]);

        var villain = Combatant.Villain("villain", "the Villain", edge: 9, health: 10,
            new Dictionary<string, int>(StringComparer.Ordinal) { ["might"] = 4, ["toughness"] = 2 },
            ["toughness"]);

        var state = encounter.Begin([hero, villain]);
        Assert.Equal("villain", state.Current!.Id);

        state = encounter.Step(state, new EndTurn("villain")).State;
        state = encounter.Step(state, new Attack(
            "hero", "villain", "stun", DamageKind.Lethal, AttackType.PhysicalPower, Effect: "Stun")).State;
        Assert.Equal(1, Assert.Single(state.Effects).RemainingPages);

        state = encounter.Step(state, new EndTurn("hero")).State;
        state = encounter.Step(state, new EndPage("")).State;

        Assert.Single(state.Effects);
        Assert.Equal("villain", state.Current!.Id);

        var refused = encounter.Step(state, new Attack("villain", "hero", "might", DamageKind.Subdual));
        Assert.Contains(refused.Added, l => l.Rule == "stun");

        state = encounter.Step(state, new EndTurn("villain")).State;
        Assert.Single(state.Effects);

        var ends = encounter.Step(state, new EndTurn("hero"));
        Assert.Empty(ends.State.Effects);
        Assert.Contains(ends.Added, l =>
            l.Rule == "special_effects" && l.Text.Contains("runs out at the end of the Hero's turn", StringComparison.Ordinal));
    }

    // ── Fixtures ─────────────────────────────────────────────────────────────

    private static Combatant Defender(int resolve, int edge = 7) =>
        Combatant.Hero("hero", "the Hero", edge, health: 10, resolve,
            new Dictionary<string, int>(StringComparer.Ordinal) { ["might"] = 4, ["toughness"] = 4 },
            ["toughness"]);

    private static Combatant Attacker() =>
        Combatant.Villain("villain", "the Villain", edge: 9, health: 10,
            new Dictionary<string, int>(StringComparer.Ordinal) { ["might"] = 4, ["toughness"] = 4 },
            ["toughness"]);

    /// <summary>A Villain whose best defence is an active one, so losing it shows.</summary>
    private static Combatant Dodger() =>
        Combatant.Villain("villain", "the Villain", edge: 9, health: 10,
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["might"] = 4, ["toughness"] = 2, ["agility"] = 6, ["willpower"] = 2, ["telepathy"] = 3
            },
            ["agility", "toughness", "willpower"]);

    private static Attack VillainSwings() => new("villain", "hero", "might", DamageKind.Subdual);
}
