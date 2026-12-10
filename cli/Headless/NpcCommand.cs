using System.Text.Json;
using System.Text.Json.Nodes;
using ProwlersAndParagonsAutomation.Engine;
using ProwlersAndParagonsAutomation.Npc;

namespace ProwlersAndParagonsAutomation.Cli.Headless;

/// <summary>
/// <c>npc --from request.json</c>: designs a Foe's or a hero's whole sheet with
/// <see cref="NpcDesigner"/> and reports it in the shape <c>build</c> uses, sheet included, so the
/// caller can save it, build it, or push it. Asks nothing and reads no terminal.
///
/// <para>Like <c>build</c>, nothing here computes a Hero Point: the designer proposes and the engine
/// prices and judges every step. The report's figures are the engine's.</para>
/// </summary>
public sealed class NpcCommand
{
    public const int Ok = BuildCommand.Ok;
    public const int CharacterIllegal = BuildCommand.CharacterIllegal;
    public const int InputUnusable = BuildCommand.InputUnusable;
    public const string Verb = "npc";

    private static readonly JsonSerializerOptions Formatting = new() { WriteIndented = true };

    private static readonly JsonSerializerOptions RequestOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
    };

    private readonly NpcDesigner _designer;
    private readonly DerivedStatsCalculator _derived;
    private readonly RulesRepository _rules;

    public NpcCommand(RulesRepository rules, CostCalculator costs, DerivedStatsCalculator derived, CharacterValidator validator)
    {
        _rules = rules;
        _derived = derived;
        _designer = new NpcDesigner(rules, costs, validator);
    }

    public static string Usage =>
        $"""
         Usage: dotnet run -- {Verb} --from <request.json> [--seed <n>]

         Designs a Foe's or a hero's whole sheet and reports it, every Hero Point of the tier
         spent and every figure the engine's. The request is JSON:

           {"{"}"name": "Nicole James", "kind": "foe", "tier": "legendary", "seed": 7,
            "powers": ["Cloud Minds", "Lightning Reflexes"], "talents": ["charm"],
            "source": "innate", "appearance": "50, an advertising sales agent"{"}"}

           kind      foe (a villain sheet) or hero.
           tier      a tier id (street_level, low_level, standard, high_level, legendary,
                     iconic) or god: Iconic's Trait Cap with a budget past 200 ("budget",
                     250 if none), marked UnlimitedBudget. The engine still reports the
                     overspend; the report says it was expected.
           powers    by id or name, most important first. One the budget cannot carry is
                     dropped and listed under "dropped".
           talents   by id or name: bought above the rest.

           --from <file>   The request. Use - to read it from standard input.
           --seed <n>      Overrides the request's seed.
           --help          This text.

         Exit codes:
           {Ok}  the sheet is legal (a god-tier sheet: legal but for its budget)
           {CharacterIllegal}  the engine found an error the design did not expect; it is in the report
           {InputUnusable}  the request could not be read, or the arguments made no sense

         Standard output carries one JSON report for each of those exits.
         """;

    public int Run(IReadOnlyList<string> args, TextWriter stdout, TextWriter stderr, TextReader stdin)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);
        ArgumentNullException.ThrowIfNull(stdin);

        string? from = null;
        int? seed = null;
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--help" or "-h":
                    stdout.WriteLine(Usage);
                    return Ok;
                case "--from" when i + 1 < args.Count:
                    from = args[++i];
                    break;
                case "--seed" when i + 1 < args.Count && int.TryParse(args[i + 1], out var n):
                    seed = n;
                    i++;
                    break;
                default:
                    return Refuse(stdout, stderr, $"'{args[i]}' is not an argument {Verb} takes, or is missing its value.");
            }
        }
        if (from is null)
            return Refuse(stdout, stderr, $"{Verb} needs --from <request.json>, or --from - for standard input.");

        NpcRequest? request;
        try
        {
            var text = from == "-" ? stdin.ReadToEnd() : File.ReadAllText(from);
            request = JsonSerializer.Deserialize<NpcRequest>(text, RequestOptions);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
                                      or ArgumentException or NotSupportedException)
        {
            return Report(stdout, InputUnusable, "REQUEST_UNREADABLE", e.Message);
        }
        if (request is null)
            return Report(stdout, InputUnusable, "REQUEST_UNREADABLE", "The request is empty.");
        if (seed is not null) request = request with { Seed = seed.Value };

        NpcDesign design;
        try
        {
            design = _designer.Design(request);
        }
        catch (ArgumentException e)
        {
            return Report(stdout, InputUnusable, "REQUEST_REFUSED", e.Message);
        }

        var exit = design.IsUsable ? Ok : CharacterIllegal;
        var tier = _rules.GetTier(design.Sheet.SelectedTierId ?? "");
        var report = new JsonObject
        {
            ["ok"] = design.IsUsable,
            ["exit_code"] = exit,
            ["god_tier"] = design.IsGodTier,
            ["hero_points"] = new JsonObject
            {
                ["spent"] = design.Spent,
                ["budget"] = design.Budget,
                ["remaining"] = design.Budget - design.Spent
            },
            ["trait_cap"] = tier is null ? null : DerivedStatsCalculator.EffectiveTraitCap(design.Sheet, tier),
            ["derived"] = Derived(design.Sheet),
            ["dropped"] = new JsonArray([.. design.Dropped.Select(d => JsonValue.Create(d))]),
            ["issues"] = BuildCommand.Issues(design.Validation.Issues),
            ["character"] = JsonNode.Parse(CharacterSheetJson.Write(design.Sheet))
        };
        stdout.WriteLine(report.ToJsonString(Formatting));
        return exit;
    }

    /// <summary>Edge, Health and Resolve, each null if the engine cannot give it, never a made-up zero.</summary>
    private JsonObject Derived(CharacterSheet sheet)
    {
        int? Ask(Func<int> f)
        {
            try { return f(); }
            catch (Exception e) when (e is InvalidOperationException or KeyNotFoundException or ArgumentException) { return null; }
        }

        return new JsonObject
        {
            ["edge"] = Ask(() => _derived.CalculateEdge(sheet)),
            ["health"] = Ask(() => _derived.CalculateHealth(sheet)),
            ["resolve"] = Ask(() => _derived.CalculateResolve(sheet))
        };
    }

    private static int Refuse(TextWriter stdout, TextWriter stderr, string message)
    {
        stderr.WriteLine(message);
        stderr.WriteLine();
        stderr.WriteLine(Usage);
        return Report(stdout, InputUnusable, "BAD_ARGUMENTS", message);
    }

    private static int Report(TextWriter stdout, int exitCode, string code, string message)
    {
        stdout.WriteLine(new JsonObject
        {
            ["ok"] = false,
            ["exit_code"] = exitCode,
            ["issues"] = new JsonArray(new JsonObject { ["severity"] = "error", ["code"] = code, ["message"] = message })
        }.ToJsonString(Formatting));
        return exitCode;
    }
}
