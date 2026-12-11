namespace ProwlersAndParagonsAutomation.Npc;

/// <summary>The six Ability ranks on a stat block that was never built through a Hero Point budget.</summary>
public sealed record NpcStatBlockAbilities(
    int Agility, int Perception, int Intellect, int Toughness, int Might, int Willpower);

/// <summary>
/// What <see cref="NpcDesigner.DesignStatBlock"/> made: a printed or an ad-hoc stat block, never
/// a costed build. There is no Hero Point budget here and no <see cref="Engine.ValidationResult"/>
/// — an Extra and a Super Mook are not priced in the rulebook, so nothing in <c>npc/</c> prices
/// them either.
/// </summary>
/// <param name="Kind"><see cref="NpcDesigner.ExtraKind"/> or <see cref="NpcDesigner.MookKind"/>.</param>
/// <param name="Name">The sheet's name: the request's, or the Extra's printed name.</param>
/// <param name="Edge">The book's own figure for an Extra; the engine's ordinary Edge formula
/// applied to the Threat-derived Abilities for a Super Mook (an <c>interpretation</c> — see
/// <see cref="NpcDesigner.DesignStatBlock"/>'s doc comment).</param>
/// <param name="Health">As <see cref="Edge"/>.</param>
/// <param name="Abilities">The six Ability ranks the figures above were read from.</param>
/// <param name="Gear">The printed Gear line, split into its pieces. Empty for a Super Mook,
/// which the book gives none.</param>
/// <param name="Flaws">The printed Flaws line, or null where the entry prints "None". Always
/// null for a Super Mook.</param>
/// <param name="Specialties">A Super Mook's specialties: Power id to Trait rank. Empty for an
/// Extra.</param>
/// <param name="MinionThreat">The Threat rank this stat block uses when run as a Minion instead
/// (Ch.4 p.77) — the request's own <see cref="NpcRequest.Threat"/> for a Super Mook, the Extra's
/// printed figure otherwise.</param>
/// <param name="MinionThreatNote">The printed parenthetical beside <see cref="MinionThreat"/>,
/// e.g. "Shooters". Null where none is printed.</param>
/// <param name="Appearance">The request's Appearance line, carried through unchanged.</param>
/// <param name="Dropped">A requested specialty Power the rulebook does not have, with why.</param>
/// <param name="SourceRef">The page this stat block was read from, or built under.</param>
public sealed record NpcStatBlock(
    string Kind,
    string Name,
    int Edge,
    int Health,
    NpcStatBlockAbilities Abilities,
    IReadOnlyList<string> Gear,
    string? Flaws,
    IReadOnlyDictionary<string, int> Specialties,
    int MinionThreat,
    string? MinionThreatNote,
    string? Appearance,
    IReadOnlyList<string> Dropped,
    string SourceRef);
