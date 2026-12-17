using ProwlersAndParagonsAutomation.Play.Dice;
using ProwlersAndParagonsAutomation.Play.Rules;

namespace ProwlersAndParagonsAutomation.Play.Encounter;

/// <summary>
/// <b>Every legal option weighed on the real odds, and every pool spent where it changes the
/// outcome.</b> What a player who knows the rules and does the arithmetic would do — on both sides
/// of the screen.
///
/// <para><b>Choosing an attack.</b> Each turn it lists every attack it may legally make and scores
/// each one:</para>
/// <list type="bullet">
///   <item><b>Forms.</b> Every Power whose Ch.2 category is an attack, on p.75's Physical Power
///   row and lethal (p.75's default for physical damage); Ensnare and Stun among them are declared
///   as the special effects they are (p.76's <c>sources_given</c>), not swung as damage. Mind
///   Control, a Mental Power, on the Mental Power row. Might on the Unarmed row, which p.75 makes
///   subdual. A held item on the two weapon rows. A group of Minions attacks with what it has.</item>
///   <item><b>Against every enemy still standing</b>, with and without going all-out (p.78), and as
///   an area attack (p.77) only where the Power was bought with Area/Burst.</item>
///   <item><b>On the engine's own pools.</b> <see cref="Encounter.Preview"/> resolves the attack on
///   dice that score nothing, so the attacker's pool and the defence the target would actually
///   choose — and its dice — are the engine's, never a second calculation of them. The odds are
///   then exact: the success map in force, convolved over each pool, sub-1d floor included.</item>
///   <item><b>Scored as progress.</b> Damage scores the share of what is left of the target it
///   would take, plus one for a defeat. A special effect scores a defeat where its duration would
///   reach the target's current Health (p.76), half its share of that Health otherwise (it wears
///   off), and the turns it would deny: each page of a Stun or Mind Control, or of an Ensnare on a
///   target whose attacks are physical, is worth what that enemy's best attack would take off this
///   side per page.</item>
///   <item><b>Going all-out is charged its price.</b> The fight is stepped on through the all-out
///   on blank dice, and every enemy's best attack on the attacker is weighed again against the
///   halved defences: the extra harm expected before the attacker's next turn comes off the
///   score.</item>
///   <item>The best score is the choice. <see cref="StylePolicy.Targeting"/> only breaks ties.</item>
/// </list>
///
/// <para><b>Animation (Ch.2 p.22).</b> A character with the Power weighs bringing one to four
/// beings to life — each of the three Abilities in turn at the full rank — against attacking. The
/// beings are made on the engine and scored as what their best attacks would take off the other
/// side over the next <see cref="MostDeniedPages"/> pages, capped at the whole of that side (two
/// beings that would each put the same Hero down are not worth two Heroes), and weighed by the
/// chance their maker still commands them when they first act: every enemy gets one try at a Stun
/// or Mind Control on the maker first, free of any effect of the maker's that runs out inside those
/// pages. They join from the next page, so an animation pays only where those pages are worth more
/// than a blow now. Never twice while the first are standing, which the engine refuses anyway.</para>
///
/// <para><b>A threat is any attack.</b> What an enemy could do to a character — the price of going
/// all-out, the turns an effect denies, what a lure is worth — counts their special effects as well
/// as their damage, so a fighter whose one attack is a Stun is not read as harmless. Inside that
/// count, the turns a nested effect would deny are weighed on damaging attacks alone, where the
/// look-ahead stops.</para>
///
/// <para><b>Under an effect.</b> Whatever the engine would refuse is not an option, so an ensnared
/// character with a Mental Power still attacks with it, and one with nothing left tries to break
/// free, rolling the defence the Power's own page names against the source's rank (p.76).</para>
///
/// <para><b>Spending, on either side of the roll.</b> After its own roll, and whenever the engine
/// asks a side of the roll on the table what it does about it (<see cref="IPolicy.Respond"/>), it
/// prices every purchase open to it — Luck dice on its own roll (Ch.2 p.33), Resolve or the GM's
/// Adversity for more dice or a reroll (pp.84-85) — by how much the outcome's value is expected to
/// move: a miss turned into a hit, damage that reaches a defeat, an effect stretched to a defeat;
/// on defence, a hit turned into a miss or damage cut. It buys the best of them when the expected
/// gain beats what the points are worth. A defender put down — or put under an effect that would
/// cost them turns or the fight — buys p.76's instant recovery once the dice cannot save them.</para>
///
/// <para><b>Points are spent, not kept, and that is the rules' doing.</b> p.83: Resolve does not
/// carry over between issues, and an encounter here is the whole of its issue — a point still held
/// when the fight ends was a point thrown away, and the players at the table hold Resolve and look
/// for every place to spend it. So a point is priced at only <see cref="PointValue"/> of a target's
/// Health and a Luck die at <see cref="LuckDieValue"/>: a tie-break that stops a purchase that buys
/// nothing, and no more. Any purchase that moves the expected outcome by more than that is made,
/// and the GM's Adversity is spent on the NPCs the same way.</para>
///
/// <para><b>Every other purchase a seeded run can reach.</b> It seizes the initiative (p.73) the
/// first time an enemy still acts before it. It lures an attack it has dodged by enough into
/// another enemy (p.79), when the attack is expected to do that enemy more than the turn the lure
/// forgoes is worth. It buys back a fatal blow and stops a dying clock (p.79) where the table plays
/// Fatal Damage. It buys p.76's instant recovery once the dice cannot save it, from a defeat or from
/// any effect that takes a turn away.</para>
///
/// <para><b>What it does not buy.</b> Knockback (p.78), which throws a target across a room these
/// fights do not draw; a team attack's sixes (p.79), because no seeded style coordinates a team
/// attack; keeping hold (p.76), which reaches into the next scene; and Luck opposing a roll rather
/// than added to its own (adding is never worth less). It never uses an action on anything but an
/// attack, an animation or breaking free. An attacker whose target has just bought an instant
/// recovery lets the roll stand, because a purchase on it would be decided from before the
/// recovery.</para>
/// </summary>
public class Considered : StylePolicy
{
    /// <summary>What a point of Resolve or Adversity is worth, in shares of a target's Health.</summary>
    public const double PointValue = 0.02;

