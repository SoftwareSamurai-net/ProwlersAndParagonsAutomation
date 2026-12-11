namespace ProwlersAndParagonsAutomation.Engine.Models;

/// <summary>
/// One Ability rank on an <see cref="ExtraModel"/>'s printed stat block.
/// </summary>
public record ExtraAbilities
{
    public int Agility { get; init; }
    public int Perception { get; init; }
    public int Intellect { get; init; }
    public int Toughness { get; init; }
    public int Might { get; init; }
    public int Willpower { get; init; }
}

/// <summary>
/// One of Chapter 8's six Extras (pp.121-123): a stock stat block for an ordinary person the
/// GM did not build, printed whole rather than assembled from a tier's Hero Point budget.
///
/// <para><b>This is not a costed character.</b> An Extra has no tier, no Hero Points spent and
/// no <see cref="CharacterValidator"/> verdict; its Edge and Health are the book's own printed
/// figures, not <see cref="DerivedStatsCalculator"/>'s. <c>npc/</c> hands one back as a stat
/// block, the same shape a GM would copy off the page, rather than running it through the
/// engine that prices a built character.</para>
/// </summary>
public record ExtraModel
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";

    public int Edge { get; init; }
    public int Health { get; init; }

    public ExtraAbilities Abilities { get; init; } = new();

    /// <summary>The printed Gear line, free text exactly as Ch.6 treats mundane gear.</summary>
    public string Gear { get; init; } = "";

    /// <summary>The printed Flaws line. Null where the entry prints "None".</summary>
    public string? Flaws { get; init; }

    /// <summary>The Threat rank this Extra uses when run as a Minion instead (Ch.4 p.77).</summary>
    public int MinionThreat { get; init; }

    /// <summary>
    /// The printed parenthetical beside the Minion Threat rank, e.g. "Shooters" — which group
    /// of the Attack and Defense table (Ch.4 p.75) this Extra rolls from as a group. Null where
    /// the entry prints none.
    /// </summary>
    public string? MinionThreatNote { get; init; }

    public IReadOnlyList<string> VerifiedFields { get; init; } = [];
    public string SourceRef { get; init; } = "";
}
