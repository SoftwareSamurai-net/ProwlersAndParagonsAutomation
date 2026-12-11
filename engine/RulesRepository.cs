using System.Text.Json;
using System.Text.Json.Serialization;
using ProwlersAndParagonsAutomation.Engine.Models;

namespace ProwlersAndParagonsAutomation.Engine;

/// <summary>
/// Loads and caches all rules data from the data/rules/ JSON files.
/// Each collection is loaded lazily on first access.
/// </summary>
public sealed class RulesRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private readonly IRulesSource _source;

    // Lazy backing fields
    private IReadOnlyList<TierModel>? _tiers;
    private IReadOnlyList<AbilityModel>? _abilities;
    private IReadOnlyList<TalentModel>? _talents;
    private IReadOnlyList<PowerModel>? _powers;
    private IReadOnlyList<ProModel>? _pros;
    private IReadOnlyList<ConModel>? _cons;
    private IReadOnlyList<FlawModel>? _flaws;
    private IReadOnlyList<PerkModel>? _perks;
    private IReadOnlyList<GearFeatureModel>? _gearFeatures;
    private IReadOnlyList<SourceModel>? _sources;
    private CreationRulesModel? _creationRules;
    private EquipmentDataModel? _equipment;
    private GadgetRulesFile? _gadgetRules;
    private VehicleRulesFile? _vehicleRules;
    private HeadquartersRulesFile? _headquartersRules;
    private GearCatalogue? _catalogue;
    private AssetCatalogue? _assets;
    private IReadOnlyList<ExtraModel>? _extras;

    // Lookup dictionaries (built on first use)
    private Dictionary<string, TierModel>? _tierMap;
    private Dictionary<string, AbilityModel>? _abilityMap;
    private Dictionary<string, TalentModel>? _talentMap;
    private Dictionary<string, PowerModel>? _powerMap;
    private Dictionary<string, ProModel>? _proMap;
    private Dictionary<string, ConModel>? _conMap;
    private Dictionary<string, FlawModel>? _flawMap;
    private Dictionary<string, PerkModel>? _perkMap;
    private Dictionary<string, GearFeatureModel>? _gearFeatureMap;
    private Dictionary<string, SourceModel>? _sourceMap;
    private Dictionary<string, ExtraModel>? _extraMap;

    /// <summary>
    /// Every rules file the engine loads. A host that fetches the data itself — a browser
    /// build, which has no filesystem — needs all of these before it can build a repository.
    /// </summary>
    public static IReadOnlyList<string> DataFileNames { get; } =
    [
        "tiers.json", "abilities.json", "talents.json", "powers.json",
        "pros.json", "cons.json", "flaws.json", "perks.json",
        "gear_features.json", "sources.json", "creation_rules.json",
        "gear.json", "gadgets.json", "vehicles.json", "headquarters.json",
        "npc_extras.json"
    ];

    /// <summary>Reads the rules from an arbitrary source — a directory, memory, anywhere.</summary>
    public RulesRepository(IRulesSource source) => _source = source;

    /// <summary>Reads the rules from a directory on disk.</summary>
    public RulesRepository(string dataRulesPath)
        : this(new FileSystemRulesSource(dataRulesPath)) { }

    /// <summary>
    /// Convenience factory: appends "data/rules" to the provided base path.
    /// Typically called with AppContext.BaseDirectory or the project root.
    /// </summary>
    public static RulesRepository FromBasePath(string basePath) =>
        new(Path.Combine(basePath, "data", "rules"));

    // ── Collections ───────────────────────────────────────────────────────

    public IReadOnlyList<TierModel> Tiers =>
        _tiers ??= Load<List<TierModel>>("tiers.json");

    public IReadOnlyList<AbilityModel> Abilities =>
        _abilities ??= Load<List<AbilityModel>>("abilities.json");

    public IReadOnlyList<TalentModel> Talents =>
        _talents ??= Load<List<TalentModel>>("talents.json");

    public IReadOnlyList<PowerModel> Powers =>
        _powers ??= Load<List<PowerModel>>("powers.json");

    public IReadOnlyList<ProModel> Pros =>
        _pros ??= Load<List<ProModel>>("pros.json");

    public IReadOnlyList<ConModel> Cons =>
        _cons ??= Load<List<ConModel>>("cons.json");

    public IReadOnlyList<FlawModel> Flaws =>
        _flaws ??= Load<List<FlawModel>>("flaws.json");

    public IReadOnlyList<PerkModel> Perks =>
        _perks ??= Load<List<PerkModel>>("perks.json");

    /// <summary>
    /// Custom features that can be bought for a piece of mundane gear (Ch.6, p.93). The
    /// gear itself is free; these are the only part of it that costs Hero Points.
    /// </summary>
    public IReadOnlyList<GearFeatureModel> GearFeatures =>
        _gearFeatures ??= Load<List<GearFeatureModel>>("gear_features.json");

    /// <summary>
    /// The six Sources (Ch.2, p.16). A Source says what a Trait is meant to be, and sets
    /// the default rank a rankless Power uses when Powers act on other Powers.
    /// </summary>
    public IReadOnlyList<SourceModel> Sources =>
        _sources ??= Load<List<SourceModel>>("sources.json");

    public CreationRulesModel CreationRules =>
        _creationRules ??= Load<CreationRulesModel>("creation_rules.json");

    /// <summary>
    /// Chapter 6's equipment, pp.88-93: the armour table, shields, the Weapon Features
    /// glossary, the three weapons tables and p.91's thirty-six mundane items.
    ///
    /// <para><b>One object rather than a list</b>, because the file is one — nine named blocks
    /// under a header, not a catalogue of one kind of thing. <see cref="GearCatalogue"/> is
    /// what flattens the three pickable tables into rows a host can offer.</para>
    /// </summary>
    public EquipmentDataModel Equipment =>
        _equipment ??= Load<EquipmentDataModel>("gear.json");

    /// <summary>
    /// <see cref="Equipment"/>'s three pickable tables as one flat list of rows.
    ///
    /// <para><b>It hangs off the repository rather than being registered separately</b>, unlike
    /// <c>ProConApplicability</c> and <c>SourceGrouping</c>. Those answer questions across several
    /// files and are a host's to wire up; this is one file's own contents in the shape every
    /// reader of them wants, so it belongs beside the collection it flattens — and four hosts do
    /// not each have to remember to build one.</para>
    /// </summary>
    public GearCatalogue Catalogue => _catalogue ??= new GearCatalogue(this);

    /// <summary>
    /// Chapter 6's Gadget rules, printed p.94: what a builder needs, how Complexity is chosen,
    /// and the pool of Hero Points a successful build hands out.
    ///
    /// <para><b>The one file in this repository whose arithmetic runs the other way.</b> Every
    /// other price charges Hero Points; a Gadget pays them out, at twice its Complexity, into a
    /// pool spent under the ordinary cost rules — see <see cref="CostCalculator.GadgetPool"/>.</para>
    /// </summary>
    public GadgetRulesFile Gadgets =>
        _gadgetRules ??= Load<GadgetRulesFile>("gadgets.json");

    /// <summary>
    /// Chapter 6's Vehicle rules, pp.94-100: the four characteristics and what each costs, the
    /// six stock vehicles, and the twenty-three features with their prices.
    ///
    /// <para><b>Every price below the Unique Vehicle Perk is in Vehicle Points, which are not
    /// Hero Points.</b> Adding one to a Hero Point total is a category error; the two meet only at
    /// the Perk, at twenty-five to one.</para>
    /// </summary>
    public VehicleRulesFile Vehicles =>
        _vehicleRules ??= Load<VehicleRulesFile>("vehicles.json");

    /// <summary>
    /// Chapter 6's Headquarters rules, pp.100-103: the Perk, the twenty-two base features, and
    /// the two features that carry mechanics of their own.
    ///
    /// <para><b>Base Points, and the same warning as above.</b> Three to a Hero Point of the
    /// Headquarters Perk, and every price under it is in the second currency.</para>
    /// </summary>
    public HeadquartersRulesFile Headquarters =>
        _headquartersRules ??= Load<HeadquartersRulesFile>("headquarters.json");

    /// <summary>
    /// The vehicle and base features, the stock vehicles and the gadget rules as flat, pickable
    /// rows — what <see cref="Catalogue"/> is for gear, for the other three files.
    ///
    /// <para><b>Same reason it hangs off the repository</b>: it is those files' own contents in
    /// the shape every reader of them wants, so four hosts do not each build one and disagree.</para>
    /// </summary>
    public AssetCatalogue Assets => _assets ??= new AssetCatalogue(this);

    /// <summary>
    /// Chapter 8's six Extras (pp.121-123): printed stat blocks for the people a GM did not
    /// build — Civilian, Cop, Cop Detective, Commando, Crime Lord, Mook. Each carries the
    /// book's own Edge, Health and Ability ranks rather than a tier's Hero Point budget, so
    /// nothing here is costed or validated — <c>npc/</c> hands one back as a stat block, not a
    /// build.
    /// </summary>
    public IReadOnlyList<ExtraModel> Extras =>
        _extras ??= Load<List<ExtraModel>>("npc_extras.json");

    public ExtraModel? GetExtra(string id) =>
        (_extraMap ??= Extras.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    // ── Lookups ───────────────────────────────────────────────────────────

    public TierModel? GetTier(string id) =>
        (_tierMap ??= Tiers.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public AbilityModel? GetAbility(string id) =>
        (_abilityMap ??= Abilities.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public TalentModel? GetTalent(string id) =>
        (_talentMap ??= Talents.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public PowerModel? GetPower(string id) =>
        (_powerMap ??= Powers.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public ProModel? GetPro(string id) =>
        (_proMap ??= Pros.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public ConModel? GetCon(string id) =>
        (_conMap ??= Cons.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public FlawModel? GetFlaw(string id) =>
        (_flawMap ??= Flaws.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public PerkModel? GetPerk(string id) =>
        (_perkMap ??= Perks.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public GearFeatureModel? GetGearFeature(string id) =>
        (_gearFeatureMap ??= GearFeatures.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public SourceModel? GetSource(string id) =>
        (_sourceMap ??= Sources.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    // ── Private helpers ───────────────────────────────────────────────────

    private T Load<T>(string fileName)
    {
        var json = _source.ReadAllText(fileName);
        return JsonSerializer.Deserialize<T>(json, JsonOptions)
               ?? throw new InvalidOperationException($"Failed to deserialize {fileName}.");
    }

}
