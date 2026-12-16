# The two assisted-creation surfaces

Read before touching `mcp/`, `mcp-play/`, `mcp-shared/` or `cli/Headless/`: the question policy, the nine tools, the standard-output discipline, the `build --from` contract, and the second server that runs fights.

> Part of the guide set indexed by [`CLAUDE.md`](../../CLAUDE.md). Read that first; it carries the
> disciplines that apply whatever you are working on. **Open work lives in
> [`PROGRESS.md`](../../PROGRESS.md)** — this file records how things are, not what is left.

---

## The headless build command

`dotnet run -- build --from character.json` costs and validates a character — or `--from-dir campaign/` a whole roster — writes the exports and exits **0** (legal), **1** (breaks a rule) or **2** (unreadable input or bad arguments). It exists so a model can propose a character during play and have the engine decide whether it is legal. The skill that teaches that loop is `.claude/skills/prowlers-and-paragons-character/SKILL.md`.

- **`dotnet run --no-build -- build …` is what makes concurrent use of one working tree safe, and it was documented nowhere.** Several agents running plain `dotnet run` in one checkout collide on the compiler — one build fails on a file another is writing, and the failure says nothing about the character. `--no-build` skips the build and runs the last one. It was found by guessing, having appeared in neither `--help`, nor the skill, nor any guide; all three now name it, and `HeadlessBuildTests` and `SkillDocumentationTests` each hold their own copy to it. Build once yourself first if you have just changed the code — `--no-build` runs what is on disk.
- **A campaign is a roster, so `--from` repeats and `--from-dir <dir>` takes every `*.json` directly in a directory, in name order.** Statting twenty-eight NPCs was twenty-eight process starts, and every re-check after an edit was another twenty-eight; a shell loop was written for it four separate times in one session. `--from-dir` is deliberately **not** recursive: a roster directory usually has an `output/` of previous exports under it, and those are reports, which this command exists to refuse to read back as characters.
- **One character reports exactly the document it always did, and more than one wraps them.** Callers pin that shape, and there is no cross-sheet question to ask about one sheet — so a single input, however it was named, is reported as a single character, and `--from-dir` on a directory holding one file reports that one character rather than a roster of one. With more than one, standard output is still exactly one JSON document: `characters` holds each character's own report in the order given, each with its own `exit_code` and the `source` it was read from, and `roster` holds the questions that are about all of them. **`exit_code` is the highest of theirs — 2 beats 1 beats 0 — or 1 when the roster breaks a rule as a set, and `ok` is true only when nothing does.** A file that cannot be read is one exit-2 report inside `characters`, **not the end of the run**: a typo in one file name must not cost a caller the other twenty-seven answers.
- **`roster.alternate_forms` is the one rule that needs two sheets at once, and it is why a roster can be illegal while every character in it is legal.** A sheet whose `Variant` names another as its `alternate_form` root is checked against it by `engine/AlternateForms` — both pay for the Power and pay the same, the form's power level is one the root paid a purchase for and not above the root's own — and the family's one Resolve pool is the lowest of its members' (see [`rules-engine.md`](rules-engine.md)). Each family carries its members with `role`, `source`, `tier` and their own `resolve`, `shared_resolve` (null where any member's figure is), and `issues` in the same shape a character's are; an error among them is exit 1 for the run and appears on no character's own report, because it is true of neither sheet alone. **A sheet is known by its file name with the extension off, and `.character.json` counts as one extension** — `c_abc123.character.json` is `c_abc123`. A sheet carries no id of its own (the browser keeps it in the storage envelope), so there is nothing else on disk to link by, and a hand-written roster links by naming its files. **The browser's own download does not link up as downloaded**: `Review.razor` names it `{Name}_{timestamp}.character.json` while a form's `Variant` names the root's storage id (`c_…`), so a pair downloaded from an account links only once the root's file is renamed to that id — which is the one rename, and the reason `.character.json` is treated as one extension. Two files reducing to one id make the section `{"unanswered": …}` rather than a list that silently checked one of them; the characters are still all judged. A form whose root is not in the run is a warning, since the roster may be partial.
- **The roster section answers from engine answers only, and the rule it is held to is `cli/Headless/` adding up no Hero Points.** `spending` is `CostCalculator`'s own per-category methods, one call each, plus every Perk with its Units and `PerkCost` — because "this sheet is padded with Contacts" is invisible in a category total, and five sheets padded with invented contact categories had ordinary-looking totals. `perks_by_id` carries **two counts and no price**: how many characters hold each Perk and the Units across them. A roster-wide Hero Point figure would be this program doing the engine's arithmetic; a count of characters and a count of units are arithmetic about the roster, which is a different thing. `traits_above` uses `DerivedStatsCalculator.GetEffectiveRank`, baseline included, and carries `DerivedStatsCalculator.BaselineTraitIds` beside it — **the rank alone does not answer the question that was asked of it**, since a 10d Power bought outright and a 10d Power sitting on a 10d Ability are the same number and different characters. **Nothing is filtered by opinion**: a Power that does not affect Resolve is still listed, with the flag reported, because it is excluded from the Resolve arithmetic and not from being a high rank on somebody's sheet. That flag is `DerivedStatsCalculator.ResolveAffectedBySelection` and not the entry's `AffectsResolve` — the row is about a purchase on somebody's sheet, and Ch.5 p.83's Expertise carve-out means two characters can hold the same Power at the same rank and get different answers, so printing the entry's flag would contradict the Resolve figure in the same report.
- **The "is this character's power ladder monotonic across its three tiers" question is still not built.** It is a question about *later* variants of one character — the same character at a higher tier — and while item 21's link now exists, only the `alternate_form` kind carries a rule; a ladder check would be the first rule on the `later` kind and is a decision to make on purpose, not a by-product of the section above.
- **`--overwrite` drops the timestamp from the export name, and the default does not.** `CharacterSheetRenderer.BaseFileName` builds `{safeName}_{yyyyMMdd_HHmmss}`, so re-exporting a roster after an edit *adds* a set: twenty-eight characters reached fifty-six `.txt` files before anybody noticed and a de-duplication script had to be written. The timestamp is right for a single export and wrong for a roster, so the stable name is opt-in — replacing a file nobody asked to replace is the worse of the two failures. **Two characters whose safe names are equal are reported, never clobbered**: *Cael Hughes* and *Cael-Hughes* both reduce to `Cael_Hughes`, and under a stable name one would write over the other while both reports named paths holding somebody else. That is an `EXPORT_NAME_COLLISION` warning on **every** character sharing the name, carrying the name in `value` and the files in `options`. Compared ignoring case, because the filesystem underneath may — a warning nobody needed is cheaper than a sheet silently written over.
- **`--trait-cap <n>` builds every character in the run to a house Trait Cap, and the report carries both caps.** A campaign can impose a ceiling no tier expresses — Pinnacle City caps a non-superhuman NPC at 6d against the Standard tier's 12d — and until this the tool could not see it, so a sheet breaking a house rule validated `ok: true`. The cap is `CharacterSheet.TraitCapRank` and the flag **overrides the field on the file, for every character in the run**: a house cap is a fact about the table rather than about one character, and a caller who typed `--trait-cap 6` wants to know what these sheets look like at 6d including the one that thinks it is built to 8d. **It is not written back** — the report says which cap was used and the file is left as it was found. `trait_cap` in the report is the cap in force and `tier_trait_cap` is the tier's own, because with one figure a caller cannot tell a specialist from a table's rule. **It moves Resolve**, deliberately: see [`rules-engine.md`](rules-engine.md) for the owner's answer and the arithmetic. A value that is not a whole number is exit 2 `BAD_ARGUMENTS`; a value that is a number and still nonsense — 0d, or above the tier's — is a finding on the character (`TRAIT_CAP_BELOW_MINIMUM`, `TRAIT_CAP_ABOVE_TIER`), which is the same answer the file's own field gets, so the flag and the field cannot disagree about what a bad cap means.
- **A table's house rules are read off the character file and there is no flag for them.** `campaign_table` and `immortality_cost` — the browser writes them as `CampaignTable` and `ImmortalityCost`, since the character JSON contract is the property name and does not forgive an underscore — are copied onto a character when it joins a campaign, and `build` prices from them: a table charging 12 for Immortality moves `hero_points.spent` by 9, and the report carries `immortality_cost` beside `trait_cap` so a caller can see what made it move. **A `--trait-cap`-style override was deliberately not added, and the asymmetry is the point.** A cap is a ceiling, so "what do these twenty-eight sheets look like at 6d" is a real question and the flag answers it. A price is Hero Points, so an override would silently re-cost every character in the run against a game none of them is in — the sheet is the source. A price outside the range the Power's own entry prints is `IMMORTALITY_COST_OUTSIDE_RANGE`, charged as written, which is the same answer the file's own field gets one level down.
- **Nothing in `cli/Headless/` computes a Hero Point.** The model proposes and the engine decides; inverted, this is a random number generator with good prose. It also **reports and never repairs** — auto-clamping a rank would be the tool making a design decision about somebody's character, and would hide from a player that their concept did not fit.
- **The input is the `CharacterSheet` shape, not the JSON export.** The export is a report and reading it back would rebuild a character from its own conclusions. Reading and writing that shape is `engine/CharacterSheetJson`, shared with the browser's local storage so the two cannot drift.
- **Chapter 6's vehicles, headquarters and Gadgets arrive through the same door, as four collections.** `Vehicles` and `Headquarters` each carry `Name`, `PerkHeroPoints` and a `Features` list of `{FeatureId, Units, GradeKey}`; a vehicle adds `Body`, `Speed`, `Control` and a **nullable** `Weapons` — null is an unarmed machine, which the printed tables give an em dash rather than a zero. `Gadgets` carry `Name`, `Complexity`, `Powers` and two rank dictionaries. `CampaignAssets` carry `{AssetId, Name, Kind, HeroPoints}` and nothing else, because what a pooled object turned out to be is the campaign's answer and not this sheet's. **Absent means empty on all four**, so a character stored before any of this existed still reads and `StoredCharacter.CurrentVersion` did not move.
- **Only the Perks are Hero Points, and only they are in `hero_points.spent`.** A machine's Vehicle Points and a base's Base Points are a second currency the Perks bought at twenty-five and three to one; a Gadget's pool runs the other way and pays out. The `spending` block carries `assets` beside `gear`, and its parts add up to the total — a test in each suite sums the keys the report actually writes rather than a list, because a list goes stale exactly the way the missing line did.
- **A feature id the rulebook does not have is `UNKNOWN_ASSET_FEATURE`**, reported with the whole list to choose from and never repaired, and the asset it sits on is in `owner_id` by name. A graded feature with no grade is `ASSET_FEATURE_NEEDS_GRADE` with its own grades. Four new subject kinds — `vehicle`, `headquarters`, `gadget`, `asset_feature` — are in the skill's table.
- **A new field on the sheet has to be modelled here before a caller can send one, and `SelectedGear.CatalogueId` is the current example.** It names a row of Chapter 6's catalogue — `armor:ancient_plate`, `weapon:battle_axe`, `item:crowbar` — and is **nullable, with null the ordinary case**: p.91 calls its list "examples, not a catalogue of prices", so most gear is a name somebody wrote. A payload written before the field existed reads back byte-identical, which is why `StoredCharacter.CurrentVersion` did not move. **An id that resolves to nothing is `UNKNOWN_GEAR_CATALOGUE_ROW`, reported and never repaired** — the reader keeps it and the validator names it, because throwing would take a whole submitted character down over one misspelling and *dropping* it would hand back a plain item where a Battle Axe was sent, which is the misspelled-field-name failure the strict reader exists for. The bonus and the features are never on the character; they are rendered from `gear.json`, so a corrected figure corrects every sheet.
- **`Read(json, strict: true)` refuses a field name that is not part of a character; `CharacterStore` deliberately does not.** A misspelled `AbilityRanks` in a submitted file drops every ability and produces a cheaper, legal character nobody notices is wrong. Restored storage wants the opposite: a field removed in a later build should cost a field, not the character.
- **Standard output is exactly one JSON report for each of the three exits**, `--help` excepted. Anything about the run itself goes to stderr, so a caller parses stdout whole. There is a test; do not print a warning above the report. `CommandLine` handles the arguments `BuildCommand` never sees, and reports them the same way — it existed as six lines of top-level statements in `Program.cs`, none of them covered, and one answered a misspelled verb with exit 2 and an empty stdout.
- **Every engine call in `Judge` is guarded, and a figure the engine cannot supply comes back null rather than 0.** Reporting 0 for a character that cannot be priced is a lie a caller would act on. `Validate` is guarded too, and separately, because its failure leaves no findings to report at all — it was the one bare call here, under a comment claiming otherwise, and ten shapes of hand-written character came out as a stack trace through it.
- **`CharacterValidator` reports rather than throws, and `CheckHpBudget` carries a `catch` to keep that true.** The specific checks around it — unknown Pro, Con, Perk, nominated Trait, and variant or grade keys that are present but wrong — are what a repair loop acts on; the `catch` only promises the validator answers. Do not delete either for the other: the set of unpriceable shapes grows with every field added, and a validator that throws costs the caller every other finding.
- **A negative quantity is refused by the validator, and `TotalCost`'s arithmetic is `checked`. Nothing floors the total itself.** A negative `Units` on a per-unit Perk paid the character Hero Points and reported an over-budget character legal at exit 0; a very large one wrapped to a negative total and did the same. What stops both now is `NEGATIVE_UNITS` and `checked`, so the verdict is right — but a report for such a character still quotes a negative spend, because the figures are the engine's and the engine was asked to price nonsense. Do not read this bullet as a floor in `CostCalculator`: there is none, and an earlier version of this sentence said there was. Six fields carry a quantity — ability rank, talent rank, a Power's purchased ranks, a Power's `Units`, a Perk's `Units`, and a Pro or Con's `Units` — and the last was the one missed first time. `checked` on the total alone is not enough: the per-unit multiplications underneath it are where the wrap happens.
- **The same Pro or Con twice is refused — unless the rulebook says to buy it again.** Three options say so in their own entries: Also X on Energy Absorption ("each time you select this Pro") and on Energy Form, and the generic Affect Inanimate ("You can apply this Pro multiple times"). That is `repeatable` on the option, never a list of ids in the validator, and it is **two of the seven Also X entries** — the other five are priced per unit, where the quantity is the mechanism and a second copy really would charge twice for one thing. Missing this made **Blastwave illegal**: his six energy types are five copies, the calculator charged all five and landed him on his printed 125, and the validator returned four errors on the same sheet. Every cost floors at zero, so three Burnouts cancelled a 12d Ability exactly — six Abilities at the Trait Cap for 0 HP, reported legal with an empty issue list. A duplicate flaw is refused too (it paid Resolve twice for one drawback); a duplicate **Power** is only a warning, because the rulebook does not forbid it and two Blasts with different Pros is a shape a player might want — what is wrong is that the budget charges for both while the sheet shows the first.
- **`--from` refuses Windows device names.** `File.ReadAllText("CON")` opens the console and blocks for ever: no output, no exit code, no end. `NUL` and `PRN` fail politely and `CON`, `COM1` and `CONIN$` do not, so the whole reserved set is refused rather than the three that were caught.
- **A report must not blame the caller for a fault here.** A duplicate id in a rules file throws the same exception type as a bad character; `CHARACTER_UNUSABLE` used to say "a null where an id belongs, most likely" and send a repair loop after its own file for ever. It no longer guesses, and `ENGINE_COULD_NOT_ANSWER` exists for the other half: a figure the engine cannot supply with no error beside it is this program's fault, and saying so is what stops a caller looping on a legal character.
- `ValidationIssue` carries `SubjectKind`, `SubjectId`, `OwnerId`, `Value`, `Limit` and `Options` beside the sentence, because a repair loop would otherwise have to parse the message back into the facts it was built from. All six are optional; the messages are unchanged and still held to `ValidationMessageTests`.
- **`UNKNOWN_TIER`, `UNKNOWN_PACKAGE`, `UNKNOWN_ABILITY` and `UNKNOWN_TALENT` exist because the wizard picks from a list and a submitted file does not.** An unknown tier used to skip *both* the budget and the Trait Cap checks, so a 99d Ability reported clean. Do not remove them on the grounds that no front end can produce one.
- `SkillDocumentationTests` feeds the skill's own example through the strict reader and validates it. It is documentation of a schema, which rots silently; it caught two errors in its first run. **It must ask `BuildCommand.SubjectKindName` for the wire names rather than converting the enum itself** — it did convert them itself, and so agreed with a broken copy.
- **`ValidationIssueStructureTests` checks its own case list against the validator's source**, so every code the validator can construct is provoked by some sheet. Without it the structural invariants were worth only what somebody remembered to add: two codes shipped uncovered in the change that introduced the invariants, and one invariant would have failed had they been listed. Three codes are exempt by name with a reason; do not add a fourth without one.


## The headless push command

`dotnet run -- push --from character.json --user <id or email>` is `build` with a destination: the same strict reader, the same validator, the same report — carried inside the push report under `build` — and then one row written into the site's `characters` table as a character owned by that account. `--dry-run` looks everything up and writes nothing; `--list-users` prints the accounts. Exit **0** written, **1** illegal (nothing written), **2** unreadable input, bad arguments or an account that could not be resolved, **3** the database could not be reached or refused the write.

- **The database is reached the way the vault's pull script reaches it, and there is no other way.** The accounts server is same-origin and session-cookie gated, never parses a character, and offers no route a command-line tool could write through as a user; wrangler takes SQL and nothing else. So `WranglerDatabase` runs `npx wrangler d1 execute prowlers-and-paragons --remote --json --command <sql>` under whatever `npx wrangler login` left on the machine, started with an argument list and no shell so nothing between it and node has an opinion about the apostrophes in a payload. **`--file` was tried first and does not work against a remote database**: wrangler sends a file through D1's import API, prints upload progress on standard output ahead of the JSON, and the JSON is a summary (`"Total queries executed": 2`) rather than any statement's rows — so neither the lookup nor `RETURNING id` can be read back through it. Measured, not assumed; the first dry run against the live database came back exit 3 through exactly that. Windows is out until `npx.cmd`'s batch-file quoting is solved, which the pull script's own comment already records.
- **The statements are transcriptions of the server's own, and tests hold them to the originals.** The upsert is `putCharacter` in `worker/db.js` with literals where it binds parameters — one statement, the cap check inside its own `WHERE`, an id the account already holds let through however full it is, `RETURNING id` as the answer. `HeadlessPushTests.TheUpsertIsTheServersOwnStatement` reads the column list and the `SET` assignments out of `db.js` and compares them; `TheIdShapesAndBoundsAreTheServersOwn` does the same for `ID_PATTERN`, `CAMPAIGN_ID_PATTERN` and the length bounds in `worker/characters.js`, which the SQL goes in under rather than through. A copy nobody checks against its original is the drift this repository keeps finding. **One clause is the server's alone**: `putCharacter` refuses an id its account handed to a campaign as a nemesis, which reads `campaign_members` — and `push` never does (below); the same test asserts both halves.
- **The row is byte for byte the browser's.** The payload is `StoredCharacter`'s envelope `{"Version":1,"Mode":…,"Sheet":…}` with the sheet written by `CharacterSheetJson`, and `kind`, `tier_id`, `spent`, `campaign_id`, `variant_of` and `variant_kind` are the index columns `ApiCharacterStore.SaveAsync` duplicates out of the payload. `TheEnvelopeIsTheBrowsersOwn` pins the version, the record's field order and `SheetMode`'s ordinals to `web/`'s source — a wrong version is a character the browser discards in silence, which is the worst kind of wrong. `cli/` cannot reference `web/` (it is a Blazor WebAssembly project), which is why this is a pinned transcription rather than a shared call.
- **The engine judges first and an illegal character never reaches a query.** `HeadlessPushTests` proves it with a database that throws when asked, not with a sentence in a report. Nothing in `push` computes a Hero Point: `spent` is `CostCalculator.TotalCost`, asked once, null where it declines.
- **Re-running replaces rather than duplicates, by label.** One row on that account with the sheet's name is updated in place; none is created under a freshly minted `c_` id; more than one is `AMBIGUOUS_CHARACTER` with the ids in `options`, for `--id`, because choosing which of two "Hood"s to overwrite is a decision about somebody's characters. Renaming a character therefore creates a new row on the next push unless `--id` names the old one — stated rather than guessed around.
- **`--campaign` overrides the file and IS written, into the payload as well as the column.** The opposite of `--trait-cap`, and for a reason: the browser reads a character's campaign off the sheet, so a column disagreeing with its own payload is a list that lies. A campaign the account does not have is `UNKNOWN_CAMPAIGN`, a warning, because the server never validates that reference either and the browser reports the state rather than refusing it.
- **It never touches `campaign_members`.** A pushed character is exactly what a character the account built itself is — a row in `characters` — and approval state is not read or written.
- **Only `characters.js`'s shape checks are enforced here, never a rule.** The id patterns and length bounds are what the server would answer 400 to; whether the character is legal is the engine's question and has already been answered by the time the SQL is built.

## The headless NPC command

`dotnet run -- npc --from request.json` (or `--from -`) designs a Foe's or a hero's whole sheet with `npc/`'s `NpcDesigner` and prints one report: `ok`, `exit_code`, `god_tier`, `hero_points` (`spent`, `budget`, `remaining`), `trait_cap`, `derived` (Edge, Health, Resolve, each null if the engine cannot give it), `dropped` (requested Powers or Talents it could not use, with why), `issues` in `build`'s shape, and `character`, the sheet in the `CharacterSheet` shape `build --from` reads. Exit **0** legal (a `god` sheet: legal but for its budget), **1** an error the design did not expect, **2** an unreadable request, an unknown field in it (refused, not ignored), or a tier, kind or Source that does not exist. `--seed` overrides the request's seed; `--help` prints the request's fields.

- **It designs; the engine decides.** `npc/` proposes one rank at a time and takes it back if `CostCalculator.TotalCost` goes over the budget or `CharacterValidator.Validate` reports a new error, so nothing in `npc/` or here computes a Hero Point. Its rules are in `NpcDesigner`'s doc comment and PROGRESS.md item 48.
- **`npc/` is setting-free and has no filesystem**, like `engine/`. Whoever calls it supplies the person; the Blood and Justice vault's live map calls it with a census NPC.
- `CommandLine` takes the command as an optional last argument, so a caller that only builds and pushes need not construct it; without it, `npc` is an unknown verb.
- **Two more kinds are stat blocks, not costed builds.** `{"kind": "extra", "extra": "cop"}` is
  one of Chapter 8's six printed Extras (civilian, cop, detective, commando, crime_lord, mook —
  pp.121-123), read out of `data/rules/npc_extras.json` via `RulesRepository.Extras`; `extra`
  falls back to `name` when unset, so `{"kind": "extra", "name": "Cop"}` works too. `{"kind":
  "mook", "threat": 6, "powers": ["blast"], "weak_traits": ["intellect"]}` is an ad-hoc Super
  Mook (p.111): every Ability at the Threat rank, half (rounded up) for any named in
  `weak_traits`, and each of `powers` as a specialty at `specialty_rank` (the Threat rank if
  unset). `NpcDesigner.IsStatBlockKind` tells the two families apart; a stat block's report has
  no `hero_points`, `trait_cap` or `issues` — there is no budget and nothing was validated. The
  Super Mook's Edge is the engine's ordinary formula read off the Threat-derived Abilities
  (12 for Threat 6), not the book's own worked example (9), which only shows its GM "splitting
  the difference" rather than a reproducible rule; Health matches the book exactly (the flat
  Threat rank) either way. This is a deliberate interpretation, recorded here and in
  `NpcDesigner`'s doc comment rather than re-derived from the tool descriptions.

