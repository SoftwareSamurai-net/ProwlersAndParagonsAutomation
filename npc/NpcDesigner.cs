using ProwlersAndParagonsAutomation.Engine;
using ProwlersAndParagonsAutomation.Engine.Models;

namespace ProwlersAndParagonsAutomation.Npc;

/// <summary>What <see cref="NpcDesigner.Design"/> made, and the engine's own verdict on it.</summary>
/// <param name="Sheet">The character, ready for <c>build --from</c> or the app.</param>
/// <param name="Budget">The Hero Points it was designed to: the tier's, or a god-tier sheet's stated budget.</param>
/// <param name="Spent">What <see cref="CostCalculator.TotalCost"/> says it costs.</param>
/// <param name="Dropped">Requested Powers or Talents it could not use, each with the reason.</param>
/// <param name="Validation">What <see cref="CharacterValidator.Validate"/> says of it.</param>
/// <param name="IsGodTier">Designed past Iconic: the one error expected is the engine's overspend.</param>
public sealed record NpcDesign(
    CharacterSheet Sheet,
    int Budget,
    int Spent,
    IReadOnlyList<string> Dropped,
    ValidationResult Validation,
    bool IsGodTier)
{
    /// <summary>The engine's errors other than a god-tier sheet's expected overspend.</summary>
    public IEnumerable<ValidationIssue> UnexpectedErrors =>
        Validation.Errors.Where(e => !(IsGodTier && e.Code == NpcDesigner.OverBudget));

    /// <summary>Legal, or legal but for the overspend a god-tier sheet is designed to carry.</summary>
    public bool IsUsable => !UnexpectedErrors.Any();
}

/// <summary>
/// Designs a Foe's or a hero's sheet from an <see cref="NpcRequest"/>, spending the whole budget.
///
/// <para><b>It proposes one step at a time and the engine decides each one.</b> Every step is a
/// single rank on one Ability, Talent or Power; after it the sheet is costed by
/// <see cref="CostCalculator.TotalCost"/> and checked by <see cref="CharacterValidator.Validate"/>,
/// and a step that goes over budget or adds an error is taken back and that trait is done. Nothing
/// here knows a price or a cap: the Trait Cap, the package floor, a Power's baseline and the
/// rounding of half-point Powers all arrive as the engine's answers, so a rule changed in
/// <c>data/rules</c> changes what this designs without a line changed here.</para>
///
/// <para><b>Where the points go.</b> The package's floor first (every Ability and Talent at what
/// the Hero Package grants), the requested Powers at one rank each, one Flaw for a hero and two for
/// a Foe (a villain's Flaws are the players' handles, and a villain buys no Determination), then
/// rank by rank: about half of what is left to Powers, a third to Abilities and the rest to Talents,
/// whichever is furthest behind its share. Powers lead with the first one requested; Abilities lead
/// with Perception and Agility (Edge), Toughness (Health) and the Abilities the Powers lean on;
/// Talents lead with the requested ones. Each trait stops first at a soft ceiling below the cap,
/// so a sheet is rounded rather than one spike, and only when everything is at its ceiling does
/// the rest go up to the cap. Whatever the shares cannot place goes wherever one more rank still
/// fits, so <c>remaining</c> ends at zero unless no single rank anywhere costs little enough.</para>
/// </summary>
public sealed class NpcDesigner
{
    /// <summary>The engine's code for a sheet costing more than its tier.</summary>
    public const string OverBudget = "HP_BUDGET_EXCEEDED";

    /// <summary>The request's tier word for past Iconic.</summary>
    public const string GodTier = "god";

    /// <summary>A god-tier sheet's budget when the request gives none.</summary>
    public const int DefaultGodBudget = 250;

    /// <summary>The request's kind word for one of Chapter 8's six printed Extras.</summary>
    public const string ExtraKind = "extra";

    /// <summary>The request's kind word for Chapter 8 p.111's Super Mook rule.</summary>
    public const string MookKind = "mook";

    private const string GodTierBase = "iconic";
    private const string Package = "hero_package";
    private const string DefaultSource = "innate";

    private static readonly string[] FoeFlaws = ["hidden_agenda", "obligation", "enemy", "notoriety", "code", "quirk"];
    private static readonly string[] HeroFlaws = ["code", "obligation", "relationship", "alter_ego", "quirk"];

