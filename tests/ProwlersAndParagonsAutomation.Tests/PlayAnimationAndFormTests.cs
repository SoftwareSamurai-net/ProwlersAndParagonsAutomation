using ProwlersAndParagonsAutomation.Play.Dice;
using ProwlersAndParagonsAutomation.Play.Encounter;
using ProwlersAndParagonsAutomation.Play.Rules;

namespace ProwlersAndParagonsAutomation.Tests;

/// <summary>
/// Ch.2's two Powers that change who is in a fight: Animation (p.22), whose beings join it, and
/// Alternate Form (p.21), whose holder changes into somebody else when the fight's setup says.
/// </summary>
[Collection(SharedPlayRules.Name)]
public sealed class PlayAnimationAndFormTests
{
    private readonly PlayRulesRepository _play;

    public PlayAnimationAndFormTests(PlayFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _play = fixture.Play;
    }

    // ── Animation ────────────────────────────────────────────────────────────

    /// <summary>
    /// Animation 8, two objects at once: a die off for the second, so 7; Might at 7 and the other
    /// two at half of 7, which p.7 rounds up to 4. Health is half of Toughness and Might, 4 + 7,
    /// rounded up: 6. Edge is the Agility, 4. They act from the next page, not this one. Watched red
    /// by charging nothing for the second object.
    /// </summary>
    [Fact]
    public void AnimationBringsBeingsInAtTheRankThePageGivesThem()
    {
        var encounter = new Encounter(_play, new ScriptedDice());
        var state = encounter.Begin([Animator(rank: 8), Target()], opening: RangeBand.Distant);

        var made = encounter.Step(state, new Animate("hero", Count: 2, FullRankTrait: "might"));
        state = made.State;

        var being = state["hero~animated-1"];
        Assert.Equal(7, being.Rank("might"));
        Assert.Equal(4, being.Rank("agility"));
        Assert.Equal(4, being.Rank("toughness"));
        Assert.Equal(6, being.FullHealth);
        Assert.Equal(4, being.Edge);
        Assert.Equal("heroes", being.Side);
        Assert.Equal("hero", being.Summoner);
        Assert.Equal(0, being.Resolve);
        Assert.True(state.Combatants.ContainsKey("hero~animated-2"));

        Assert.Equal(RangeBand.Close, state.RangeBetween("hero", being.Id));
        Assert.Equal(RangeBand.Distant, state.RangeBetween("villain", being.Id));
        Assert.Contains(made.Added, l => l.Rule == "animation");

        Assert.DoesNotContain(being.Id, state.TurnOrder);
        state = encounter.Step(state, new EndTurn("hero")).State;
        state = encounter.Step(state, new EndTurn("villain")).State;
        state = encounter.Step(state, new EndPage("")).State;
        Assert.Contains(being.Id, state.TurnOrder);
    }

    /// <summary>
    /// What p.22 does not allow is refused with nothing made: no Animation, an Ability the being
    /// does not have, more objects than the rank can carry, and a second animation while the first
    /// stands.
    /// </summary>
    [Fact]
    public void AnimationRefusesWhatThePageDoesNotAllow()
    {
        var encounter = new Encounter(_play, new ScriptedDice());
        var state = encounter.Begin([Animator(rank: 2), Target()]);

        var none = encounter.Begin([Animator(rank: 0), Target()]);
        Assert.Same(none.Combatants, encounter.Step(none, new Animate("hero")).State.Combatants);
        Assert.Same(state.Combatants, encounter.Step(state, new Animate("hero", 1, "willpower")).State.Combatants);
        Assert.Same(state.Combatants, encounter.Step(state, new Animate("hero", 3)).State.Combatants);

        state = encounter.Step(state, new Animate("hero")).State;
        Assert.Same(state.Combatants, encounter.Step(state, new Animate("hero")).State.Combatants);
    }

    /// <summary>
    /// A being "acts only in response to your mental commands" (p.22): with its maker down it is
    /// refused an action, left out of the next page's order, and no longer keeps its side in the
    /// fight. Watched red by leaving the order alone.
    /// </summary>
    [Fact]
    public void WithItsMakerDownABeingTakesNoTurnAndHoldsNoSideUp()
    {
        var encounter = new Encounter(_play, new ScriptedDice());
        var state = encounter.Begin([Animator(rank: 4), Target()]);
        state = encounter.Step(state, new Animate("hero")).State;
        state = encounter.Step(state, new EndTurn("hero")).State;
        state = encounter.Step(state, new EndTurn("villain")).State;
        state = encounter.Step(state, new EndPage("")).State;

        const string Being = "hero~animated-1";
        Assert.Contains(Being, state.TurnOrder);   // the control: while its maker stands, it acts

        state = state.With(state["hero"].WithHealth(0));
        state = state with { TurnIndex = state.TurnOrder.ToList().IndexOf(Being) };

        var swing = encounter.Step(state, new Attack(Being, "villain", "might", DamageKind.Subdual));
        Assert.Contains(swing.Added, l => l.Rule == "animation" && l.Text.Contains("is down", StringComparison.Ordinal));
        Assert.Same(state.Combatants, swing.State.Combatants);

        state = encounter.Step(state, new EndPage("")).State;

        Assert.DoesNotContain(Being, state.TurnOrder);
        Assert.True(state.Over);

        // And what reads a finished fight agrees: the being is not defeated, and not fighting.
        Assert.False(state[Being].Defeated(0));
        Assert.False(state.StillFighting(state[Being], 0));
        Assert.True(state.StillFighting(state["villain"], 0));
    }

