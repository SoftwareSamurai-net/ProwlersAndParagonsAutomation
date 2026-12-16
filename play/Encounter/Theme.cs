namespace ProwlersAndParagonsAutomation.Play.Encounter;

/// <summary>Which pool a purchase comes out of.</summary>
public enum SpendPool
{
    /// <summary>Ch.2 p.33's Luck dice.</summary>
    Luck,

    /// <summary>Resolve for a Hero, the GM's Adversity for an NPC (Ch.5 pp.84-85).</summary>
    Points
}

/// <summary>What a purchase is for.</summary>
public enum SpendUse
{
    /// <summary>More dice or a reroll on the buyer's own attack roll.</summary>
    Attack,

    /// <summary>More dice or a reroll on the buyer's own defence roll.</summary>
    Defence,

    /// <summary>p.76's instant recovery, and p.79's fatal-blow and dying-clock purchases.</summary>
    Recovery,

    /// <summary>p.73's seizing the initiative.</summary>
    Initiative,

    /// <summary>p.79's luring a dodged attack into somebody else.</summary>
    Lure
}

/// <summary>What a theme's move does with the turn.</summary>
public enum ThemeAction
{
    /// <summary>An attack with a named Trait or Power.</summary>
    Attack,

    /// <summary>Ch.2 p.22's Animation.</summary>
    Animate,

    /// <summary>p.76's breaking free of an effect.</summary>
    BreakFree,

    /// <summary>Holding the action.</summary>
    Hold
}

/// <summary>
/// One move in a theme, taken the first time it is legal and inside its pages.
/// </summary>
/// <param name="Do">What the move does.</param>
/// <param name="Trait">For an attack, the Trait or Power it is made with.</param>
/// <param name="AllOut">For an attack, all-out or not; null leaves it to the arithmetic.</param>
/// <param name="Area">For an attack, as an area attack or not; null leaves it to the arithmetic.</param>
/// <param name="Target">
/// For an attack, whom at: a combatant's id or name, or <c>weakest</c> or <c>strongest</c> by
/// Health left. Null leaves it to the arithmetic.
/// </param>
/// <param name="FromPage">The first page the move is made on; null for the first page there is.</param>
/// <param name="UntilPage">The last page the move is made on; null for no last page.</param>
/// <param name="UnlessTargetUnder">
/// For an attack that puts on a special effect, skip a target already under it.
/// </param>
/// <param name="Count">For an animation, how many beings.</param>
/// <param name="FullRankTrait">For an animation, which Ability is at the Power's rank.</param>
public sealed record ThemeMove(
    ThemeAction Do,
    string? Trait = null,
    bool? AllOut = null,
    bool? Area = null,
    string? Target = null,
    int? FromPage = null,
    int? UntilPage = null,
    bool UnlessTargetUnder = false,
    int Count = 1,
    string FullRankTrait = "might")
{
    /// <summary>Whether the move is made on this page.</summary>
    public bool OnPage(int page) => (FromPage is null || page >= FromPage) && (UntilPage is null || page <= UntilPage);
}

/// <summary>
/// How the GM says a character fights: the moves they reach for, in order, and the pools they
/// spend on what. The caller's word in full — the engine judges none of it.
/// </summary>
/// <param name="Moves">The moves, most preferred first.</param>
/// <param name="Spends">
/// For each pool named, the only uses this character spends it on; a pool not named is spent
/// wherever a purchase helps. An empty list is a pool never spent.
/// </param>
public sealed record Theme(
    IReadOnlyList<ThemeMove> Moves,
    IReadOnlyDictionary<SpendPool, IReadOnlySet<SpendUse>>? Spends = null)
{
    /// <summary>Whether this theme lets the character spend out of <paramref name="pool"/> on <paramref name="use"/>.</summary>
    public bool Allows(SpendPool pool, SpendUse use) =>
        Spends is null || !Spends.TryGetValue(pool, out var uses) || uses.Contains(use);
}