## The ninth MCP tool: `design_npc`

`design_npc` wraps the same `NpcDesigner` the `npc` command above wraps, so a model can design a
Foe, a hero, or either stat-block kind without a caller spinning up a CLI process. `mcp/` cannot
reference `cli/` — that would invert the one dependency rule this architecture has — so the
report is written a second time in `CharacterTools.DesignNpc` rather than shared; what is shared
is `NpcDesigner` itself. The one visible difference from the CLI report: there is no `exit_code`,
because MCP has no process exit to report.

## The MCP server

`mcp/` is a stdio MCP server wrapping the same engine, so somebody can describe a character to
their own Claude and get a legal costed one back. It handles no credentials and holds no key —
the conversation happens in the client the user already pays for, and this program only answers
questions about the rules. It does not replace `build --from`; both call the same engine.

- **The question policy is the deliverable, not the transport.** Which two or three questions
  are worth asking is the whole design problem: ask none and you build somebody else's
  character, ask ten and this is a questionnaire wrapped around a wizard that already exists.
  It is written down in **`mcp/QUESTION-POLICY.md`**, which is *embedded in the assembly and
  served verbatim* as the `creation_guide` tool — one copy, so the document the next person
  reads and the document the assistant is taught cannot drift. `McpQuestionPolicyTests` holds
  it to the same standard as the skill: its example character goes through the strict reader
  and the validator, and the four questions are asserted by name.
