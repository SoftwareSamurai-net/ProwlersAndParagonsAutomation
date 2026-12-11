using System.Text.Json.Serialization;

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

    /// <summary>
    /// <c>foe</c> (a villain sheet: <see cref="Engine.CharacterSheet.IsVillain"/>), <c>hero</c>,
    /// or one of two stat-block kinds that spend no Hero Points and carry no tier:
    /// <c>extra</c> (<see cref="Extra"/> names one of Chapter 8's six Extras, pp.121-123) and
    /// <c>mook</c> (<see cref="Threat"/> and <see cref="Powers"/> build a Super Mook, Ch.8
    /// p.111). <see cref="NpcDesigner.IsStatBlockKind"/> tells the two families apart.
    /// </summary>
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

    // ── Stat-block kinds only (kind "extra" or "mook") ───────────────────────────────────

    /// <summary>
    /// Which Extra, for kind <c>extra</c>: an id or name from <c>data/rules/npc_extras.json</c>
    /// (civilian, cop, detective, commando, crime_lord, mook — Ch.8 pp.121-123). Falls back to
    /// <see cref="Name"/> when this is unset, so <c>{"kind":"extra","name":"Cop"}</c> works too.
    /// </summary>
    public string? Extra { get; init; }

    /// <summary>
    /// The Threat rank, for kind <c>mook</c> (Ch.8 p.111's Super Mook rule): used for every
    /// Ability except those named in <see cref="WeakTraits"/>, which get half, rounded up.
    /// </summary>
    public int? Threat { get; init; }

    /// <summary>
    /// Ability ids the Super Mook "isn't supposed to be good at" (Ch.8 p.111): half the Threat
    /// rank, rounded up, rather than the whole of it. Empty means every Ability is at the full
    /// Threat rank.
    ///
    /// <para>Named on the wire as <c>weak_traits</c>, like every other rules-data field in this
    /// project — the rest of this record's fields are one word and read case-insensitively, but
    /// a second word needs its own spelling pinned rather than left to whichever casing a caller
    /// happens to send.</para>
    /// </summary>
    [JsonPropertyName("weak_traits")]
    public IReadOnlyList<string> WeakTraits { get; init; } = [];

    /// <summary>
    /// Overrides a Super Mook specialty's Trait rank (<see cref="Powers"/> names which); the
    /// Threat rank itself if unset, per the book's example. Named <c>specialty_rank</c> on the
    /// wire, for the reason <see cref="WeakTraits"/>'s doc comment gives.
    /// </summary>
    [JsonPropertyName("specialty_rank")]
    public int? SpecialtyRank { get; init; }
}