    /// <summary>What a Luck die is worth, in the same units. The pool is a Power's whole rank.</summary>
    public const double LuckDieValue = 0.01;

    /// <summary>Most dice one purchase considers at once; more is never the cheapest way to a result.</summary>
    private const int MostDicePerPurchase = 6;

    /// <summary>Most pages of denial an effect is credited with: beyond that the fight has moved on.</summary>
    private const int MostDeniedPages = 3;

    /// <summary>
    /// The most one target is worth in these units: all of what is left of it, and one more for
    /// putting it down (<see cref="Stakes"/>).
    /// </summary>
    private const double WholeTarget = 2;

    private readonly Dictionary<(int Pool, bool Swing), double[]> _odds = [];
    private Encounter? _judge;
    private TableRules? _judgeTable;

    /// <param name="play">The play rules.</param>
    /// <param name="targeting">Which opponent wins a tie between two equally good choices.</param>
    public Considered(PlayRulesRepository play, Targeting targeting = Targeting.Weakest)
        : base(play, targeting) { }

    /// <inheritdoc/>
    public override PlayStyle Style => PlayStyle.Considered;

    /// <inheritdoc/>
    public override string Note =>
        "every legal attack scored on the real odds against the defence the target would choose - "
        + "each attack Power, special effects declared as effects, all-out priced by the "
        + "counterattack, area where bought - and Resolve, Adversity and Luck spent on both sides of "
        + "the roll and on the initiative, a lure, a recovery or a fatal blow wherever a purchase "
        + "helps at all, because a point kept is a point thrown away (p.83)";

    // ── Choosing ──────────────────────────────────────────────────────────

    /// <inheritdoc/>
    public override Intent Choose(EncounterState state, Combatant actor)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(actor);

        Intent? best = null;
        var bestScore = double.NegativeInfinity;

        foreach (var (intent, score) in Options(state, actor))
        {
            if (score > bestScore + 1e-9)
            {
                best = intent;
                bestScore = score;
            }
        }