- **A served document goes stale silently, and three sentences in this one had.** It claimed a
  Villain has no Hero Point budget (retired when `UnlimitedBudget` became an independent toggle —
  and `CLAUDE.md` already said so), that there is no Villain flag to set (`IsVillain` is a real
  field), and said nothing about Resolve at all. Every conversation the server has starts from
  this file, so a wrong sentence here is wrong everywhere at once and nothing compiles it. **When
  a decision changes in `CLAUDE.md`, grep this document for it.** The skill is the same pair and
  drifts the same way — both now carry the optimise-first default and the Villain Resolve rule,
  and both have tests naming the retired claims so they cannot come back.
- **The four that change the build are tier, one-Power-or-several, what the character is
  deliberately ordinary at, and Source** — and the second is the one a model is most tempted
  to answer silently. Everything else is decided and *shown*. The reasoning for each is in the
  document; do not re-derive it from the tool descriptions.
- **Nine tools, chosen by what a conversation needs rather than by mirroring the engine.**
  `cost_character` beside `validate_character` is the engine's API: no turn of a conversation
  wants a price without knowing whether the thing priced is allowed, and a separate costing
  tool is an invitation to quote a number for a character that breaks a rule. So
  `check_character` answers both and is the only place the word "legal" is decided. The ten
  catalogues are one `list_options` for the same reason in reverse — ten tools for a dozen
  entries each would crowd out the ones that matter. Powers get two tools of their own because
  141 entries are searched rather than listed.
