namespace ProwlersAndParagonsAutomation.Play.Encounter;

/// <summary>
/// What p.76's three special effects do to the character under them, read off each Power's own
/// page in Chapter 2 (<c>power_effects.json</c>), and when one runs out.
///
/// <para><b>Chapter 4 says how long an effect lasts and never what it does.</b> Until this file an
/// effect was a clock and a possible defeat and nothing else: a stunned character kept attacking,
/// and an ensnared one kept dodging. The Power's page is the only place that prints what it does,
/// and these are the three readings this engine can apply:</para>
/// <list type="bullet">
///   <item><b>Stun</b> — "takes them out of the action": no action at all except breaking free,
///   and no active defence (p.75's "otherwise unable to actively defend yourself").</item>
///   <item><b>Ensnare</b> — "prevents them from taking physical actions": no attack on a physical
///   row, no move, grapple, toss or first aid; a Mental Power attack and holding an action are
///   still open. Read as immobilized, so no active defence (p.75).</item>
///   <item><b>Mind Control</b> — "do what you wish": the controller's choice, which nothing here
///   makes, so the narrow reading — no action of the target's own except breaking free. Active
///   defences are left alone.</item>
/// </list>
/// <para>An effect by any other name is a clock and nothing else, as before: Chapter 4 names only
/// these three as sources of a special effect.</para>
/// </summary>
public sealed partial class Encounter
{
    /// <summary>How much of what a character might do an effect takes away.</summary>
    public enum ConditionReach
    {
        /// <summary>Everything but breaking free.</summary>
        Everything,

        /// <summary>Every physical action.</summary>
        Physical
    }

    /// <summary>
    /// The <c>power_effects.json</c> entry an effect's printed name answers to, with what it takes
    /// away and whether it takes active defences — or null for a name Chapter 4 does not give.
    /// </summary>
    private static (string Id, ConditionReach Reach, bool NoActiveDefence)? ConditionOf(string effectName) =>
        effectName.Trim().ToLowerInvariant().Replace(' ', '_') switch
        {
            "stun" => ("stun", ConditionReach.Everything, true),
            "ensnare" => ("ensnare", ConditionReach.Physical, true),
            "mind_control" => ("mind_control", ConditionReach.Everything, false),
            _ => null
        };

    /// <summary>
    /// What an effect by this printed name takes away, or null where it takes nothing — for a
    /// policy that wants to know what an effect it might inflict would buy.
    /// </summary>
    public static ConditionReach? ConditionReachOf(string effectName)
    {
        ArgumentNullException.ThrowIfNull(effectName);
        return ConditionOf(effectName)?.Reach;
    }

    /// <summary>
    /// Whether an effect on this character takes away the action they asked for, refused on the
    /// ledger citing the Power's own page where it does.
    /// </summary>
    /// <param name="physical">Whether the action is a physical one — what Ensnare takes.</param>
    private bool ConditionForbids(
        EncounterState state, string actorId, bool physical, List<LedgerLine> lines)
    {
        if (AwaitsOrders(state, actorId, lines)) return true;

        foreach (var effect in state.Effects.Where(e => string.Equals(e.Target, actorId, StringComparison.Ordinal)))
        {
            if (ConditionOf(effect.Name) is not { } condition) continue;
            if (condition.Reach == ConditionReach.Physical && !physical) continue;

            var entry = _play.GetPowerEffect(condition.Id);
            var actor = state[actorId];
            var source = state.Combatants.TryGetValue(effect.Source, out var by) ? by.Name : effect.Source;

            var what = condition.Reach == ConditionReach.Physical
                ? $"which {entry.Condition!.WhatItDoes}, and this is one"
                : condition.Id == "mind_control"
                    ? $"so {source} decides what they do (\"{entry.Condition!.WhatItDoes}\") — nothing "
                      + "here chooses for the controller, so they take no action of their own but "
                      + "trying to break free"
                    : $"which {entry.Condition!.WhatItDoes}: nothing is open to them but trying to break free";

            Refuse(state, actorId, entry.Id, entry.SourceRef, lines,
                $"{actor.Name} is under {source}'s {effect.Name}, {what}");

            return true;
        }

        return false;
    }

    /// <summary>
    /// Whether an effect on the target takes their active defences, with the line that says so.
    /// p.75 lists the immobilized and those "otherwise unable to actively defend yourself"; Stun
    /// and Ensnare are read as those, Mind Control is not.
    /// </summary>
    private bool ConditionTakesActiveDefences(EncounterState state, Combatant target, List<LedgerLine> lines)
    {
        foreach (var effect in state.Effects.Where(e => string.Equals(e.Target, target.Id, StringComparison.Ordinal)))
        {
            if (ConditionOf(effect.Name) is not { NoActiveDefence: true } condition) continue;

            var defences = _play.GetCombat("active_and_passive_defenses");
            var entry = _play.GetPowerEffect(condition.Id);
            var unusable = defences.Defenses!.ActiveUnusableWhen;
            var state75 = condition.Id == "ensnare" ? unusable[0] : unusable[^1];

            lines.Add(new LedgerLine(
                state.Page, target.Id, entry.Id, entry.SourceRef,
                $"{target.Name} is under {effect.Name}, which {entry.Condition!.WhatItDoes} — read as "
                + $"{state75}, which p.75 lists among the states that take an active defence away"));

            return true;
        }

        return false;
    }

    /// <summary>
    /// p.76's clock: a page comes off every effect this character is the source of at the end of
    /// their turn, unless it was put on during this page — "expire[s] at the end of your turn to
    /// act on that page". See <see cref="SpecialEffect.StartedOnPage"/>.
    /// </summary>
    private EncounterState TickTheEffectsOf(EncounterState state, string sourceId, List<LedgerLine> lines)
    {
        if (!state.Effects.Any(e => string.Equals(e.Source, sourceId, StringComparison.Ordinal))) return state;

        var entry = _play.GetCombat("special_effects");
        var effects = new List<SpecialEffect>();

        foreach (var effect in state.Effects)
        {
            if (!string.Equals(effect.Source, sourceId, StringComparison.Ordinal)
                || effect.KeptScenes > 0
                || effect.StartedOnPage >= state.Page)
            {
                effects.Add(effect);
                continue;
            }

            var remaining = effect.RemainingPages - 1;

            if (remaining <= 0)
            {
                lines.Add(new LedgerLine(
                    state.Page, effect.Target, entry.Id, entry.SourceRef,
                    $"{effect.Name} on {state[effect.Target].Name} runs out at the end of "
                    + $"{state[sourceId].Name}'s turn — it expires at {entry.SpecialEffect!.ExpiresAt}"));

                continue;
            }

            effects.Add(effect with { RemainingPages = remaining });
        }

        return state with { Effects = effects };
    }
}
