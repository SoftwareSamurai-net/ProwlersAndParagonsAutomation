using ProwlersAndParagonsAutomation.Play.Rules;

namespace ProwlersAndParagonsAutomation.Play.Encounter;

/// <summary>
/// Two Chapter 2 Powers that change who is in the fight: Animation (p.22), which brings new
/// fighters in, and Alternate Form (p.21), which changes one fighter into another.
///
/// <para><b>Animation.</b> <see cref="Animate"/> brings things to life on the actor's side. Each
/// has p.22's three Abilities — the one the actor names at the Power's effective rank, the other
/// two at half of it (p.7 rounds up) — and the Power's effective rank loses a die for every object
/// past the first. Health and Edge are the character rules' formulas over those three
/// Abilities, which leave Edge equal to Agility. It is an Extra on the order of action's ladder,
/// holds no Resolve, joins the order when the next page begins, starts at the animator's range
/// from everybody, and once its maker is down takes no turn at all and no longer keeps its side in
/// the fight. While its maker is stunned or mind-controlled it takes no action, because nobody is
/// giving it orders. It is not alive, so Stun and Mind Control, whose pages say "living", cannot be
/// put on it. Not applied: the Powers an animated being "should reasonably possess" (a GM's
/// call), the Structure limit (there are no objects here to measure), dismissing them, and a second
/// animation while the first is standing, which is refused rather than guessed at.</para>
///
/// <para><b>Alternate Form.</b> <see cref="SwapForm"/> changes a combatant into the form their
/// setup holds (<see cref="Combatant.PendingSwap"/>), under the same id, so every effect, range
/// and grapple stays where it was. What carries over is <see cref="Combatant.SwappedInto"/>'s.
/// p.21 says how a form is built and that the forms share the lowest Resolve among them; it does
/// not say what changing costs or what happens to damage. So changing takes no action here, and
/// the damage question is the setup's to answer.</para>
/// </summary>
public sealed partial class Encounter
{
    private const string AnimationId = "animation";
    private const string AlternateFormId = "alternate_form";

    /// <summary>
    /// Whether <paramref name="combatant"/> is an animated being whose maker is out of the fight —
    /// p.22's "act only in response to your mental commands", with nobody left to give one.
    /// </summary>
    private bool MakerIsDown(IReadOnlyDictionary<string, Combatant> everyone, Combatant combatant) =>
        combatant.Summoner is { } maker
        && (!everyone.TryGetValue(maker, out var who)
            || who.Defeated(_play.GetCombat("damage").Damage!.DefeatedAtHealth));

    /// <summary>
    /// Whether the actor is an animated being whose maker cannot command it — down, or under an
    /// effect that takes away everything they might do (Stun, or Mind Control, whose controller
    /// decides for them) — refused on the ledger where it is. A maker under Ensnare keeps their
    /// mind, and their beings keep their orders.
    /// </summary>
    private bool AwaitsOrders(EncounterState state, string actorId, List<LedgerLine> lines)
    {
        if (!state.Combatants.TryGetValue(actorId, out var actor) || actor.Summoner is not { } makerId)
            return false;

        var down = MakerIsDown(state.Combatants, actor);

        var held = !down && state.Effects.FirstOrDefault(e =>
            string.Equals(e.Target, makerId, StringComparison.Ordinal)
            && ConditionOf(e.Name) is { Reach: ConditionReach.Everything }) is not null;

        if (!down && !held) return false;

        var entry = _play.GetPowerEffect(AnimationId);

        Refuse(state, actorId, entry.Id, entry.SourceRef, lines,
            $"{actor.Name} lacks {entry.Animation!.Lacks} and acts only {entry.Animation.ActsOnly}, "
            + (down
                ? "and the one who gave them is down"
                : "and the one who gives them is under an effect that takes away everything they might do"));

        return true;
    }