- **`check_companions` is the eighth: Ch.2 p.55's Pet/Sidekick, the second rule that needs two
  sheets.** Same roster input and refusals as `check_alternate_forms`, answered by
  `Companions.Families`, which `build --from` reports as `roster.companions`. A companion is a
  sheet linked to its owner with `Variant.Kind` `companion`; each family carries every
  companion's `hero_points` (its matched purchase × 10) and `spent`, and the owner's
  `own_resolve` and `owner_resolve` — the second counting the companions' higher Traits and
  their Flaws. `check_character` checks what one sheet can say: `PET_SIDEKICK_OVER_HALF` on the
  owner, `COMPANION_HAS_NO_RESOLVE` and `COMPANION_HAS_COMPANION` on a companion, and it waives a
  companion's tier budget, because the real one is its owner's.
- **`check_alternate_forms` is the seventh, and the one rule that needs two sheets at once.**
  `check_character` takes exactly one character and cannot see a root beside its forms, so
  Ch.2 p.21's Alternate Form family — both forms must pay for the Power and pay the same, a
  form's power level is one the root paid a purchase for and not above the root's own, one
  Resolve pool at the lowest of the forms, and a form may carry the root's own Trait Cap above
  its own tier — is a roster question folded onto it would make instead. It takes an array of
  `{id, character}`, mirroring engine `RosterEntry`, calls `AlternateForms.Families` the same
  way `build --from`'s `roster.alternate_forms` does (see below), and refuses two entries under
  one id exactly as the engine does. A member whose own JSON does not parse is named in
  `unreadable` and left out of the roster passed to the engine, rather than guessed at.
- **`design_npc` is the ninth, and the one tool that generates an NPC rather than checking a
  character the caller already wrote.** It wraps `npc/`'s `NpcDesigner` — the same designer
  `cli/Headless/NpcCommand` wraps, see below — so `foe`/`hero` spend a whole tier's Hero Point
  budget through the engine exactly as `check_character` would judge the result, with any Power
  the budget could not carry dropped and said so. `extra` and `mook` are stat blocks instead
  (Chapter 8, pp.111, 121-123): no tier, no Hero Points, no validation, just the book's own
  Edge, Health and Abilities. `mcp/` cannot reference `cli/`, so this report is written out a
  second time rather than shared — the same choice `Judgement`'s own doc comment explains for
  `check_character` against `build`.
- **Standard output carries the protocol and nothing else.** Everything said to a human goes to
  standard error. `McpStdioTests` checks this twice, and needs both: it reads the source for
  `Console.` followed by anything but `Error` (not for `Console.WriteLine`, because
  `Console.Out.Write` and `OpenStandardOutput` are the same mistake in other spellings), **and
  it runs the built program and requires every line on that stream to be a JSON-RPC message.**
  The source half exists because **a stray line does not necessarily break a client** — the
  first runtime test drove the binary through the SDK's own client and asserted the session
  worked, and a real stray line left it perfectly happy, because the client skips what it cannot
  parse. Do not replace either with the other. **The runtime half
  covers both launch paths**, because there are two: the binary in `mcp/bin/Release` that
  `dotnet test` produces, and the command in the repository's own `.mcp.json`, read out of that
  file rather than copied into the test.
- **A checkout's own server is gated, and the gate is invisible in the obvious place.** Claude Code
  will not start a server proposed by `.mcp.json` until that checkout approves it, and the approval
  that works without an interactive session is `enabledMcpjsonServers` in the checkout's
  git-ignored `.claude/settings.local.json`. **The per-project key of the same name in
  `~/.claude.json` does not work, and `claude mcp list` reports *Pending approval* either way** —
  both measured, by a headless session that either has the six tools or has not. Debug a missing
  tool list with that, never with `claude mcp list`:
  `claude -p "Do you have a tool named mcp__prowlers-and-paragons__creation_guide? Answer YES or NO only."`