    /// <summary>
    /// A statue is not alive: Stun ("a living opponent") and Mind Control ("any living being") are
    /// refused on an animated being, and Ensnare ("an opponent") is not. Watched red by letting the
    /// effect land.
    /// </summary>
    [Fact]
    public void StunAndMindControlAreForTheLivingAndEnsnareIsNot()
    {
        var encounter = new Encounter(_play, new ScriptedDice(6, 6, 6, 6, 1, 1, 1, 1));
        var state = encounter.Begin([Animator(rank: 4), Stunner()]);
        state = encounter.Step(state, new Animate("hero")).State;
        state = encounter.Step(state, new EndTurn("hero")).State;

        const string Being = "hero~animated-1";

        foreach (var effect in new[] { "Stun", "Mind Control" })
        {
            var refused = encounter.Step(state, new Attack(
                "villain", Being, "stun", DamageKind.Lethal, AttackType.PhysicalPower, Effect: effect));

            Assert.Contains(refused.Added, l => l.Text.Contains("living", StringComparison.Ordinal));
            Assert.Null(refused.State.LastAttack);
        }

        var bound = encounter.Step(state, new Attack(
            "villain", Being, "stun", DamageKind.Lethal, AttackType.PhysicalPower, Effect: "Ensnare")).State;

        Assert.Single(bound.Effects);
    }

    /// <summary>
    /// A being acts on its maker's commands, so a stunned maker gives none: the being's swing is
    /// refused while the Stun lasts, and allowed once it is gone. An ensnared maker keeps their
    /// mind, and their being keeps its orders.
    /// </summary>
    [Fact]
    public void ABeingWaitsWhileItsMakerIsStunnedButNotWhileTheyAreEnsnared()
    {
        var encounter = new Encounter(_play, new ScriptedDice());
        var state = encounter.Begin([Animator(rank: 4), Target()]);
        state = encounter.Step(state, new Animate("hero")).State;
        state = encounter.Step(state, new EndTurn("hero")).State;
        state = encounter.Step(state, new EndTurn("villain")).State;
        state = encounter.Step(state, new EndPage("")).State;

        const string Being = "hero~animated-1";
        state = state with { TurnIndex = state.TurnOrder.ToList().IndexOf(Being) };

        foreach (var (effect, waits) in new[] { ("Stun", true), ("Ensnare", false) })
        {
            var under = state with { Effects = [new SpecialEffect("hero", "villain", effect, 3)] };
            var swing = encounter.Step(under, new Hold(Being));

            Assert.Equal(waits, swing.Added.Any(l => l.Rule == "animation"));
        }
    }

    // ── Alternate Form ───────────────────────────────────────────────────────

    /// <summary>
    /// p.21: one pool of Resolve, the lowest of the forms'. The Hero has 5 and the form 2, so both
    /// hold 2.
    /// </summary>
    [Fact]
    public void TheFormsShareTheLowestResolve()
    {
        var (now, other) = Encounter.SharingResolve(Hero(resolve: 5), Form(resolve: 2));

        Assert.Equal(2, now.Resolve);
        Assert.Equal(2, other.Resolve);
    }

    /// <summary>
    /// Three damage taken, then the change. Carried over, the form is on its 8 less 3; kept apart,
    /// on its own 8. Either way the Resolve is the pool's, the Edge the form's, and the order of
    /// action reads the new Edge. Watched red by swapping in the form's Health whatever the setup.
    /// </summary>
    [Fact]
    public void ChangingFormCarriesTheDamageOnlyWhereTheSetupSaysSo()
    {
        foreach (var carries in new[] { true, false })
        {
            var encounter = new Encounter(_play, new ScriptedDice());
            var hero = Hero(resolve: 3).WithHealth(7).WithFormSwap(new FormSwap(Form(resolve: 3), 2, null, carries));
            var state = encounter.Begin([hero, Target()]);

            var changed = encounter.Step(state, new SwapForm("hero"));
            var now = changed.State["hero"];

            Assert.Equal("the Other", now.Name);
            Assert.Equal(carries ? 5 : 8, now.CurrentHealth);
            Assert.Equal(3, now.Resolve);
            Assert.Equal(15, changed.State.EffectiveEdge["hero"]);
            Assert.Null(now.PendingSwap);
            Assert.Contains(changed.Added, l => l.Rule == "alternate_form");
        }
    }