    /// <summary>
    /// Stun and Mind Control are for the living (Ch.2 pp.42, 35: "a living opponent", "any living
    /// being"), and p.22 calls an animated being an inanimate object — so neither effect is put on
    /// one. Ensnare's page says only "an opponent", and binds a statue as well as anybody.
    /// </summary>
    private bool NotALivingTarget(EncounterState state, Attack attack, List<LedgerLine> lines)
    {
        if (attack.Effect is not { } effect || ConditionOf(effect) is not { } condition) return false;
        if (!state.Combatants.TryGetValue(attack.Target, out var target) || target.Summoner is null) return false;

        var named = _play.GetPowerEffect(condition.Id);
        if (!named.Condition!.Target.Contains("living", StringComparison.Ordinal)) return false;

        var animation = _play.GetPowerEffect(AnimationId);

        Refuse(state, attack.Actor, named.Id, named.SourceRef, lines,
            $"{effect} is for {named.Condition.Target}, and {target.Name} is an animated object that lacks "
            + $"{animation.Animation!.Lacks} (p.22)");

        return true;
    }

    private EncounterState ResolveAnimate(EncounterState state, Animate animate, List<LedgerLine> lines)
    {
        var entry = _play.GetPowerEffect(AnimationId);
        var rule = entry.Animation!;
        var actor = state[animate.Actor];
        var rank = actor.Rank(AnimationId);

        if (NotTheirTurn(state, actor.Id, lines)) return state;

        EncounterState Refused(string why) => Refuse(state, actor.Id, entry.Id, entry.SourceRef, lines, why);

        if (rank < 1)
        {
            return Refused($"{actor.Name} has no Animation to bring anything to life with");
        }

        if (animate.Count < 1)
        {
            return Refused($"animating {animate.Count} things is animating nothing");
        }

        var effective = rank - (animate.Count - 1) * rule.RankLostPerExtraObjectDice;

        if (effective < 1)
        {
            return Refused(
                $"{animate.Count} objects at once lowers {actor.Name}'s Animation of {rank} by "
                + $"{(animate.Count - 1) * rule.RankLostPerExtraObjectDice}d, which leaves nothing");
        }

        var abilities = rule.Abilities.Select(a => a.ToLowerInvariant()).ToList();
        var full = animate.FullRankTrait.Trim().ToLowerInvariant();

        if (!abilities.Contains(full, StringComparer.Ordinal))
        {
            return Refused(
                $"an animated being has {string.Join(", ", rule.Abilities)} and nothing else, so "
                + $"'{animate.FullRankTrait}' cannot be the Trait at the Power's rank");
        }

        var standing = state.Combatants.Values.Count(c =>
            string.Equals(c.Summoner, actor.Id, StringComparison.Ordinal)
            && !c.Defeated(_play.GetCombat("damage").Damage!.DefeatedAtHealth));

        if (standing > 0)
        {
            return Refused(
                $"{actor.Name} already has {standing} animated in this fight; dismissing them is not "
                + "modelled, so more cannot be added without guessing at the rank they would share");
        }

        if (ConditionForbids(state, actor.Id, physical: false, lines)) return state;

        var half = Rounding.Half(_play, effective);
        var traits = abilities.ToDictionary(
            a => a, a => string.Equals(a, full, StringComparison.Ordinal) ? effective : half,
            StringComparer.Ordinal);

        // The character rules' Health and Edge, over the three Abilities a being has: Health is the
        // larger half of Toughness with Might or with Willpower (none), and Edge is Perception (none)
        // plus the larger of Agility and Intellect (none).
        var health = Math.Max(
            Rounding.Half(_play, traits["toughness"] + traits["might"]),
            Rounding.Half(_play, traits["toughness"]));

        var edge = traits["agility"];
        var defences = CombatantFactory.DefencesAvailableTo(traits, _play);

        var made = state.Combatants.Values.Count(c => string.Equals(c.Summoner, actor.Id, StringComparison.Ordinal));
        var combatants = new Dictionary<string, Combatant>(state.Combatants, StringComparer.Ordinal);
        var ranges = new Dictionary<string, RangeBand>(state.Ranges, StringComparer.Ordinal);
        var edges = new Dictionary<string, int>(state.EffectiveEdge, StringComparer.Ordinal);
        var names = new List<string>();

        for (var n = made + 1; n <= made + animate.Count; n++)
        {
            var being = Combatant.Extra(
                    $"{actor.Id}~animated-{n}", $"{actor.Name}'s animated being {n}", edge, health,
                    traits, defences, actor.Side)
                .SummonedBy(actor.Id);

            // Each steps off the surface beside its maker: Close to them and to the others made
            // with it, and as far from everybody else as the maker is.
            foreach (var other in combatants.Keys)
            {
                ranges[EncounterState.PairKey(being.Id, other)] =
                    string.Equals(other, actor.Id, StringComparison.Ordinal) || !state.Combatants.ContainsKey(other)
                        ? RangeBand.Close
                        : state.RangeBetween(actor.Id, other);
            }

            combatants[being.Id] = being;
            edges[being.Id] = edge;
            names.Add(being.Name);
        }

        lines.Add(new LedgerLine(
            state.Page, actor.Id, entry.Id, entry.SourceRef,
            $"{actor.Name} animates {animate.Count} at an effective Animation of {effective} "
            + (animate.Count > 1
                ? $"({rank} less {(animate.Count - 1) * rule.RankLostPerExtraObjectDice}d for the objects past the first)"
                : $"(the Power's rank)")
            + $": {full} at {effective} and the other two at {half}, {health} Health and an Edge of "
            + $"{edge} each. They are {string.Join(", ", names)}, on {actor.Name}'s side, and act "
            + "from the next page. The Powers they should reasonably possess and the Structure limit "
            + "are not applied"));

        return state with { Combatants = combatants, Ranges = ranges, EffectiveEdge = edges };
    }