- **`.mcp.json` runs `dotnet exec mcp-server/ProwlersAndParagons.Mcp.dll`, and the reason is the
  build, not the stream.** Three versions of a claim about standard output preceded this and every
  one was too broad in one direction or the other: `dotnet run` was said to write MSBuild's progress
  there (a launch driven through a forced full restore and a recompile put 4,448 bytes on that
  stream and every one was protocol); then the correction was too broad the other way; then
  `--no-build` was adopted, correctly, because a launch whose *copy* fails writes `MSB3026` retries
  there. **What none of them addressed is that the server's read path was the build's write path.**
  A server running out of `mcp/bin/Release` fails a Release build of this repository — 10 warnings
  and 2 errors, MSBuild's `Copy` retry default, all twelve naming
  `ProwlersAndParagons.Engine.dll` and the process holding it; 0 and 0 once it is stopped; 0 and 0
  with the same server running from `mcp-server/` instead, on a build that genuinely recopied that
  file. Measured 2026-09-02.
- **So the trade is which command wants the server stopped, and it is now `dotnet publish -o
  mcp-server`** — deliberate and rare — rather than every Release build and every
  `dotnet test --configuration Release`, which is what an agent does on the way to a push. Nothing
  is lost in freshness: `--no-build` meant the running server was already a snapshot of the last
  build, and it is now a snapshot of the last publish. The not-published case keeps the property
  that mattered — `dotnet exec` on a file that is not there exits **129** with an **empty standard
  output** and one line on standard error naming the path, where plain `dotnet <dll>` puts its
  "Possible reasons for this include" block on standard *output*. That is the whole reason the
  registration says `exec`.
- **None of those versions was found by reading, and this one was not either.** The first survived
  years in three documents and a source comment; the second survived an adversarial review and a
  merge, and lasted half an hour against a machine that happened to have a server running; the third
  was correct about the stream and never asked what the running process was holding. Publishing is
  still right for a client **not working inside a checkout** too, because `dotnet run` needs the
  checkout — a different reason, and the one `docs/MCP-SETUP.md` leads section 1 with.
- **The two halves are complementary only as far as the runtime half is driven, and this note
  used to claim more than that.** It said the runtime test existed to catch "a spelling split
  across two lines". It did not: it sent `initialize`, `notifications/initialized` and
  `tools/list` and stopped, so it never entered a tool body. `Console` and `.WriteLine(…)` on
  two lines inside `SearchPowers` contains the token `Console.` on neither line, and reached a
  real client's stdout as message two with **both guards green**. The same write in
  `ListOptions` was caught, and only because `ReadEverything` calls it at startup — that is how
  narrow the cover was. The runtime test now calls all six tools and requires each answer to
  carry something only the far end of that body produces, since a call answered "unknown tool"
  would otherwise satisfy it while running no code at all. **The fix for a hole in the source
  scan is another driven path, never another regex**: the spelling after a multi-line one is a
  helper in another file, or a library.
- **The rules are found beside the binary, then upwards — never by walking up for a `.sln`.**
  That is the CLI's answer and it is wrong here: a client launches the published program from a
  directory of its own choosing and there may be no repository on the machine. `PROWLERS_RULES_DIR`
  and a first argument override it, and `RulesLocation.Find` **refuses** rather than guessing,
  because a repository built for a directory that is not there gets as far as a connected
  session and then answers every question with an error. **A directory the user named and that
  is not there is a refusal too, not a candidate that failed** — it used to fall through to the
  shipped copy, so a typo in the variable the setup guide tells a stuck user to set produced a
  working server on somebody else's rules and no message at all.
- **A test for any of this has to run the program, not the method it calls.** The startup check
  and the two refusals all had unit tests that passed while `Program.cs` was mutated back to the
  bug — a method nobody calls is not a check. Three tests start the built binary and read its
  exit code, and one of them bounds its own wait, because "the server started anyway" is the
  failure being looked for and a bare wait turns catching it into a run that never ends.
- **The startup check reads every rules file, and `ReadEverything` is what makes that true.**
  A repository loads each file lazily, so warming the tiers alone let a directory holding
  nothing but `tiers.json` start cleanly and then throw out of five of the six tools — the
  exact failure the check exists to prevent, passing its own check. The embedded guide is read
  there too, so the way it goes missing (a csproj edit) is a startup failure rather than a
  conversation that begins with an empty document. **`gear.json` is read there by hand**, because
  no catalogue tool reaches it: a submitted character can name an armour or weapon row and the
  validator resolves it, so a file the tools touch only through somebody's character is exactly the
  one a partial rules directory would take down mid-conversation rather than at startup.
  `McpStdioTests` drives that from `RulesRepository.DataFileNames`, so the next file added is
  covered without anybody remembering.
- **`Judgement` guards every engine call and duplicates `BuildCommand`'s guarding on purpose.**
  What is shared is the part that matters — the engine — and the two reports are different
  documents: one names the files it wrote, this one carries a spending breakdown and no paths,
  because this program writes nothing. A figure the engine cannot supply comes back **null**,
  never 0.
- **The per-Power figures need not add up to the powers total, and the report says so.** Super
  Senses is one Power whose options are stored separately, so the group is costed once with one
  floor. The total is the engine's and the parts are indicative — the alternative is a total
  this program added up itself.
- **`search_powers` is deliberately dull**, and its most valuable field is `nothing_matched_by_name`.
  A search that always returns its five best rows reads as five answers however carefully the
  caution is worded, and the description naming something the rulebook does not have is exactly
  the one a model will build anyway. Matching is word by word with a shared-prefix rule, not by
  substring: substring matching answered "she bakes bread in the city" with **Plasticity**, and
  a match like that is worse than none because nothing in it looks wrong. (This note and
  `Mentions`' own summary both said *Elasticity*, which is not a Power in this rulebook —
  a reproduction searches for an entry that is not there.)
- **`Mentions` had no test at all until slice A1, and one line put the substring search back.**
  Every search test was either a positive assertion or a negative on a query whose words happen
  not to be substrings of anything, so the property the method exists for was unpinned. What
  holds it now is four fragments that occur inside a Power's name and nowhere in the rules files
  as a word — `city`/Plasticity, `ration`/Regeneration, `art`/Martial Arts,
  `kinesis`/Telekinesis — each with the positive control beside it, so the guard cannot be
  satisfied by a search that has stopped working. **Any change to matching has to keep the
  baker's sentence at `found: 0`.**
- **That flag says how the rows matched and never what to conclude**, and the first version got
  this exactly wrong. It attached "usually means the rulebook has no Power for this" — so
  "he can fly" returned Flight and then told the assistant there is no Power for flight, because
  "fly" is not a prefix of "Flight" and the entry matched on the word inside its own
  description. The three cases are told apart in `caution`, and `found: 0` is the only one that
  means the rulebook has nothing. **It is also computed over the whole result and then
  truncated**: computed after `Take(limit)`, a caller asking for one match turned a name match
  at position two into "nothing matched by name at all".
- **No server-side elicitation.** MCP can ask the user a question from the server; the question
  policy deliberately does not use it. The conversation is the client's, and a question asked
  through a schema-shaped dialogue is the questionnaire this design exists to avoid.
- Three traps that cost time here: the embedded resource name comes from **`RootNamespace`**
  (`ProwlersAndParagonsAutomation.Mcp`) and not from `AssemblyName` (`ProwlersAndParagons.Mcp`),
  which differ in this repository; `CallToolResult.IsError` is a **`bool?`** whose null means
  success, so `Assert.False` on it fails every passing call; and the root `.csproj` globs from
  the repository root, so `mcp/` needed its own `<Compile Remove>` like every other sibling.
- The tests live in `tests/ProwlersAndParagonsAutomation.Tests` beside `HeadlessBuildTests`,
  driven over a real pair of pipes with the SDK's own client. Only `web/` has a test project of
  its own, because rendering components needs one.




## The second server: `mcp-play/`

`mcp-play/` is a **second stdio server**, `prowlers-and-paragons-play`, wrapping the *second*
engine: it resolves fights out of `data/rules/play/` and decides nothing about cost or validity.
Read [`play-engine.md`](play-engine.md) before touching it — everything about what a fight *is*
lives there, and nothing about it is repeated here.