    /// <summary>
    /// Set to change on page 2, the Hero fights page 1 as themselves and page 2 as the other form;
    /// a combatant with nothing set up is refused.
    /// </summary>
    [Fact]
    public void TheRunChangesFormWhenTheSetupSays()
    {
        var encounter = new Encounter(_play, new SeededDice(3));
        var hero = Hero(resolve: 3).WithFormSwap(new FormSwap(Form(resolve: 3), 2, null, DamageCarries: true));

        var one = encounter.RunToEnd(encounter.Begin([hero, Target()]), new HoldsEveryTurn(), maxPages: 1);
        Assert.Equal("the Hero", one["hero"].Name);

        var two = encounter.RunToEnd(encounter.Begin([hero, Target()]), new HoldsEveryTurn(), maxPages: 2);
        Assert.Equal("the Other", two["hero"].Name);
        Assert.Contains(two.Ledger.Lines, l => l.Rule == "alternate_form" && l.Page == 2);

        var plain = encounter.Begin([Hero(resolve: 3), Target()]);
        Assert.Same(plain.Combatants, encounter.Step(plain, new SwapForm("hero")).State.Combatants);
    }

    // ── The considered style ─────────────────────────────────────────────────

    /// <summary>
    /// A Villain with Animation 12 and a fist of 2 against a Hero's Toughness of 4: four beings at
    /// 9 out-hit anything the fist could do, so it animates — once. With beings standing, it
    /// attacks. Watched red by never weighing an animation.
    /// </summary>
    [Fact]
    public void ConsideredAnimatesWhereThePagesAheadAreWorthMoreThanABlowNow()
    {
        var encounter = new Encounter(_play, new ScriptedDice());
        var maker = Combatant.Villain("villain", "the Maker", edge: 12, health: 10,
            Ranks(("animation", 12), ("might", 2), ("toughness", 3)), ["toughness"]);

        var state = encounter.Begin([maker, Hero(resolve: 0)]);
        var considered = new Considered(_play);

        var animate = Assert.IsType<Animate>(considered.Choose(state, state["villain"]));
        Assert.Equal("villain", animate.Actor);

        state = encounter.Step(state, animate).State;
        Assert.IsType<Attack>(considered.Choose(state, state["villain"]));
    }

    /// <summary>
    /// Four beings at Might 9, each scored over three pages against one Hero, would add up to many
    /// times what that Hero is worth; what the animation is credited with is capped at the whole
    /// of the other side — all of the Hero and one more for putting them down. Watched red by
    /// leaving the cap out.
    /// </summary>
    [Fact]
    public void AnAnimationIsWorthNoMoreThanTheWholeOfTheOtherSide()
    {
        var encounter = new Encounter(_play, new ScriptedDice());
        var state = encounter.Begin([Maker(), Hero(resolve: 0)]);

        var worth = new Probe(_play).Worth(state, state["villain"], new Animate("villain", 4, "might"));

        Assert.InRange(worth, 1.0, 2.0);
    }

    /// <summary>
    /// p.22's beings act only on their maker's commands, and a stunned maker gives none. Against a
    /// Hero who can Stun the maker the same beings are worth less than against an otherwise
    /// identical Hero who cannot — by the chance the Stun lands before they act. Watched red by
    /// crediting the beings in full whatever the other side can do to their maker.
    /// </summary>
    [Fact]
    public void BeingsAreWorthLessWhereTheMakerCanBeStunnedFirst()
    {
        var encounter = new Encounter(_play, new ScriptedDice());
        var probe = new Probe(_play);
        var animate = new Animate("villain", 4, "might");

        var plain = encounter.Begin([Maker(), Hero(resolve: 0)]);
        var stunned = encounter.Begin([Maker(), StunningHero()]);

        var free = probe.Worth(plain, plain["villain"], animate);
        var exposed = probe.Worth(stunned, stunned["villain"], animate);

        Assert.True(exposed < free * 0.75, $"{exposed} against {free}");
    }