        return best ?? Fallback(state, actor);
    }

    /// <summary>What an actor with nothing legal to attack with does: break free, or hold.</summary>
    protected Intent Fallback(EncounterState state, Combatant actor) =>
        (Intent?)BreakFree(state, actor) ?? new Hold(actor.Id);

    /// <summary>
    /// Every action this style would consider, each with what it is expected to be worth: every
    /// legal attack form at every enemy, all-out and area where open, and every animation. In the
    /// order <see cref="Choose"/> breaks ties in, the first of equals winning.
    /// </summary>
    protected IEnumerable<(Intent Intent, double Score)> Options(EncounterState state, Combatant actor)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(actor);

        var judge = JudgeFor(state);
        var ranked = TieOrder(state, actor, [.. Enemies(state, actor)]);

        foreach (var enemy in ranked)
        {
            foreach (var form in Forms(state, actor, enemy))
            {
                foreach (var allOut in new[] { false, true })
                {
                    foreach (var area in actor.AreaPowers.Contains(form.TraitId) ? [false, true] : new[] { false })
                    {
                        var attack = form with { AllOut = allOut, Area = area };

                        if (judge.Preview(state, attack) is not { } preview) continue;

                        var score = Score(state, actor, enemy, attack, preview);

                        if (allOut) score -= AllOutPrice(state, actor, preview);

                        yield return (attack, score);
                    }
                }
            }
        }

        foreach (var animate in Animations(state, actor))
            yield return (animate, AnimationScore(state, actor, animate));
    }

    /// <summary>Enemies in the order <see cref="StylePolicy.Targeting"/> would pick them, for ties.</summary>
    private List<Combatant> TieOrder(EncounterState state, Combatant actor, List<Combatant> enemies)
    {
        var order = new List<Combatant>();
        var left = enemies.ToList();

        while (left.Count > 0)
        {
            var next = Pick(state, actor, left);
            order.Add(next);
            left.Remove(next);
        }

        return order;
    }

    /// <summary>Every attack form this actor may make at this target. See the class's remarks.</summary>
    private IEnumerable<Attack> Forms(EncounterState state, Combatant actor, Combatant target)
    {
        if (actor.Kind == CombatantKind.MinionGroup)
        {
            foreach (var trait in actor.TraitRanks.Keys.Order(StringComparer.Ordinal))
                yield return new Attack(actor.Id, target.Id, trait);

            yield break;
        }

        var effects = EffectSources();

        foreach (var power in actor.AttackPowers.Order(StringComparer.Ordinal))
        {
            if (actor.Rank(power) <= 0) continue;

            yield return effects.TryGetValue(power, out var printed)
                ? new Attack(actor.Id, target.Id, power, DamageKind.Lethal, AttackType.PhysicalPower, Effect: printed)
                : new Attack(actor.Id, target.Id, power, DamageKind.Lethal, AttackType.PhysicalPower);
        }

        foreach (var power in actor.MentalPowers.Order(StringComparer.Ordinal))
        {
            if (actor.Rank(power) <= 0 || !effects.TryGetValue(power, out var printed)) continue;

            yield return new Attack(
                actor.Id, target.Id, power, DamageKind.Psychic, AttackType.MentalPower, Effect: printed);
        }

        if (actor.Rank("might") > 0)
            yield return new Attack(actor.Id, target.Id, "might", DamageKind.Subdual, AttackType.Unarmed);

        if (actor.Holding is { } held)
        {
            if (actor.Rank("might") > 0)
            {
                yield return new Attack(
                    actor.Id, target.Id, "might", DamageKind.Lethal, AttackType.MeleeWeapon, Item: held.Name);
            }

            if (actor.Rank("agility") > 0)
            {
                yield return new Attack(
                    actor.Id, target.Id, "agility", DamageKind.Lethal, AttackType.RangedWeapon, Item: held.Name);
            }
        }
    }

    /// <summary>Most beings one animation considers: each costs every one of them a die.</summary>
    private const int MostAnimated = 4;

    /// <summary>
    /// Every animation open to this actor (Ch.2 p.22): one to <see cref="MostAnimated"/> beings at
    /// once, each with any of its three Abilities at the full rank — none where the actor has no
    /// Animation or already has beings standing.
    /// </summary>
    private IEnumerable<Animate> Animations(EncounterState state, Combatant actor)
    {
        var rank = actor.Rank("animation");
        if (rank < 1) return [];

        var floor = Play.GetCombat("damage").Damage!.DefeatedAtHealth;

        if (state.Combatants.Values.Any(c =>
                string.Equals(c.Summoner, actor.Id, StringComparison.Ordinal) && !c.Defeated(floor)))
        {
            return [];
        }

        var abilities = Play.GetPowerEffect("animation").Animation!.Abilities
            .Select(a => a.ToLowerInvariant())
            .ToList();

        return Enumerable.Range(1, Math.Min(rank, MostAnimated))
            .SelectMany(count => abilities.Select(full => new Animate(actor.Id, count, full)));
    }

    /// <summary>
    /// What an animation is worth: the beings it would make, stepped into being on the engine,
    /// each throwing its best attack at the other side for <see cref="MostDeniedPages"/> pages —
    /// the horizon a special effect's denial is credited over. What the beings soak up by being
    /// targets is not scored.
    /// </summary>
    protected double AnimationScore(EncounterState state, Combatant actor, Animate animate)
    {
        var turn = state.TurnOrder.ToList().IndexOf(actor.Id);
        if (turn < 0) return double.NegativeInfinity;

        var after = JudgeFor(state).Step(state with { TurnIndex = turn }, animate).State;
        var made = after.Combatants.Values.Where(c => !state.Combatants.ContainsKey(c.Id)).ToList();

        if (made.Count == 0 || Enemies(state, actor) is not [var enemy, ..])
            return double.NegativeInfinity;

        // They join the order as the next page begins; for the question "what would they throw",
        // they are given a turn now.
        var acting = after with { TurnOrder = [.. after.TurnOrder, .. made.Select(b => b.Id)] };

        // What they can take off the other side is capped at the whole of it: two beings that
        // would each put the same Hero down are not worth two Heroes.
        var harm = made.Sum(b => BestThreatOnSide(acting, b, enemy.Side, physicalOnly: false)) * MostDeniedPages;
        var whole = Enemies(state, actor).Count * WholeTarget;

        return Math.Min(harm, whole) * StillCommanding(state, actor);
    }

    /// <summary>
    /// The chance the maker still commands their beings when those first act (p.22: they act
    /// only on the maker's mental commands, and the engine idles them while the maker is under
    /// an effect that takes everything away). Every enemy gets one try before then, at its best
    /// chance of landing such an effect on the maker at all, on the pools the engine would throw —
    /// free of any effect of the maker's that runs out inside the pages the beings are scored
    /// over (p.76: it ends at the end of the maker's turn), since it holds the enemy back for
    /// only part of them.
    /// </summary>
    private double StillCommanding(EncounterState state, Combatant maker)
    {
        var judge = JudgeFor(state);
        var chance = 1.0;

        state = state with
        {
            Effects = [.. state.Effects.Where(e => !RunsOutWithin(e, maker.Id, MostDeniedPages))],
        };

        foreach (var enemy in Enemies(state, maker))
        {
            var best = 0.0;

            foreach (var form in Forms(state, enemy, maker))
            {
                if (form.Effect is not { } effect
                    || Encounter.ConditionReachOf(effect) != Encounter.ConditionReach.Everything)
                {
                    continue;
                }

                foreach (var allOut in new[] { false, true })
                {
                    if (judge.Preview(state, form with { AllOut = allOut }) is not { } preview) continue;
                    best = Math.Max(best, Landing(preview.AttackPool, preview.DefencePool, state));
                }
            }

            chance *= 1 - best;
        }

        return chance;
    }

    /// <summary>Whether this effect of <paramref name="sourceId"/>'s runs out within so many of their turns (p.76).</summary>
    private static bool RunsOutWithin(SpecialEffect effect, string sourceId, int pages) =>
        string.Equals(effect.Source, sourceId, StringComparison.Ordinal)
        && effect.KeptScenes == 0
        && effect.RemainingPages <= pages;

    /// <summary>The chance an attack on these pools scores at least one net success.</summary>
    private double Landing(int attackPool, int defencePool, EncounterState state)
    {
        var attackOdds = Odds(attackPool, state.Table.CheckingYourSwing);
        var defenceOdds = Odds(defencePool, state.Table.CheckingYourSwing);
        var landing = 0.0;

        for (var a = 1; a < attackOdds.Length; a++)
        {
            for (var d = 0; d < Math.Min(a, defenceOdds.Length); d++)
                landing += attackOdds[a] * defenceOdds[d];
        }

        return landing;
    }

    /// <summary>p.76's sources of a special effect, by Power id, with the name each is printed under.</summary>
    private Dictionary<string, string> EffectSources() =>
        Play.GetCombat("special_effects").SpecialEffect!.SourcesGiven
            .ToDictionary(name => name.ToLowerInvariant().Replace(' ', '_'), name => name, StringComparer.Ordinal);

    /// <summary>
    /// p.76's escape, where nothing else is open: the defence the Power's own page names (the first
    /// of <c>resisted_by</c>) against the rank of the Power that put the effect there.
    /// </summary>
    private BreakFree? BreakFree(EncounterState state, Combatant actor)
    {
        var effect = state.Effects
            .Where(e => string.Equals(e.Target, actor.Id, StringComparison.Ordinal))
            .OrderByDescending(e => e.RemainingPages)
            .FirstOrDefault();

        if (effect is null) return null;

        var id = effect.Name.Trim().ToLowerInvariant().Replace(' ', '_');
        var named = Play.PowerEffects.Entries.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.Ordinal));
        var trait = named?.Condition?.ResistedBy is { Count: > 0 } resisted
            ? resisted[0].ToLowerInvariant()
            : "toughness";
        var rank = state.Combatants.TryGetValue(effect.Source, out var source) ? source.Rank(id) : 0;

        return new BreakFree(actor.Id, trait, rank);
    }

    // ── Scoring ───────────────────────────────────────────────────────────

    /// <summary>What this attack is expected to be worth, on the pools the engine would throw.</summary>
    private double Score(EncounterState state, Combatant actor, Combatant target, Attack attack, AttackPreview preview)
    {
        var stakes = StakesOf(state, actor, target, attack.Effect, attack.Area);
        var attackOdds = Odds(preview.AttackPool, state.Table.CheckingYourSwing);
        var defenceOdds = Odds(preview.DefencePool, state.Table.CheckingYourSwing);

        var expected = 0.0;

        for (var a = 0; a < attackOdds.Length; a++)
        {
            if (attackOdds[a] == 0) continue;

            for (var d = 0; d < defenceOdds.Length; d++)
            {
                if (defenceOdds[d] == 0) continue;
                expected += attackOdds[a] * defenceOdds[d] * stakes.Value(a - d);
            }
        }

        return expected;
    }

    /// <summary>
    /// What going all-out costs: every enemy's best attack on the attacker, weighed against the
    /// defences the all-out would leave them and against the ones they have now.
    /// </summary>
    private double AllOutPrice(EncounterState state, Combatant actor, AttackPreview preview)
    {
        var price = 0.0;

        foreach (var enemy in Enemies(state, actor))
        {
            var halved = BestThreat(preview.Aftermath, enemy, actor);
            var normal = BestThreat(state, enemy, actor);
            price += Math.Max(0, halved - normal);
        }

        return price;
    }

    /// <summary>
    /// The most an enemy's best attack is expected to be worth against this character, in shares
    /// of the character's Health (and one for a defeat) — a special effect counted as what it
    /// would deny and how near it would come to putting the character down, so a fighter whose
    /// one attack is a Stun is not read as harmless. The turns an effect inside that would deny
    /// are weighed on damaging attacks alone (<paramref name="withEffects"/> false), which is
    /// where the look-ahead stops.
    /// </summary>
    private double BestThreat(
        EncounterState state, Combatant enemy, Combatant victim, bool physicalOnly = false, bool withEffects = true)
    {
        var judge = JudgeFor(state);
        var best = 0.0;

        if (!state.Combatants.TryGetValue(enemy.Id, out var attacker)) return 0;

        foreach (var form in Forms(state, attacker, victim))
        {
            if (form.Effect is not null && !withEffects) continue;
            if (physicalOnly && form.Type == AttackType.MentalPower) continue;
            if (judge.Preview(state, form) is not { } preview) continue;

            var stakes = StakesOf(state, attacker, state[victim.Id], form.Effect, area: false, deep: false);
            best = Math.Max(best, Expected(preview.AttackPool, preview.DefencePool, state, stakes));
        }

        return best;
    }

    private double Expected(int attackPool, int defencePool, EncounterState state, Stakes stakes)
    {
        var attackOdds = Odds(attackPool, state.Table.CheckingYourSwing);
        var defenceOdds = Odds(defencePool, state.Table.CheckingYourSwing);
        var expected = 0.0;

        for (var a = 0; a < attackOdds.Length; a++)
        {
            for (var d = 0; d < defenceOdds.Length; d++)
                expected += attackOdds[a] * defenceOdds[d] * stakes.Value(a - d);
        }

        return expected;
    }

    /// <summary>
    /// What a net number of successes is worth against this target: damage, Minions or a special
    /// effect, each scored as the class's remarks say.
    /// </summary>
    private Stakes StakesOf(
        EncounterState state, Combatant actor, Combatant target, string? effect, bool area, bool deep = true)
    {
        var damage = Play.GetCombat("damage").Damage!;

        if (target.Kind == CombatantKind.MinionGroup)
        {
            var minions = Play.GetCombat("attacking_minions").AttackingMinions!;
            var rate = area ? minions.MinionsDefeatedPerNetSuccessWithAnAreaAttack : minions.MinionsDefeatedPerNetSuccess;
            return Stakes.Minions(Math.Max(1, target.GroupSize), rate);
        }

        var remaining = Math.Max(1, target.CurrentHealth - damage.DefeatedAtHealth);

        if (effect is null) return Stakes.Damage(remaining, damage.DamagePerNetSuccess);

        var existing = state.Effects.FirstOrDefault(e =>
            string.Equals(e.Target, target.Id, StringComparison.Ordinal)
            && string.Equals(e.Name, effect, StringComparison.Ordinal))?.RemainingPages ?? 0;

        var reach = Encounter.ConditionReachOf(effect);
        var denial = reach switch
        {
            null => 0.0,
            Encounter.ConditionReach.Everything => BestThreatOnSide(state, target, actor.Side, physicalOnly: false, deep),
            _ => BestThreatOnSide(state, target, actor.Side, physicalOnly: true, deep)
        };

        var special = Play.GetCombat("special_effects");
        var up = string.Equals(special.Interpretation!.DurationRounds, "up", StringComparison.Ordinal);

        return Stakes.Effect(
            Math.Max(1, target.CurrentHealth), existing, denial, MostDeniedPages,
            net => up ? (net + 1) / 2 : net / 2);
    }

    /// <summary>What one page of this enemy's turns is worth to the side it would attack.</summary>
    private double BestThreatOnSide(
        EncounterState state, Combatant enemy, string side, bool physicalOnly, bool withEffects = true) =>
        state.Combatants.Values
            .Where(c => string.Equals(c.Side, side, StringComparison.Ordinal) && !c.Defeated(0))
            .Select(c => BestThreat(state, enemy, c, physicalOnly, withEffects))
            .DefaultIfEmpty(0)
            .Max();

    // ── Spending ──────────────────────────────────────────────────────────

    /// <summary>
    /// Whether this combatant may spend out of <paramref name="pool"/> on <paramref name="use"/>.
    /// Every purchase is open here; a theme narrows it (<see cref="Thematic"/>).
    /// </summary>
    protected virtual bool Allows(EncounterState state, Combatant who, SpendPool pool, SpendUse use) => true;

    /// <inheritdoc/>
    public override Intent? AfterRoll(EncounterState state, Combatant actor)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(actor);

        return Respond(state, actor) ?? Seize(state, actor);
    }

    /// <summary>
    /// p.73's seizing the initiative, bought the first time an enemy still standing acts before
    /// this combatant: one point for a place in front of them for the rest of the fight.
    /// </summary>
    private Intent? Seize(EncounterState state, Combatant actor)
    {
        if (state.Over || PoolFor(state, actor) < 1) return null;
        if (!Allows(state, actor, SpendPool.Points, SpendUse.Initiative)) return null;
        if (!SeizingWouldMove(state, actor)) return null;

        var mine = state.TurnOrder.ToList().IndexOf(actor.Id);

        var enemyFirst = state.TurnOrder.Take(mine).Any(id =>
            state.Combatants.TryGetValue(id, out var other)
            && !string.Equals(other.Side, actor.Side, StringComparison.Ordinal)
            && state.StillFighting(other, 0));

        return enemyFirst ? Buy(actor, ResolveSpend.SeizeInitiative) : null;
    }

    /// <inheritdoc/>
    public override Intent? Respond(EncounterState state, Combatant combatant)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(combatant);

        if (state.LastAttack is not { } last) return null;

        var attacking = string.Equals(last.Actor, combatant.Id, StringComparison.Ordinal);
        var defending = string.Equals(last.Target, combatant.Id, StringComparison.Ordinal);

        if (!attacking && !defending) return null;

        var target = state[last.Target];

        // A recomputation starts from the target before the attack, so a purchase on a roll the
        // target has since recovered from would take the recovery back. Let it stand.
        if (attacking && target.InstantRecoveriesUsed > last.TargetBefore.InstantRecoveriesUsed) return null;

        if (!state.Combatants.TryGetValue(last.Actor, out var attacker)) return null;

        var stakes = StakesOf(
            state with { Effects = last.EffectsBefore }, attacker, last.TargetBefore, last.Effect, last.Area);

        var swing = state.Table.CheckingYourSwing;
        var net = last.AttackSuccesses - last.DefenceSuccesses;
        var now = stakes.Value(net);

        // Gain is from this side's point of view: up for the attacker, down for the defender.
        double Gain(double after) => attacking ? after - now : now - after;

        double AddDice(int dice)
        {
            var odds = Odds(dice, swing);
            var value = 0.0;

            for (var x = 0; x < odds.Length; x++)
                value += odds[x] * stakes.Value(attacking ? net + x : net - x);

            return Gain(value);
        }

        double Reroll()
        {
            var pool = attacking ? last.AttackPool : last.DefencePool;
            var first = attacking ? last.AttackSuccesses : last.DefenceSuccesses;
            var odds = Odds(pool, swing);
            var value = 0.0;

            for (var x = 0; x < odds.Length; x++)
            {
                var kept = Math.Max(first, x);
                value += odds[x] * stakes.Value(attacking ? kept - last.DefenceSuccesses : last.AttackSuccesses - kept);
            }

            return Gain(value);
        }

        Intent? choice = null;
        var bestNet = 0.0;

        void Consider(Intent intent, double gain, double cost)
        {
            if (gain - cost > bestNet + 1e-9)
            {
                bestNet = gain - cost;
                choice = intent;
            }
        }

        var onRoll = attacking ? SpendUse.Attack : SpendUse.Defence;

        if (Allows(state, combatant, SpendPool.Luck, onRoll))
        {
            for (var k = 1; k <= Math.Min(combatant.Luck, MostDicePerPurchase); k++)
                Consider(new SpendLuck(combatant.Id, k), AddDice(k), k * LuckDieValue);
        }

        var points = PoolFor(state, combatant);

        if (Allows(state, combatant, SpendPool.Points, onRoll))
        {
            for (var k = 1; k <= Math.Min(points, MostDicePerPurchase); k++)
                Consider(Buy(combatant, ResolveSpend.ExtraDice, k), AddDice(k), k * PointValue);

            if (points >= 1 && (attacking ? last.AttackPool : last.DefencePool) >= 1)
                Consider(Buy(combatant, ResolveSpend.Reroll), Reroll(), PointValue);
        }

        if (defending && points >= 1 && Allows(state, combatant, SpendPool.Points, SpendUse.Lure)
            && Lure(state, combatant, attacker, last) is { } lure)
        {
            Consider(lure.Intent, lure.Gain, PointValue);
        }

        if (choice is not null) return choice;

        if (!defending) return null;

        if (Allows(state, combatant, SpendPool.Points, SpendUse.Recovery)
            && (Rescue(state, combatant, points) ?? Recover(state, combatant, last, points)) is { } saved)
        {
            return saved;
        }

        return null;
    }

    /// <summary>
    /// p.79's luring: an attack this combatant dodged by enough, sent into another of the
    /// attacker's side standing behind them, who makes their own defence. Worth what that attack is
    /// expected to do to them, less the next turn the buyer forgoes for it. Null where p.79's
    /// conditions are not met or nobody is there to take it.
    /// </summary>
    private (Intent Intent, double Gain)? Lure(
        EncounterState state, Combatant buyer, Combatant attacker, ResolvedAttack last)
    {
        var rule = Play.GetCombat("luring").Luring!;

        if (last.Type == AttackType.MentalPower) return null;
        if (rule.RequiresAnActiveDefense && !last.DefenceWasActive) return null;
        if (last.DefenceSuccesses - last.AttackSuccesses < rule.DefenseMustExceedTheAttackRollBy) return null;

        var judge = JudgeFor(state);
        (Intent Intent, double Gain)? best = null;

        foreach (var other in Enemies(state, buyer))
        {
            if (string.Equals(other.Id, attacker.Id, StringComparison.Ordinal)) continue;
            if (!state.StillFighting(other, 0)) continue;

            // Their defence against the same attack: previewed as if the attacker had aimed at them.
            var aimed = new Attack(attacker.Id, other.Id, last.TraitId, last.Damage, last.Type,
                Effect: last.Effect);

            var turn = state.TurnOrder.ToList().IndexOf(attacker.Id);
            if (turn < 0) continue;

            if (judge.Preview(state with { TurnIndex = turn, LastAttack = null }, aimed) is not { } preview)
                continue;

            var stakes = StakesOf(state, attacker, other, last.Effect, area: false);
            var defenceOdds = Odds(preview.DefencePool, state.Table.CheckingYourSwing);
            var value = 0.0;

            for (var d = 0; d < defenceOdds.Length; d++)
                value += defenceOdds[d] * stakes.Value(last.AttackSuccesses - d);

            var gain = value - BestThreatOnSide(state, buyer, attacker.Side, physicalOnly: false);

            if (best is null || gain > best.Value.Gain)
            {
                var intent = buyer.HoldsResolve
                    ? (Intent)new SpendResolve(buyer.Id, ResolveSpend.Luring, Target: other.Id)
                    : new SpendAdversity(buyer.Id, AdversitySpend.AnythingResolveCan, 1,
                        ResolveSpend.Luring, Target: other.Id);

                best = (intent, gain);
            }
        }

        return best;
    }

    /// <summary>
    /// p.79's two Fatal Damage purchases, where the table plays it: a blow at or past the fatal
    /// threshold bought back, or a dying clock stopped.
    /// </summary>
    private Intent? Rescue(EncounterState state, Combatant target, int points)
    {
        if (!state.Table.FatalDamage || target.Kind == CombatantKind.MinionGroup) return null;

        var fatal = Play.GetGritty("gritty_fatal_damage").FatalDamage!;

        if (target.CurrentHealth <= -target.FullHealth && points >= fatal.CostResolveToAvoid)
            return Buy(target, ResolveSpend.AvoidFatalDamage);

        return target.Dying && points >= 1 ? Buy(target, ResolveSpend.Stabilise) : null;
    }

    /// <summary>
    /// p.76's instant recovery for a defender the dice could not save: put down by this attack, or
    /// put under an effect that would end the fight for them or cost them a turn.
    /// </summary>
    private Intent? Recover(EncounterState state, Combatant target, ResolvedAttack last, int points)
    {
        if (points < 1) return null;

        var rule = Play.GetCombat("instant_recovery").InstantRecovery!;
        if (target.InstantRecoveriesUsed >= rule.LimitPerScene) return null;

        var floor = Play.GetCombat("damage").Damage!.DefeatedAtHealth;
        var down = target.Defeated(floor) && !last.TargetBefore.Defeated(floor);

        var held = last.Effect is not null
                   && rule.AlsoFreesYouFromASpecialEffect
                   && state.Effects.Any(e =>
                       string.Equals(e.Target, target.Id, StringComparison.Ordinal)
                       && string.Equals(e.Name, last.Effect, StringComparison.Ordinal)
                       && Encounter.ConditionReachOf(e.Name) is not null
                       && e.RemainingPages >= 1);

        return down || held ? Buy(target, ResolveSpend.InstantRecovery) : null;
    }

    // ── The odds ──────────────────────────────────────────────────────────

    /// <summary>
    /// The chance of each number of successes on a pool, exactly: every face of the success map in
    /// force, convolved over the dice — and, below one die, p.67's sub-1d floor as
    /// <c>play_meta.json</c> prints it.
    /// </summary>
    private double[] Odds(int pool, bool checkingYourSwing)
    {
        if (_odds.TryGetValue((pool, checkingYourSwing), out var cached)) return cached;

        var counter = new SuccessCounter(Play, checkingYourSwing);
        var faces = Enumerable.Range(1, counter.HighestFace).ToList();
        double[] odds;

        if (pool < 1)
        {
            var floor = Play.GetMeta("sub_one_die_floor").SubOneDie!;
            var hit = (double)faces.Count(f => floor.CountingFaces.Contains(f)) / faces.Count;
            odds = [1.0];

            for (var die = 0; die < floor.DiceRolled; die++)
            {
                odds = Convolve(odds, Single(floor.SuccessesWhenHit, hit));
            }
        }
        else
        {
            var perDie = new double[faces.Max(counter.Value) + 1];
            foreach (var face in faces) perDie[counter.Value(face)] += 1.0 / faces.Count;

            odds = [1.0];
            for (var die = 0; die < pool; die++) odds = Convolve(odds, perDie);
        }

        _odds[(pool, checkingYourSwing)] = odds;
        return odds;

        static double[] Single(int successes, double chance)
        {
            var one = new double[successes + 1];
            one[0] += 1 - chance;
            one[successes] += chance;
            return one;
        }
    }

    private static double[] Convolve(double[] a, double[] b)
    {
        var result = new double[a.Length + b.Length - 1];

        for (var i = 0; i < a.Length; i++)
        {
            if (a[i] == 0) continue;
            for (var j = 0; j < b.Length; j++) result[i + j] += a[i] * b[j];
        }

        return result;
    }

    /// <summary>One judge per table, used only for <see cref="Encounter.Preview"/>.</summary>
    private Encounter JudgeFor(EncounterState state)
    {
        if (_judge is null || _judgeTable != state.Table)
        {
            _judge = new Encounter(Play, new SeededDice(0), state.Table);
            _judgeTable = state.Table;
        }

        return _judge;
    }

    /// <summary>What a net number of successes is worth against one target.</summary>
    private sealed class Stakes
    {
        private readonly Func<int, double> _value;

        private Stakes(Func<int, double> value) => _value = value;

        public double Value(int net) => _value(net);

        /// <summary>The share of what is left of the target, and one more for putting them down.</summary>
        public static Stakes Damage(int remaining, int perNet) => new(net =>
        {
            var dealt = Math.Max(0, net) * perNet;
            return (double)Math.Min(dealt, remaining) / remaining + (dealt >= remaining ? 1 : 0);
        });

        /// <summary>The share of the group removed, and one more for the last of them.</summary>
        public static Stakes Minions(int size, int perNet) => new(net =>
        {
            var removed = Math.Min(Math.Max(0, net) * perNet, size);
            return (double)removed / size + (removed >= size ? 1 : 0);
        });

        /// <summary>
        /// p.76: half the net successes, rounding up, in pages; a defeat where the stacked duration
        /// reaches the target's current Health; otherwise half its share of that Health, and the
        /// turns it denies.
        /// </summary>
        public static Stakes Effect(
            int health, int existing, double denialPerPage, int mostPages, Func<int, int> half) => new(net =>
        {
            if (net <= 0) return 0;

            var pages = half(net);
            if (existing + pages >= health) return WholeTarget;

            return 0.5 * pages / health + denialPerPage * Math.Min(pages, mostPages);
        });
    }
}