- **It is a second program and not four more tools on the first one.** The two answer different
  questions from different stores, a client that wants a character builder does not want a
  simulator in its tool list, and a client that wants to measure a matchup does not want a Hero
  Point calculator in its. `.mcp.json` registers both, `docs/MCP-SETUP.md` publishes both, and
  either works without the other.
- **Everything in the section above about standard output, `dotnet exec`, the approval gate and the
  published copy applies here unchanged**, one directory over: `mcp-play-server/`, git-ignored the
  same way, for the same reason — a server holding `mcp-play/bin/Release` is on the build's write
  path. `McpPlayStdioTests` is `McpStdioTests`' shape against the second binary: the source scan,
  the runtime scan over both launch paths, and every tool driven so a stray write inside a body has
  a stream something is reading.
- **`RulesLocation` and `CommandLine` live in `mcp-shared/`, and the reason is not tidiness.** A
  `<Compile Include>` of one file into both servers puts
  `ProwlersAndParagonsAutomation.Mcp.RulesLocation` in two assemblies; the test project references
  both, and the first unqualified use of the name is **CS0433**. The namespace did not change with
  the move, so every `using` that named it still resolves and the two files are a rename in the
  history rather than a rewrite. If you add a third server, share through that project.
- **There is one environment variable for two stores.** `PROWLERS_RULES_DIR` points at the character
  rules and `PlayRulesLocation` takes the `play` folder under them — which is where they are in the
  repository, beside the binary, and in any directory somebody points that variable at. A second
  variable would double the number of ways a stuck reader can end up on rules that are not the ones
  they meant, for a directory that has never been anywhere else. A character-rules directory with no
  `play` under it is a **refusal at startup**, not a candidate that failed.
- **The startup check reads every file of *both* stores.** Same reason as the character server's,
  with twice as many files to be missing: both repositories load lazily, so a directory holding one
  file would otherwise start cleanly and then throw out of most of the tools. `ReadEverything`
  touches all eleven character files, all five play files and the embedded guide.
- **The optional JSON arguments are `JsonElement?`, never `JsonElement = default`.** Measured: a
  `JsonElement` parameter carrying a default value throws `InvalidOperationException` out of
  `McpServerTool.Create`, and because that call is inside the startup check the failure arrives as
  *"the rules could not be read"* — a refusal several layers from the cause, on a launch that never
  reaches a tool. The nullable is the spelling both the SDK and a reader understand as "may be left
  out".
- **`combat_guide` is `creation_guide`'s shape, and its rule is the same rule turned round to face a
  fight: the engine resolves and the model narrates.** `mcp-play/PLAY-POLICY.md` is embedded and
  served verbatim, so the document the next person reads and the document the assistant is taught
  are the same bytes. Its list of what is *recognised and not applied* is pinned to
  `Encounter.EntriesNotYetApplied`, `Encounter.SwitchesNotYetApplied` and the spends that actually
  refuse — driven through `Step` rather than compared with a list, because a document's account of
  what the code does is a claim about the code and a claim nothing checks goes stale.
- **`run_encounters` refuses fewer than 30 runs rather than answering with a caveat**, and prints N,
  the seeds, the policy's own `Name` and every table switch in the same object as the rates —
  **including the scene's `visibility`, which is echoed *inside* `table` rather than beside it**,
  because the play policy tells every conversation to quote a rate with those four things and a
  fight in the dark is up to three dice a roll away from the same fight in daylight. A
  caveat beside a number is read by nobody; the number is what gets quoted. **The policy is a guess
  about how people play and not a rule** — that is `IPolicy`'s own doc comment, and it is why the
  name is in the report.
- **`run_encounters` takes a `style` and a `targeting`, and echoes both with their notes.** They
  default to `standard` and `weakest`; the two are separate arguments and separate echo objects
  because they are two guesses — how freely a side spends and who it swings at are not the same
  habit, and a reader arguing with one has to see which one they are arguing with. **`narrative` is
  refused by its own name** rather than falling into "no such style", because its absence is a
  decision: nothing in `play/` makes a Flaw bite, so a seeded policy pretending to it would put a
  name on a measurement that was measuring something else. `attack_the_weakest` stays as `policy`,
  the escape hatch, so `PROGRESS.md`'s first balance measurement is still reproducible from its own
  echo.
- **The report answers the owner's second question as well as his first**, and every figure in it is
  *observed* rather than declared. Per character and per side: which attack forms landed damage and
  how much by Trait, which defences held by Trait, what defeated them by attacker and Trait, and the
  mean pages survived — all off `Encounter.RunObserved`, which reads them off the engine's own
  record of each roll. A report built off the intents instead would credit an attack the rules
  refused with a miss. `defence_traits_unread` is published beside them, and should be `0`.
- **`unfair` is a threshold the owner set and the answer says so beside every flag.** A side at or
  below half over at least a hundred runs; `null` rather than `false` below the floor, because "not
  unfair" and "not enough fights to say" are different answers. `PlayTools.IsUnfair` is public so
  the boundary can be driven at the boundary — no fight can be made to land on exactly a half — with
  a real lopsided report as the control that it is the predicate the report calls.
- **`run_matrix` is the same measurement across every simulated style and every matchup, as one
  table.** Rows are the party against the opposition and each Hero alone against it; columns are the
  seven styles; each cell is a win rate, an `unfair` flag, a draw rate, the mean pages and its own
  block of seeds. It refuses fewer than 100 runs a cell because every cell carries a verdict, and it
  caps the *whole table* rather than each cell — there is no progress and no cancel over this
  transport, so what matters is how long the one call takes and twenty cells at a safe size each
  still add up to the session that looks broken. **The seed blocks are consecutive and derived from
  the one base seed**, so no two cells share a fight and any cell can be reopened in detail with
  `run_encounters` on its own block, which is the whole claim a derived seed makes.
- **Acting and rolling are one tool.** `declare_intent` beside `roll` is the engine's internals
  rather than the conversation's: an intent is a *request*, and a separate rolling call would let a
  caller declare an attack, look at the dice, and decide afterwards what was being attempted. It is
  the same reasoning that makes `check_character` one tool rather than two.
- **A refused character sheet is an error result naming the reason, never a crash.** The sheet goes
  through `CharacterSheetJson.Read(strict: true)` exactly as `build --from` and the character server
  read one, and `CombatantFactory.From` is guarded: a sheet the engine cannot derive a figure from
  comes back as `COMBATANT_UNBUILDABLE` pointing at the *other* server, because whether a character
  is legal is not a question this one answers.