    private EncounterState ResolveSwapForm(EncounterState state, SwapForm swap, List<LedgerLine> lines)
    {
        var entry = _play.GetPowerEffect(AlternateFormId);
        var actor = state[swap.Actor];

        if (actor.PendingSwap is not { } pending)
        {
            return Refuse(state, actor.Id, entry.Id, entry.SourceRef, lines,
                $"{actor.Name} has no other form set up for this fight to change into");
        }

        if (actor.Defeated(_play.GetCombat("damage").Damage!.DefeatedAtHealth))
        {
            return Refuse(state, actor.Id, entry.Id, entry.SourceRef, lines,
                $"{actor.Name} is down and changes into nothing");
        }

        var changed = actor.SwappedInto(pending.Form, pending.DamageCarries);
        var edges = new Dictionary<string, int>(state.EffectiveEdge, StringComparer.Ordinal)
        {
            [actor.Id] = changed.Edge
        };

        lines.Add(new LedgerLine(
            state.Page, actor.Id, entry.Id, entry.SourceRef,
            $"{actor.Name} changes into {changed.Name}, taking no action to do it - the page does not "
            + $"say what changing costs. {changed.Name} keeps the one pool of Resolve ({changed.Resolve}: "
            + $"{entry.AlternateForm!.ResolveIs}) and "
            + (pending.DamageCarries
                ? $"the {actor.FullHealth - actor.CurrentHealth} damage taken, which the setup carries over"
                : "comes in on their own Health, which the setup keeps apart")
            + $", and is on {changed.CurrentHealth} of {changed.FullHealth} Health with an Edge of {changed.Edge}"));

        return state.With(changed) with { EffectiveEdge = edges };
    }

    /// <summary>
    /// p.21's one pool of Resolve across a character's forms: every form holds the lowest of
    /// theirs. For a setup that builds both forms from their own sheets.
    /// </summary>
    public static (Combatant Now, Combatant Other) SharingResolve(Combatant now, Combatant other)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(other);

        if (!now.HoldsResolve || !other.HoldsResolve) return (now, other);

        var lowest = Math.Min(now.Resolve, other.Resolve);
        return (now.WithResolve(lowest), other.WithResolve(lowest));
    }
}