    /// <summary>
    /// The maker's own Ensnare on the Hero with one page left runs out at the end of the maker's
    /// turn (p.76), before the Hero acts — so it does not keep the Stun off the maker, and the
    /// beings are priced as though it were not there. With five pages left it does, and they are
    /// priced in full. Watched red by reading the Hero's chance off the Ensnare as it stands.
    /// </summary>
    [Fact]
    public void AnEnsnareAboutToRunOutDoesNotShieldTheMaker()
    {
        var encounter = new Encounter(_play, new ScriptedDice());
        var probe = new Probe(_play);
        var animate = new Animate("villain", 4, "might");

        var plain = encounter.Begin([Maker(), Hero(resolve: 0)]);
        var stunned = encounter.Begin([Maker(), StunningHero()]);
        var free = probe.Worth(plain, plain["villain"], animate);
        var open = probe.Worth(stunned, stunned["villain"], animate);

        var ending = stunned with { Effects = [new SpecialEffect("hero", "villain", "Ensnare", RemainingPages: 1)] };
        var holding = stunned with { Effects = [new SpecialEffect("hero", "villain", "Ensnare", RemainingPages: 5)] };

        Assert.Equal(open, probe.Worth(ending, ending["villain"], animate), 6);
        Assert.Equal(free, probe.Worth(holding, holding["villain"], animate), 6);
    }

    /// <summary>
    /// A Hero's animated being one success short of putting the last Health off the Villain: a die
    /// would be worth it, and the GM's Adversity is there — but the GM's pool does not pay for the
    /// party's statues, so nothing is bought. Watched red by charging it to the GM.
    /// </summary>
    [Fact]
    public void AHerosAnimatedBeingIsNotPaidForOutOfTheGmsPool()
    {
        var encounter = new Encounter(_play, new ScriptedDice(4, 1, 1, 1, 4, 4, 1, 1));
        var state = encounter.Begin([Animator(rank: 4), Target().WithHealth(1)], challengeLevel: 2);
        Assert.True(state.Adversity > 0);

        state = encounter.Step(state, new Animate("hero")).State;
        state = encounter.Step(state, new EndTurn("hero")).State;
        state = encounter.Step(state, new EndTurn("villain")).State;
        state = encounter.Step(state, new EndPage("")).State;

        var being = "hero~animated-1";
        state = state with { TurnIndex = state.TurnOrder.ToList().IndexOf(being) };
        state = encounter.Step(state, new Attack(being, "villain", "might", DamageKind.Subdual)).State;
        Assert.Equal(-1, state.LastAttack!.AttackSuccesses - state.LastAttack.DefenceSuccesses);

        Assert.Null(new Considered(_play).Respond(state, state[being]));
    }

    // ── Fixtures ─────────────────────────────────────────────────────────────

    private static Dictionary<string, int> Ranks(params (string Trait, int Rank)[] ranks) =>
        ranks.ToDictionary(r => r.Trait, r => r.Rank, StringComparer.Ordinal);

    private static Combatant Animator(int rank) =>
        Combatant.Hero("hero", "the Animator", edge: 11, health: 10, resolve: 0,
            Ranks(("animation", rank), ("might", 2), ("toughness", 3)), ["toughness"]);

    private static Combatant Target() =>
        Combatant.Villain("villain", "the Villain", edge: 9, health: 10,
            Ranks(("might", 4), ("toughness", 4)), ["toughness"]);

    private static Combatant Hero(int resolve) =>
        Combatant.Hero("hero", "the Hero", edge: 11, health: 10, resolve,
            Ranks(("might", 4), ("toughness", 4)), ["toughness"]);

    private static Combatant Form(int resolve) =>
        Combatant.Hero("hero", "the Other", edge: 15, health: 8, resolve,
            Ranks(("might", 6), ("toughness", 2), ("agility", 5)), ["agility", "toughness"]);

    /// <summary>A Villain with Animation 12 and nothing else worth throwing.</summary>
    private static Combatant Maker() =>
        Combatant.Villain("villain", "the Maker", edge: 12, health: 10,
            Ranks(("animation", 12), ("might", 2), ("toughness", 3)), ["toughness"]);

    /// <summary><see cref="Hero"/>, with a Stun of 8 as well.</summary>
    private static Combatant StunningHero() =>
        Combatant.Hero("hero", "the Hero", edge: 11, health: 10, resolve: 0,
            Ranks(("might", 4), ("toughness", 4), ("stun", 8)), ["toughness"],
            attackPowers: new HashSet<string>(StringComparer.Ordinal) { "stun" });

    /// <summary>Reads what <see cref="Considered"/> credits an animation with.</summary>
    private sealed class Probe(PlayRulesRepository play) : Considered(play)
    {
        public double Worth(EncounterState state, Combatant actor, Animate animate) =>
            AnimationScore(state, actor, animate);
    }

    private static Combatant Stunner() =>
        Combatant.Villain("villain", "the Villain", edge: 9, health: 10,
            Ranks(("stun", 4), ("might", 4), ("toughness", 4)), ["toughness"]);

    private sealed class HoldsEveryTurn : IPolicy
    {
        public string Name => "holds";

        public Intent Choose(EncounterState state, Combatant actor) => new Hold(actor.Id);
    }
}