- **The fight's table comes off the sheets it is handed, and this server never reads a campaign.**
  It holds no account and cannot resolve a `CampaignId` — that is the design, not a gap — so the
  only route a house rule has into a fight is `CharacterSheet.CampaignTable`, written onto a
  character when it joins a game and carried by the export. `TryAgreeTable` decides which table the
  scene is under, once, out of every sheet plus the optional `table` argument, and `TableRules.From`
  turns the answer into what an `Encounter` is built with. Four cases and each is either on page one
  or in the refusal:
    - **Sheets that agree** set the table, and page one says so.
    - **Sheets that disagree** are `TABLE_DISAGREES`, naming both characters and the first setting
      they differ on. Two blocks that differ are two contrary claims about which game is being
      played; there is no honest way to pick one, and taking either measures a fight under rules
      half its combatants were not built for.
    - **A sheet carrying none beside sheets that do is accepted**, and it is named on page one and
      in the echo. **That asymmetry is the decision, and it is deliberate**: an absent block is
      *silence*, not a contrary claim. Refusing would make the commonest fight there is unfightable
      without hand-editing JSON, since a GM's Villain is built in the sandbox and joins no campaign.
      What a refusal would have protected against — a rule applied to somebody who never agreed to
      it — is answered by *saying so*, which is the discipline every table setting here is already
      held to.
      **But it is not the same silence every time, and the sentence has to say which.** An absent
      block means one of three things: no game at all, a game that plays the book, or a copy taken
      before the GM adopted anything — `CampaignJoin` writes the table into an empty field with
      `??=` and never afterwards, and `Inspect` reports that direction not at all (see
      [`browser.md`](browser.md), "The copy going stale is reported in one of its two directions").
      This server can separate the first from the other two, because `CampaignId` is on the sheet
      beside the block, and page one names the campaign rather than announcing the character as
      being at no table. Saying "carries no table" of a Hero whose game's rules simply never
      travelled would be this server inventing the reassurance a refusal was declined in favour of.
    - **A `table` argument beside sheets that carry one** has to agree switch by switch;
      a disagreement is `CALL_TABLE_DISAGREES` rather than a precedence rule, because whichever won,
      the other is a setting somebody chose and this server threw away.
  **Where it came from comes back inside `table` as `source` and `source_note`**, because
  `run_encounters` answers with no ledger and a rate is quoted with its table: two runs whose
  switches read alike may have got them off the characters or off an argument somebody typed.
  **`ImmortalityCost` is not read here and the policy says so once** — it is a creation-side price,
  so two sheets naming different prices for it is not a disagreement about anything a fight can see.
- **The sheets arrive as the stored payload and not as the `.json` export, and the strict reader is
  what makes that checkable.** The block is `CampaignTable`, spelled the way the rest of a character
  is; the export's snake_case `campaign_table` is a different document, and a sheet carrying it is
  `CHARACTER_UNREADABLE` rather than a character quietly read as being at no table. That refusal is
  the whole value of reading strictly here: a dropped house-rules block is a fight measured under
  the wrong game with an echo saying the table came from nowhere in particular, and nothing in the
  answer a reader could tell apart from a character that really is at no table. A wire fixture in
  `McpPlayServerTests` drives exactly that spelling, with the reader's own spelling beneath it as
  the control.
- **A tier the character rules do not have is `NO_SUCH_TIER`, and the opening ledger says which tier
  each character was built to.** `DerivedStatsCalculator.CalculateResolve` answers **0** for an
  absent or unresolvable tier — the honest answer for a figure it cannot derive, and a silent lie
  once that figure is a Hero in a fight, because a Hero at 0 Resolve buys no extra die, no reroll and
  no stabilise and nothing in the answer says the number was never computed. A misspelled
  `standrad` and an omitted `SelectedTierId` arrive by different routes and produced the same quiet
  zero, so both are driven. Whether the character is *legal* at that tier is still the other
  server's question; this one only refuses a tier it cannot look up. The ledger line cites
  `starting_resolve` (Ch.5 p.83), which is the entry that measures Resolve down from the Trait Cap —
  a reader forbidden to quote a number the ledger did not print is exactly the reader who needs that
  number's input printed.
- **A known switch with a value that is not a boolean is `BAD_TABLE`, naming the key and the
  value.** The unknown-*key* refusal was already there; this is the same reasoning one layer in, and
  it was missing. `"true"`, `1`, `"yes"` and `null` all failed `TryGetValue<bool>` and fell through
  to `false`, so a table that plainly meant to turn Wound Penalties **on** measured a game without
  them, the echo printed `false`, and nothing said the value had been thrown away — a client whose
  JSON layer stringifies booleans measured the wrong game every time. `gear_limit_rank` is the one
  setting that takes a number rather than a switch, so it is refused the other way round; a check
  that only ever demanded booleans would have broken it.
- **`ranges` on the public state is a list of pairs, and never the engine's key.**
  `EncounterState.PairKey` joins two ids with a literal **NUL** — right inside the engine, since it
  is the one character an id cannot contain, and a catastrophe as a JSON member name: the state
  shipped `"robot\0soldier"`, which a client splitting on a space reads as one combatant called
  *robot soldier* and a log or a terminal truncates at the NUL. It is now
  `[{"a": id, "b": id, "band": …}]`, built from the turn order so the separator is never parsed back
  out. The test asserts no NUL in any byte of the answer **and** that the pair is there naming both
  combatants — the first half alone is satisfied by an answer that stopped carrying ranges at all.
- **`openingRange` is read by name, never by `Enum.TryParse`.** That method also accepts the
  *numeral* of a member, and for a plain enum any numeral at all — so `"1"` opened a fight at
  Distant, a band nobody named, and `"99"` opened one at a `RangeBand` that does not exist, from
  which the echo printed `99` back and every range comparison downstream ran against an undefined
  value. `TryReadEnum` already compared wire names for the other five enums on this wire; this one
  did not, and the fix is to make it the same reader. Any enum added here goes through names.
- **A fight with fewer than two sides in it is `ONE_SIDED`, from both tools.** `Over` and every
  policy partition on `Combatant.Side` and on nothing else, so a fight where everybody shares a side
  is over before it starts and `run_encounters` answered `win_rate: 1.0` — a figure that looks
  exactly like a real one, quotable, reproducible, printed beside its N, its seeds, its policy and
  its table, and meaning nothing whatever. That is the worst answer this tool can give, because the
  whole apparatus around the number is intact. The commonest way to make one is to leave `side` off
  every entry, since the default is derived from the kind. **What is refused is one *side*, never
  one *kind*** — two Heroes on two sides is a fight p.73 prints and still measures.
- **Every argument name `PLAY-POLICY.md` prints in a code span is held to the schema of the running
  server.** The document told every conversation that `run_encounters` takes `max_pages`; the
  argument is `maxPages`, and `max_pages` is what comes back in the *answer* — which is exactly why
  the mistake reads as correct. A model following the document sent an argument the schema has not
  got, the SDK dropped it, and the run took the default page limit while reporting a `max_pages` the
  caller never asked for. The check reads the names out of `tools/list` over the transport, so
  renaming an argument in C# renames what the document is measured against. **A code span counts as
  being about an argument when it matches one with case and underscores removed** — narrow on
  purpose, since `hero`, `threat_rank` and `attack_the_weakest` sit in the same bullets and are not
  arguments of anything; it catches the failure that shipped, which is the right argument
  mis-spelled. Its control names the ten arguments the section undertakes to print rather than
  counting them, because a parse that had stopped finding spans would otherwise pass in silence.
- **`take_turn` on a fight that is over is `ENCOUNTER_OVER`.** `Over` means one side has nobody
  standing, and the server went on stepping past it: defeated combatants kept being rolled for, the
  page count kept climbing, and the ledger filled with lines about a fight already decided. Every one
  of those lines carries a real rule id and a real printed page, so nothing in the answer tells a
  reader they are looking at the aftermath — which is the single thing a ledger exists to make
  impossible. The refusal names the tool to use instead, because a refusal that only says no sends a
  model straight back into the same call. Its test *fights* the fight to its end and asserts it
  ended before asserting the refusal.
- **Each fight carries its own gate, and `take_turn`'s read-modify-write happens under it.** The
  class's doc comment used to say that `EncounterState` being immutable made two calls in flight
  safe. It does not: a turn is *read the held state, step it, write the result back*, and two of
  those overlapping on one encounter both read the same state — the second write discards the first
  turn while its caller is told `ok: true` and handed a ledger for a page the fight no longer has.
  Immutability stops the discarded turn corrupting the surviving one; it does not stop the discard.
  The gate is on `Held` and so is per encounter: two clients running two fights have nothing to
  serialise. **The guard for it is the reason `PlayTools` has a `midTurn` seam.** The first version
  fired sixteen turns at once and asserted their indices were 1 to 16 — against a build with the
  gate taken out it went red *one run in five*, because the window is microseconds wide, so four
  runs in five it reported green on a server that loses turns. The seam holds the first turn open
  inside the gate instead, and the second turn either gets in or waits; no clock is involved, and
  the guard is red every run. Its positive control is a turn on a *second* encounter driven to
  completion while the first is held — without that, "the second turn never got in" is also what a
  server that answers one call at a time looks like, and the same second fight is what bounds the
  race in place of a sleep.