    /// <summary>Which Abilities each Power category leans on, beyond Edge's and Health's.</summary>
    private static readonly Dictionary<string, string[]> Leans = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Attack"] = ["might", "agility"],
        ["Combat"] = ["might", "agility"],
        ["Physical"] = ["might", "toughness"],
        ["Defense"] = ["toughness"],
        ["Transformation"] = ["toughness", "might"],
        ["Movement"] = ["agility"],
        ["Mental"] = ["willpower", "intellect"],
        ["Control"] = ["willpower", "intellect"],
        ["Support"] = ["willpower"],
        ["Special"] = ["willpower"],
        ["Sensory"] = ["perception", "intellect"],
        ["Stealth"] = ["agility", "perception"],
        ["Utility"] = ["intellect"]
    };

    private readonly RulesRepository _rules;
    private readonly CostCalculator _costs;
    private readonly CharacterValidator _validator;
    private readonly DerivedStatsCalculator _derived;

    /// <summary><paramref name="derived"/> is optional so existing callers that build a budgeted
    /// Foe or hero through <see cref="Design"/> need not supply one; a stat block built through
    /// <see cref="DesignStatBlock"/> reads Edge and Health off it.</summary>
    public NpcDesigner(RulesRepository rules, CostCalculator costs, CharacterValidator validator,
        DerivedStatsCalculator? derived = null)
    {
        _rules = rules;
        _costs = costs;
        _validator = validator;
        _derived = derived ?? new DerivedStatsCalculator(rules);
    }

    /// <summary><see cref="ExtraKind"/> or <see cref="MookKind"/>: a request for
    /// <see cref="DesignStatBlock"/> rather than for <see cref="Design"/>.</summary>
    public static bool IsStatBlockKind(string? kind) =>
        string.Equals(kind, ExtraKind, StringComparison.OrdinalIgnoreCase)
        || string.Equals(kind, MookKind, StringComparison.OrdinalIgnoreCase);

    /// <summary>Designs the sheet. Throws <see cref="ArgumentException"/> for a request it cannot start on.</summary>
    public NpcDesign Design(NpcRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var god = string.Equals(request.Tier, GodTier, StringComparison.OrdinalIgnoreCase);
        var tier = _rules.GetTier(god ? GodTierBase : request.Tier)
                   ?? throw new ArgumentException($"'{request.Tier}' is not a tier. The tiers are "
                       + string.Join(", ", _rules.Tiers.Select(t => t.Id)) + $", and '{GodTier}'.");
        var foe = !string.Equals(request.Kind, "hero", StringComparison.OrdinalIgnoreCase);
        if (foe && !string.Equals(request.Kind, "foe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"'{request.Kind}' is not a kind. An NPC sheet is a 'foe' or a 'hero'.");
        var budget = god ? request.Budget ?? DefaultGodBudget : tier.HeroPoints;
        if (budget < tier.HeroPoints)
            throw new ArgumentException($"A god-tier budget is past Iconic's {tier.HeroPoints}; {budget} is not.");
        var source = request.Source ?? DefaultSource;
        if (_rules.Sources.All(s => s.Id != source))
            throw new ArgumentException($"'{source}' is not a Source. The Sources are "
                + string.Join(", ", _rules.Sources.Select(s => s.Id)) + ".");

        var rng = new Random(request.Seed);
        var dropped = new List<string>();
        var package = _rules.CreationRules.OptionalPackages.First(p => p.Id == Package);
        var sheet = new CharacterSheet
        {
            Name = string.IsNullOrWhiteSpace(request.Name) ? "Unnamed NPC" : request.Name.Trim(),
            IsVillain = foe,
            UnlimitedBudget = god,
            SelectedTierId = tier.Id,
            SelectedPackageId = Package,
            Appearance = request.Appearance ?? ""
        };
        foreach (var a in _rules.Abilities) sheet.AbilityRanks[a.Id] = Math.Max(1, package.AbilitiesRank);
        foreach (var t in _rules.Talents) sheet.TalentRanks[t.Id] = Math.Max(1, package.TalentsRank);

        var flaws = (foe ? FoeFlaws : HeroFlaws).Where(id => _rules.Flaws.Any(f => f.Id == id))
                                                .OrderBy(_ => rng.Next()).Take(foe ? 2 : 1);
        foreach (var f in flaws) sheet.Flaws.Add(new SelectedFlaw(f));

        var baseline = Errors(sheet, god);
        bool Fits() => _costs.TotalCost(sheet) <= budget && !Errors(sheet, god).Except(baseline).Any();

        // The Powers, at their least: one rank, or bought once.
        var powers = new List<PowerModel>();
        foreach (var asked in request.Powers)
        {
            var model = FindPower(asked);
            if (model is null) { dropped.Add($"{asked}: not a Power in data/rules/powers.json"); continue; }
            if (powers.Contains(model)) continue;
            var pick = new SelectedPower(model.Id, Ranked(model) ? 1 : 0)
            {
                SourceId = source,
                CostVariantKey = model.CostVariants?.Keys.OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault()
            };
            sheet.SelectedPowers.Add(pick);
            if (Fits()) { powers.Add(model); continue; }
            sheet.SelectedPowers.Remove(pick);
            dropped.Add($"{model.Name}: the engine would not take it here ({Why(sheet, pick, budget)})");
        }

        var favoured = new List<string>();
        foreach (var asked in request.Talents)
        {
            var t = _rules.Talents.FirstOrDefault(x => Same(x.Id, asked) || Same(x.Name, asked));
            if (t is null) dropped.Add($"{asked}: not a Talent");
            else if (!favoured.Contains(t.Id)) favoured.Add(t.Id);
        }

        var cap = DerivedStatsCalculator.EffectiveTraitCap(sheet, tier) ?? tier.TraitCapRank;
        var leaning = Leaning(powers, foe);
        var steps = Steps(sheet, powers, favoured, leaning, cap, rng);

        // Rank by rank, the category furthest behind its share first; soft ceilings, then the cap.
        var left = budget - _costs.TotalCost(sheet);
        var share = new Dictionary<Bucket, double> { [Bucket.Power] = powers.Count > 0 ? 0.5 : 0, [Bucket.Ability] = 0.35, [Bucket.Talent] = 0.15 };
        var spent = share.Keys.ToDictionary(k => k, _ => 0);
        var done = new HashSet<Step>();
        foreach (var soft in new[] { true, false })
        {
            while (true)
            {
                var stepped = false;
                foreach (var bucket in share.Keys.Where(b => share[b] > 0)
                                                 .OrderBy(b => spent[b] / (share[b] * Math.Max(1, left)))
                                                 .Append(Bucket.Power).Append(Bucket.Ability).Append(Bucket.Talent).Distinct())
                {
                    foreach (var step in steps.Where(s => s.Bucket == bucket && !done.Contains(s))
                                              .OrderBy(s => s.Rank(sheet) / (double)s.Ceiling)
                                              .ThenBy(s => s.Order))
                    {
                        if (soft && step.Rank(sheet) >= step.Ceiling) continue;
                        var before = _costs.TotalCost(sheet);
                        step.Raise(sheet, +1);
                        if (Fits()) { spent[bucket] += _costs.TotalCost(sheet) - before; stepped = true; break; }
                        step.Raise(sheet, -1);
                        done.Add(step);
                    }
                    if (stepped) break;
                }
                if (!stepped) break;
            }
            done.Clear();
        }

        var validation = _validator.Validate(sheet);
        return new NpcDesign(sheet, budget, _costs.TotalCost(sheet), dropped, validation, god);
    }

    /// <summary>
    /// Designs an <see cref="ExtraKind"/> or <see cref="MookKind"/> stat block: Chapter 8's
    /// printed people (pp.121-123), or an ad-hoc Super Mook built from a Threat rank (p.111).
    /// Neither spends a Hero Point or carries a tier, so unlike <see cref="Design"/> nothing
    /// here calls <see cref="CostCalculator"/> or <see cref="CharacterValidator"/> — there is
    /// nothing in the rulebook to validate a stat block against.
    ///
    /// <para><b>A Super Mook's Edge and Health use the book's own ordinary formula, not a
    /// separate rule.</b> Ch.8 p.111 works one example — a 6d Threat rank "effectively 6d in
    /// most Traits" — for a specific fire-wielding villain who ends up with "9 Edge (splitting
    /// the difference between the Abilities used to calculate Edge) and 6 Health". That 9 is not
    /// a different formula: it is <see cref="DerivedStatsCalculator"/>'s ordinary Edge =
    /// Perception + max(Agility, Intellect), applied to a villain who has Perception as a weak
    /// Edge Ability at half the Threat rank (3) against Agility and Intellect at the full rank
    /// (6) — 3 + 6 = 9. A Super Mook with no weak Abilities named has every Ability at the full
    /// Threat rank, so the same formula answers 12 instead — a different set of Abilities, not a
    /// different formula. This method builds the ordinary six Abilities at the Threat rank (half,
    /// rounded up, for any named in <see cref="NpcRequest.WeakTraits"/>) and reads Edge and
    /// Health off them through <see cref="DerivedStatsCalculator"/>, the same formula every other
    /// sheet in this project uses.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentException">An unusable kind, Extra id, Threat rank or specialty.</exception>
    public NpcStatBlock DesignStatBlock(NpcRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Kind?.Trim().ToLowerInvariant() switch
        {
            ExtraKind => DesignExtra(request),
            MookKind => DesignMook(request),
            _ => throw new ArgumentException(
                $"'{request.Kind}' is not a stat-block kind. A stat block is '{ExtraKind}' or '{MookKind}'.")
        };
    }

    private NpcStatBlock DesignExtra(NpcRequest request)
    {
        var wanted = request.Extra ?? request.Name;
        if (string.IsNullOrWhiteSpace(wanted))
            throw new ArgumentException(
                $"A '{ExtraKind}' request needs 'extra': which of the six — "
                + string.Join(", ", _rules.Extras.Select(e => e.Id)) + ".");

        var model = _rules.Extras.FirstOrDefault(e => Same(e.Id, wanted) || Same(e.Name, wanted))
                    ?? throw new ArgumentException(
                        $"'{wanted}' is not an Extra. The Extras are "
                        + string.Join(", ", _rules.Extras.Select(e => e.Id)) + ".");

        var gear = model.Gear.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return new NpcStatBlock(
            Kind: ExtraKind,
            Name: string.IsNullOrWhiteSpace(request.Name) ? model.Name : request.Name.Trim(),
            Edge: model.Edge,
            Health: model.Health,
            Abilities: new NpcStatBlockAbilities(
                model.Abilities.Agility, model.Abilities.Perception, model.Abilities.Intellect,
                model.Abilities.Toughness, model.Abilities.Might, model.Abilities.Willpower),
            Gear: gear,
            Flaws: model.Flaws,
            Specialties: new Dictionary<string, int>(),
            MinionThreat: model.MinionThreat,
            MinionThreatNote: model.MinionThreatNote,
            Appearance: request.Appearance,
            Dropped: [],
            SourceRef: model.SourceRef);
    }

    private NpcStatBlock DesignMook(NpcRequest request)
    {
        if (request.Threat is not { } threat || threat < 1)
            throw new ArgumentException(
                $"A '{MookKind}' request needs 'threat': a Threat rank of at least 1 (Ch.8 p.111).");

        var half = (int)Math.Ceiling(threat / 2.0); // Halves round up, p.7's Glossary.
        var weak = request.WeakTraits.Select(Norm).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int Rank(string abilityId) => weak.Contains(Norm(abilityId)) ? half : threat;

        var abilities = new NpcStatBlockAbilities(
            Agility: Rank("agility"), Perception: Rank("perception"), Intellect: Rank("intellect"),
            Toughness: Rank("toughness"), Might: Rank("might"), Willpower: Rank("willpower"));

        var sheet = new CharacterSheet { Name = request.Name };
        sheet.AbilityRanks["agility"] = abilities.Agility;
        sheet.AbilityRanks["perception"] = abilities.Perception;
        sheet.AbilityRanks["intellect"] = abilities.Intellect;
        sheet.AbilityRanks["toughness"] = abilities.Toughness;
        sheet.AbilityRanks["might"] = abilities.Might;
        sheet.AbilityRanks["willpower"] = abilities.Willpower;

        var dropped = new List<string>();
        var specialties = new Dictionary<string, int>();
        var specialtyRank = request.SpecialtyRank ?? threat;
        foreach (var asked in request.Powers)
        {
            var model = FindPower(asked);
            if (model is null) { dropped.Add($"{asked}: not a Power in data/rules/powers.json"); continue; }
            specialties[model.Id] = specialtyRank;
        }

        return new NpcStatBlock(
            Kind: MookKind,
            Name: string.IsNullOrWhiteSpace(request.Name) ? "Super Mook" : request.Name.Trim(),
            Edge: _derived.CalculateEdge(sheet),
            Health: _derived.CalculateHealth(sheet),
            Abilities: abilities,
            Gear: [],
            Flaws: null,
            Specialties: specialties,
            MinionThreat: threat,
            MinionThreatNote: null,
            Appearance: request.Appearance,
            Dropped: dropped,
            SourceRef: "Ultimate Edition, Ch.8 Friends and Foes, p.111");
    }

    private enum Bucket { Power, Ability, Talent }

    /// <summary>One rank on one trait: how to read it, raise it and lower it, and where it stops softly.</summary>
    private sealed record Step(Bucket Bucket, string Id, int Ceiling, int Order)
    {
        public int Rank(CharacterSheet s) => Bucket switch
        {
            Bucket.Ability => s.GetAbilityRank(Id),
            Bucket.Talent => s.GetTalentRank(Id),
            _ => s.GetPower(Id)?.PurchasedRanks ?? 0
        };

        public void Raise(CharacterSheet s, int by)
        {
            switch (Bucket)
            {
                case Bucket.Ability: s.AbilityRanks[Id] += by; break;
                case Bucket.Talent: s.TalentRanks[Id] += by; break;
                default:
                    var i = s.SelectedPowers.FindIndex(p => p.PowerId == Id);
                    s.SelectedPowers[i] = s.SelectedPowers[i] with { PurchasedRanks = s.SelectedPowers[i].PurchasedRanks + by };
                    break;
            }
        }
    }

    private List<Step> Steps(CharacterSheet sheet, List<PowerModel> powers, List<string> favoured,
                             List<string> leaning, int cap, Random rng)
    {
        var steps = new List<Step>();
        var order = 0;
        // The first Power that takes ranks leads, at the cap; one bought once (Buff) has no rank to lead with.
        var ranked = powers.Where(Ranked).ToList();
        for (var i = 0; i < ranked.Count; i++)
            steps.Add(new Step(Bucket.Power, ranked[i].Id, i == 0 ? cap : Math.Max(2, cap * 3 / 4), order++));
        foreach (var a in _rules.Abilities.OrderBy(a => leaning.IndexOf(a.Id) is var i and >= 0 ? i : 99).ThenBy(_ => rng.Next()))
        {
            var lead = leaning.IndexOf(a.Id);
            var ceiling = lead is >= 0 and < 3 ? cap : lead >= 0 ? Math.Max(2, cap * 3 / 4) : Math.Max(2, cap / 2);
            steps.Add(new Step(Bucket.Ability, a.Id, ceiling, order++));
        }
        foreach (var t in _rules.Talents.OrderBy(t => favoured.IndexOf(t.Id) is var i and >= 0 ? i : 99).ThenBy(_ => rng.Next()))
            steps.Add(new Step(Bucket.Talent, t.Id,
                favoured.Contains(t.Id) ? Math.Max(2, cap * 3 / 4) : Math.Max(sheet.GetTalentRank(t.Id) + 1, cap / 3), order++));
        return steps;
    }

    /// <summary>Edge's two Abilities and Toughness first, then what the Powers lean on, in the order they were asked for.</summary>
    private static List<string> Leaning(List<PowerModel> powers, bool foe)
    {
        var lean = new List<string> { "perception", "agility", "toughness" };
        if (!foe) lean = ["agility", "perception", "toughness"];
        var fromPowers = powers.SelectMany(p => Leans.TryGetValue(p.Category, out var l) ? l : []).Distinct().ToList();
        if (fromPowers.Count > 0) lean.Insert(1, fromPowers[0]);
        foreach (var a in fromPowers) if (!lean.Contains(a)) lean.Add(a);
        return lean.Distinct().ToList();
    }

    private static bool Ranked(PowerModel p) =>
        p.CostType is "per_rank" or "per_rank_variable" && p.MaxRank is not 0;

    private PowerModel? FindPower(string asked) =>
        _rules.Powers.FirstOrDefault(p => Same(p.Id, asked)) ?? _rules.Powers.FirstOrDefault(p => Same(p.Name, asked));

    private static bool Same(string a, string b) =>
        string.Equals(Norm(a), Norm(b), StringComparison.OrdinalIgnoreCase);

    private static string Norm(string s) => s.Trim().Replace('_', ' ').Replace('-', ' ');

    /// <summary>The engine's errors, as code and subject, less the overspend a god-tier sheet is designed to carry.</summary>
    private HashSet<string> Errors(CharacterSheet sheet, bool god) =>
        _validator.Validate(sheet).Errors.Where(e => !(god && e.Code == OverBudget))
                  .Select(e => $"{e.Code}|{e.SubjectId}").ToHashSet();

    private string Why(CharacterSheet sheet, SelectedPower pick, int budget)
    {
        sheet.SelectedPowers.Add(pick);
        try
        {
            if (_costs.TotalCost(sheet) > budget) return "over budget";
            return string.Join("; ", _validator.Validate(sheet).Errors.Select(e => e.Code).Distinct()) is { Length: > 0 } why ? why : "no reason given";
        }
        finally { sheet.SelectedPowers.Remove(pick); }
    }
}
