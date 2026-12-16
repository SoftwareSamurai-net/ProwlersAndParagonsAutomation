using ProwlersAndParagonsAutomation.Play.Rules;

namespace ProwlersAndParagonsAutomation.Play.Encounter;

/// <summary>
/// <b>Each character fights the way the GM says they do.</b> A combatant's <see cref="Theme"/> is an
/// ordered list of moves and the pools they spend on what; this style takes the first move that is
/// legal on this page and plays <see cref="Considered"/> wherever the theme is silent.
///
/// <para><b>It is not the refused <c>narrative</c> style.</b> That one asks the engine to judge what
/// befits a Villain and to make their Flaws bite, and a seed can do neither. Here the GM has written
/// the theme into the fight's setup, the way <see cref="Combatant.Size"/> and
/// <see cref="Combatant.Invisible"/> are written: the policy follows the words and judges nothing.
/// Flaws still do not bite.</para>
///
/// <para><b>Following a move.</b> An attack move is the attack form with that Trait or Power among
/// every form <see cref="Considered"/> would weigh; where the move leaves all-out, area or the target
/// open, the arithmetic picks among the forms that fit it. An animation move is made if the engine
/// would make it. A move the engine would refuse, or one outside its pages, is passed over for the
/// next. When none is left, the arithmetic decides.</para>
///
/// <para><b>Spending.</b> A pool the theme names is spent only on the uses it lists, and spent there
/// as <see cref="Considered"/> spends: wherever a purchase helps. A pool it does not name is spent
/// everywhere.</para>
/// </summary>
public class Thematic : Considered
{
    /// <param name="play">The play rules.</param>
    /// <param name="targeting">Which opponent wins a tie between two equally good choices.</param>
    public Thematic(PlayRulesRepository play, Targeting targeting = Targeting.Weakest)
        : base(play, targeting) { }

    /// <inheritdoc/>
    public override PlayStyle Style => PlayStyle.Thematic;

    /// <inheritdoc/>
    public override string Note =>
        "each combatant follows the theme the fight's setup writes for them - moves in order, each "
        + "the first time it is legal, and the pools they spend on - and plays considered wherever "
        + "the theme is silent; the GM wrote the theme, the engine judges none of it, and Flaws do "
        + "not bite. With no theme written this is considered";

    /// <summary>Whether this combatant plays to their theme now.</summary>
    protected virtual bool PlaysToTheme(EncounterState state, Combatant actor) => actor.Theme is not null;

    /// <inheritdoc/>
    public override Intent Choose(EncounterState state, Combatant actor)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(actor);

        if (!PlaysToTheme(state, actor)) return base.Choose(state, actor);

        var options = Options(state, actor).ToList();

        foreach (var move in actor.Theme!.Moves)
        {
            if (!move.OnPage(state.Page)) continue;

            if (Follow(state, actor, move, options) is { } intent) return intent;
        }

        return base.Choose(state, actor);
    }

    private Intent? Follow(EncounterState state, Combatant actor, ThemeMove move, List<(Intent Intent, double Score)> options)
    {
        switch (move.Do)
        {
            case ThemeAction.Attack:
                Intent? pick = null;
                var top = double.NegativeInfinity;

                foreach (var (intent, score) in options)
                {
                    if (intent is not Attack attack || !Fits(state, actor, move, attack)) continue;
                    if (score <= top + 1e-9) continue;

                    pick = intent;
                    top = score;
                }

                return pick;

            case ThemeAction.Animate:
                var animate = new Animate(actor.Id, move.Count, move.FullRankTrait.ToLowerInvariant());
                return double.IsNegativeInfinity(AnimationScore(state, actor, animate)) ? null : animate;

            case ThemeAction.BreakFree:
                return Fallback(state, actor) is BreakFree free ? free : null;

            case ThemeAction.Hold:
                return new Hold(actor.Id);

            default:
                return null;
        }
    }

    private static bool Fits(EncounterState state, Combatant actor, ThemeMove move, Attack attack)
    {
        if (!string.Equals(attack.TraitId, move.Trait, StringComparison.OrdinalIgnoreCase)) return false;
        if (move.AllOut is { } allOut && attack.AllOut != allOut) return false;
        if (move.Area is { } area && attack.Area != area) return false;

        var target = state[attack.Target];

        if (move.UnlessTargetUnder && attack.Effect is { } effect
            && state.Effects.Any(e =>
                string.Equals(e.Target, target.Id, StringComparison.Ordinal)
                && string.Equals(e.Name, effect, StringComparison.Ordinal)))
        {
            return false;
        }

        if (move.Target is not { Length: > 0 } wanted) return true;

        var enemies = Enemies(state, actor);

        return wanted.ToLowerInvariant() switch
        {
            "weakest" => target.CurrentHealth == enemies.Min(e => e.CurrentHealth),
            "strongest" => target.CurrentHealth == enemies.Max(e => e.CurrentHealth),
            _ => string.Equals(target.Id, wanted, StringComparison.Ordinal)
                 || string.Equals(target.Name, wanted, StringComparison.OrdinalIgnoreCase)
        };
    }

    /// <inheritdoc/>
    protected override bool Allows(EncounterState state, Combatant who, SpendPool pool, SpendUse use) =>
        !PlaysToTheme(state, who) || who.Theme!.Allows(pool, use);
}