- **Every problem code the encounter server can answer with is driven over the wire, and the list of
  them is read out of `PlayTools.cs` rather than kept beside it.** Nine of the twenty-nine were
  driven; twenty were written and never called. A refusal is the whole of what a model has to work
  with when a call goes wrong, and an untested one is a sentence nobody has read since it was typed
  on a branch nobody has taken. Each case asserts three separate failures — the payload says
  `ok: false`, the code is the one the case is filed under, and the message says something — over
  the fourth the whole file asserts, which is that it arrived as an answer and not as a protocol
  error. **The control is the point of the exercise**: a table of cases proves only that the cases
  in it work, so a `[Fact]` scans the source for `Problem("…"` and for the one code that is not a
  literal — `TryReadEnum` builds `"NO_SUCH_" + field.ToUpperInvariant()`, so its five codes come
  from the field names it is called with — and requires that set to equal the theory's. Adding a
  code to `PlayTools` and to nothing else is red. **Two of the codes need a doctored rules set to
  reach at all**: `ENCOUNTER_WOULD_NOT_OPEN` and `RUN_REFUSED` wrap a throw out of `Begin` and
  `RunToEnd`, and on the rules this repository ships there is no caller's fault left for either to
  throw — every one is refused by name before the engine is reached. What still reaches them is a
  rule the engine cannot apply, so both are driven over a play rules set whose
  `seize_initiative_gm_alternative` no longer prints the word "doubles" that `GmAlternativeFactor`
  reads, with the table switch that consults it turned on.
- **`run_encounters` refuses a seed whose last run would not be a seed, and a Challenge Level below
  zero is refused rather than clamped.** The runs are consecutive seeds, and `seed + runs - 1` is
  unchecked int arithmetic: from a first seed near `int.MaxValue` it wrapped, so the report printed
  a `last` seed *below* its `first` and the runs were taken on seeds that ran off the top and came
  back round — every one a real fight, none of them the fight asked for, and the answer reproducible
  only by repeating the overflow. For a tool whose whole product is a number quoted beside its
  seeds, a seed range that does not reproduce it is the worst shape the answer can take; the check
  is done in `long` so it cannot be the thing that overflows. The Challenge Level was the same fault
  in the other direction: `Math.Max(0, …)` read `-3` as `0`, the fight opened with the Adversity a
  Challenge Level of nothing buys, and the echo said `challenge_level: 0` — accepted, ignored and
  unannounced. Both guards are driven with the control beside them: the run of runs that fits
  exactly (last seed `int.MaxValue`) is answered, and a Challenge Level the tools do take is echoed
  back as itself.
- **Every `take_turn` state says what the fight reproduces from, and reads the defeat floor off the
  fight rather than looking the rule up again.** The seed and the Challenge Level were printed once,
  in the answer to `start_encounter` — and a conversation twenty turns into a fight is a conversation
  whose opening answer is a long way up, so a client that wanted to replay it had to go back and
  find it and a model summarising one had nothing in front of it to quote. Both come off `Held`, so
  they are what the fight is running under and not what this call asked for. In the same object,
  `defeated` is now computed from `Encounter.DefeatFloor`; `PublicState` used to read
  `damage.defeated_at_health` for itself, which is the engine's own figure spelled again somewhere
  the engine cannot see, and `defeated` is the one field a client reads to decide whether the fight
  is worth another call.
- **A side made only of Minions reports `mean_health_remaining: null`, not `0.0`.** Ch.4 p.77 gives
  a group of Minions one characteristic — Threat — and no Health, so the side's total added nothing
  for them and the report came back as a mean of zero: a side ground down to the last point in every
  run, which is the opposite of what the measurement may have found and is exactly the figure a
  balance question is asked about. `by_combatant` already answered null for a Minion group; this is
  the same honesty one level up. Its two controls are that the other side carries a number in the
  same answer and the Minions carry a count of the survivors, because "the field is null" is also
  what a report that lost the field looks like.
- **The `.mcp.json` launch is tested against a binary built from the code on disk, and it enters
  a tool body.** Two holes in one guard. It published only when `mcp-play-server/` was *missing*, so
  a directory published once and never again made it a test of a binary from another week — green
  while the registration, the tools, either engine, the shared arguments or the rules data had all
  moved on underneath it; it now compares every file under `mcp-play/`, `play/`, `engine/`,
  `mcp-shared/` and `data/rules` (all files, not just `*.cs`: the policy document is an embedded
  resource, `data/rules` is JSON, and the project files decide what is copied beside the binary)
  against a fingerprint of the sources the last successful publish was asked to build, recorded in
  `mcp-play-server/.published-from`; it publishes when they differ, and fails naming the file if
  they still do — the usual cause being the running server CLAUDE.md says to stop first, whose
  failed copy deliberately records nothing. `data/rules` belongs on that list for the same reason
  as the code trees, not a weaker one — `ProwlersAndParagons.McpPlay.csproj` copies both the
  character rules and `data/rules/play` beside the binary, and a rule edited and never republished
  is invisible to a running server exactly as a stale source file would be.
  **That question is about content, and asking it about modification times was a papercut three
  agents hit in one day.** The build is deterministic, so editing a source and restoring it byte for
  byte — what every mutation check here does — leaves the source newer than the binary while
  producing byte-identical output: `publish` skips the copy, the timestamp does not move, and the
  guard fails *again* telling the reader to publish, which is the one thing that cannot fix it.
  The workarounds were `rm -rf mcp-play-server` and `touch`, and a guard whose remedy does not work
  is one people learn to route around. **The character server's guard is still bare `File.Exists`
  and has never had this fault**; if it ever grows a staleness check, it grows this one.
  And it drove nothing but `initialize`, which the SDK answers before a
  line of `PlayTools` is reached: standard output was being judged over a program that had not yet
  run any of this repository's code, which is precisely the hole the character server shipped a stray
  write through. It now calls `start_encounter` on that launch — the call that finds both rules
  directories from the registration's own working directory and environment — and requires a
  `ledger` in the answer.
- **`PLAY-POLICY.md` says what a refusal actually is, and the claim is driven.** The document said
  "an error result with a reason", which is the half a client gets wrong: a refusal comes back as an
  ordinary *successful* tool result — MCP's `isError` flag is never set by either server — and the
  refusal is in the payload as `ok: false` with a `problem`. A client waiting for a protocol-level
  error reads `{"ok": false}` as a fight that started and then takes turns in an encounter that does
  not exist, and a model does the same thing in prose. The new section says it in the shape the
  character server's `QUESTION-POLICY.md` already uses, and one test drives both halves at once: a
  refused call comes back with `IsError` null and `ok: false`, a call that worked comes back the
  same way (the control — otherwise "the flag was not set" is a server that never sets it), and the
  document is asserted to carry both claims. Asserting the document alone is how it came to promise
  an argument the schema has not got.
- **Timing, so nobody has to guess whether a measurement is affordable.** 1,000 runs of a fight
  shaped like p.81's — a 12d Villain, two Heroes and a group of four Threat-6 Minions, book
  baseline, a 20-page limit — took **2.9 seconds** of wall clock *through the wire* as a process's
  first call and **1.8 seconds** warm, on a Release build on an M-series Mac, 2026-09-06. Both
  figures are quoted because the first one is the one a client actually sees: an MCP server is
  started for the session and the difference is the JIT. Mean 3.4 pages a fight. That is affordable enough that the
  refusal below 30 runs costs nobody anything. The 5,000-run ceiling exists for the other end: there
  is no progress and no cancel over this transport, so a typo asking for a hundred thousand is a
  session that looks broken.
