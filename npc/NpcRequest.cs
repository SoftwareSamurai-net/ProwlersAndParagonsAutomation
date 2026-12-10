namespace ProwlersAndParagonsAutomation.Npc;

/// <summary>
/// What an NPC is asked for: setting-free, so the census person behind it, the district and the
/// campaign never enter this repository. The caller decides who they are; <see cref="NpcDesigner"/>
/// decides how the points are spent; the engine decides whether that is legal.
/// </summary>
public sealed record NpcRequest
{
    /// <summary>The sheet's name.</summary>
    public string Name { get; init; } = "";

    /// <summary><c>foe</c> (a villain sheet: <see cref="Engine.CharacterSheet.IsVillain"/>) or <c>hero</c>.</summary>
    public string Kind { get; init; } = "foe";

    /// <summary>
    /// A tier id from <c>data/rules/tiers.json</c>, or <c>god</c>: Iconic's Trait Cap with a budget past
    /// Iconic's 200 (<see cref="Budget"/>, 250 if none is given), marked
    /// <see cref="Engine.CharacterSheet.UnlimitedBudget"/>. The engine has no tier past Iconic and still
    /// reports the overspend; a god-tier sheet is legal in every other respect.
    /// </summary>
    public string Tier { get; init; } = "standard";

    /// <summary>The Hero Points of a <c>god</c> sheet. Ignored for any real tier, whose budget is its own.</summary>
    public int? Budget { get; init; }

    /// <summary>Makes the design repeatable: the same request and seed give the same sheet.</summary>
    public int Seed { get; init; }

    /// <summary>Powers to build around, by id or name, most important first. One the budget cannot carry is dropped and said so.</summary>
    public IReadOnlyList<string> Powers { get; init; } = [];

    /// <summary>Talents their life leans on, by id or name (a nurse's Medicine): bought above the rest.</summary>
    public IReadOnlyList<string> Talents { get; init; } = [];

    /// <summary>The Source every Power is bought from: an id from <c>data/rules/sources.json</c>. <c>innate</c> if none.</summary>
    public string? Source { get; init; }

    /// <summary>Free text for the sheet's Appearance line: who the person is, in the caller's words.</summary>
    public string? Appearance { get; init; }
}