/// <summary>
/// <b>The GM plays to theme while winning and to the arithmetic while losing.</b>
/// <see cref="Thematic"/> for everybody, except that the GM's side — every side with no Hero on it —
/// plays <see cref="Considered"/> while it is behind.
///
/// <para><b>Ahead and behind.</b> Each side's standing is the Health it has left as a share of the
/// Health it has in all: for each combatant, current Health less the longest special effect on
/// them (p.76 defeats a character when an effect's pages reach their Health), nothing for one out
/// of the fight, over full Health. A Minion group counts its full Health while any member stands.
/// The GM's side is ahead while its share is at least the Heroes' — a tie is ahead — and behind
/// otherwise. The Heroes play to their themes throughout, so this and <see cref="Thematic"/>
/// differ only by the GM's switch.</para>
/// </summary>
public sealed class Hybrid : Thematic
{
    /// <param name="play">The play rules.</param>
    /// <param name="targeting">Which opponent wins a tie between two equally good choices.</param>
    public Hybrid(PlayRulesRepository play, Targeting targeting = Targeting.Weakest)
        : base(play, targeting) { }

    /// <inheritdoc/>
    public override PlayStyle Style => PlayStyle.Hybrid;

    /// <inheritdoc/>
    public override string Note =>
        "thematic, except that the GM's side plays considered while it is behind: each side's "
        + "standing is its Health left, less the longest special effect on each combatant, as a "
        + "share of its full Health, and the GM's side is ahead while its share is at least the "
        + "Heroes' (a tie is ahead). The Heroes play to their themes throughout";

    /// <inheritdoc/>
    protected override bool PlaysToTheme(EncounterState state, Combatant actor) =>
        base.PlaysToTheme(state, actor) && (!IsGmSide(state, actor.Side) || GmSideAhead(state));

    /// <summary>Whether a side is the GM's: no Hero on it.</summary>
    public static bool IsGmSide(EncounterState state, string side)
    {
        ArgumentNullException.ThrowIfNull(state);

        return !state.Combatants.Values.Any(c =>
            c.Kind == CombatantKind.Hero && string.Equals(c.Side, side, StringComparison.Ordinal));
    }

    /// <summary>Whether the GM's side is ahead, as the class's remarks define it.</summary>
    public static bool GmSideAhead(EncounterState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var gm = new List<Combatant>();
        var heroes = new List<Combatant>();

        foreach (var c in state.Combatants.Values)
            (IsGmSide(state, c.Side) ? gm : heroes).Add(c);

        return Standing(state, gm) >= Standing(state, heroes) - 1e-9;
    }

    /// <summary>A set of combatants' Health left, less effects, as a share of their full Health.</summary>
    public static double Standing(EncounterState state, IReadOnlyCollection<Combatant> side)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(side);

        double left = 0, full = 0;

        foreach (var c in side)
        {
            var whole = Math.Max(1, c.FullHealth);
            full += whole;

            if (!state.StillFighting(c, 0)) continue;

            if (c.Kind == CombatantKind.MinionGroup)
            {
                left += c.GroupSize > 0 ? whole : 0;
                continue;
            }

            var held = state.Effects
                .Where(e => string.Equals(e.Target, c.Id, StringComparison.Ordinal))
                .Select(e => e.RemainingPages)
                .DefaultIfEmpty(0)
                .Max();

            left += Math.Clamp(c.CurrentHealth - held, 0, whole);
        }

        return full == 0 ? 0 : left / full;
    }
}
