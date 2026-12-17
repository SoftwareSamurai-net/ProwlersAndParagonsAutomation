# Play rules

Read before touching `data/rules/play/`. This is the rules for *resolving an action*, which is a different store from the mechanics the character engine reads and is deliberately kept out of its way.

> Part of the guide set indexed by [`CLAUDE.md`](../../CLAUDE.md). Read that first; it carries the
> disciplines that apply whatever you are working on. **Open work lives in
> [`PROGRESS.md`](../../PROGRESS.md)** — this file records how things are, not what is left.

---

## What is in here, and what reads it

`data/rules/play/` holds the play rules as verified data: the whole of the book's play block, Chapters 3 to 5, printed pp.67–86 — and three files that are not from the play block at all. Eight files.

| File | Holds |
|---|---|
| `play_meta.json` | The dice model everything else is expressed in — pool, success map, the sub‑1d floor, automatic successes, net successes — plus the Introduction's book‑wide "half rounds up" rule (p.7) and the one printed exception to it |
| `challenge.json` | Every mechanic printed in Ch.3 Action, pp.67–72 |
| `combat.json` | Every mechanic printed in Ch.4 Combat, pp.73–79 — fifty‑one entries |
| `gritty.json` | Ch.4's ten optional Gritty Combat Rules, pp.79–81, plus the paragraph introducing them. The ten are each a `table_setting`; the paragraph is `narrative` |
| `resolve.json` | Every mechanic printed in Ch.5 Resolve and Adversity, pp.83–86 |
| `equipment.json` | Ch.6 Equipment, **pp.87–90 only**: the Gear Limit, its close‑combat exception, the options for raising it, how a Weapon Bonus is added to a roll, and the three weapons tables — sixty‑three rows |
| `environment.json` | Every mechanic printed in Ch.7 Environment, pp.105–109 — twenty‑seven entries and ten tables, ninety‑four rows between them. Disasters, energy, falling, hostile environments, suffocation, swimming, leaping, lifting, scorching, smashing, damaging cover, scenery as weapons, massive objects and toxins |
| `power_effects.json` | Ch.2 Characters, **eight Powers' play effects only**: the one pool of Resolve Alternate Form's forms share (p.21), the beings Animation brings to life (p.22), the defences Deflection and Evasion add (pp.26, 28), Luck's pool and its two uses (p.33), and what Ensnare, Mind Control and Stun take away from the character under them (pp.28, 35, 42). Not the Powers themselves — those are `powers.json`'s, for building — and not Luck's Control or Unbelievable Pros |

**`environment.json` is the whole of its chapter, and that is the difference between it and the file above it.** Ch.6 is nineteen pages of things a character *buys*, four of which a fight has to reach; Ch.7 is five pages of things that happen *to* a character, every one of which resolves during a fight — so the same question that admitted four pages of Chapter 6 admits all of Chapter 7. It is one file rather than two: the chapter's own opening names toxins alongside disasters and hostile environments as one subject, and `gritty.json` is split from `combat.json` because its entries are settings a table takes *before* play, which nothing here is. A second file would double the header, page‑range and heading guards while narrowing nothing, since both halves would carry the same pp.105–110 bound.

**`equipment.json` is here because a fight needs it and cannot reach it any other way.** `gritty_raised_gear_limit` states p.80's rule and points at Chapter 6 for the detail, transcribing none of it — so a fight that caps an attack made with a held item has the ceiling and not the bonus. `play/` may not read `data/rules/*.json`, and Ch.6's catalogue was never extracted into it anyway, so a figure Chapter 6 prints has to be here or nowhere. **What is transcribed is pp.87–90 and the header says so**: the chapter runs to p.104, and Armor, Shields, the equipment list, Custom Gear, Gadgets, Vehicles and Headquarters are all left out, because none of them is read by an attack. `EverySourceRefNamesAPageInItsOwnChapterOrTheGlossary` reads 87–104 as this file's bound, the same way it reads each other file's chapter.

**Exactly one project reads them, and `PlayPayloadTests` is why that is a fact rather than a sentence.** That project is `play/`, the second engine — see [`play-engine.md`](play-engine.md) — and it arrived in `PROGRESS.md` item 14's slice (d), after these files were verified rather than before. **The data was verified before anything trusted it**, which is the order the 141 Powers were done in and the order that made them trustworthy.

**This paragraph used to say "nothing reads any of them", and the claim narrowed rather than died.** `NothingInTheApplicationNamesAPlayRulesFile` scans exactly the trees it always did — `engine/`, `sheets/`, `cli/`, `web/` and `mcp/` — for any spelling of a play file's path, with comments blanked and a positive control that this project names every one of them. `play/` is excused because reading these files is its purpose, and the excuse has a control behind it: `TheSecondEngineIsTheOneProjectThatNamesAPlayRulesFile` requires the second engine to name **every** one of them — `PlayPayloadTests.PlayFileNames`, which is one list checked against the directory on disk before it is used for anything, so a file added to the store and left off it fails there rather than going unguarded — so an excuse for a tree that had stopped reading them would not sit there permitting the tree for nothing.

**What has not changed is the thing worth guarding.** A `PlayRulesRepository` wired into `engine/` compiles, passes, and quietly makes the character engine an authority on resolving an action; a host that named a file rather than holding a repository would be a host with a rule of its own. Both are still refused.

**`engine/` must not learn any of this.** `CLAUDE.md`'s settled list says why in one line: `engine/` is the authority on cost and validity and knows nothing about resolving an action. `PlayRulesRepository` therefore lives in `play/`, and `PlayContractTests` holds the arrow from the other end too: `engine/` and `sheets/` never name `play/`, and `play/` names neither `CostCalculator` nor `CharacterValidator`.

## Why a subdirectory, and not just more files in `data/rules/`

Three csproj files copy the rules data, and **every one of them globs `data\rules\*.json` — one star, non‑recursive**:

| Project | What it does with the glob |
|---|---|
| `ProwlersAndParagonsAutomation.csproj` | copies to the CLI's output directory |
| `mcp/ProwlersAndParagons.Mcp.csproj` | copies to the published MCP server |
| `web/ProwlersAndParagons.Web.csproj` | stages into `wwwroot/data/rules`, from where the deployed site serves it publicly |

So a file one level down reaches none of them, and the third row is the one that matters: **a file under `wwwroot` is a public URL.** The same reasoning already keeps the rulebook corpus out of the payload — see [`rulebook-corpus.md`](rulebook-corpus.md) — and the placement *is* the whole access control there too. Play rules are not secret, but they are a store no visitor's browser has any use for, and shipping them would put the whole of Chapters 3–5 into every first page load for nothing.

**That claim is proved rather than asserted.** `PlayPayloadTests` reads the three globs as source and refuses a recursive one — in either separator, so a rewritten `data/rules/**/*.json` fails as a recursive glob rather than as "the extraction has stopped matching", which is a message that sends the reader to fix the wrong thing. It expands the glob the way MSBuild does and requires the result to hold no play file, and checks the staged and copied output directories on disk. Do not "tidy" `data/rules/play/` back up a level, and do not change a glob to `**` for convenience.

**`web/wwwroot/data/rules` is not always on disk, and the check does not skip when it is absent.** That directory is written by `web/`'s build, and the engine test project does not reference `web/` — a solution-wide `dotnet test` stages it only because the bUnit project pulls `web/` in. So when it is missing the expectation is built from `web/`'s own `RulesDataFile` glob instead, which is what MSBuild *would* stage, and the failure message says which of the two it read. A check whose answer is "run a build first" is a check nobody runs.

Adding a play rules file therefore needs **no** change to `RulesRepository.DataFileNames` — that list is the contract for a host that loads the *character* rules over HTTP, and a play file must never appear on it. It goes on `PlayRulesRepository.DataFileNames` instead, which is the same contract for a host that wants the play rules; `PlayRulesFileCoverageTests` requires the two lists to share no file at all.

## The one narrow exemption: `web/` may show `resolve.json`, and nothing else

The owner's ruling, and it is a ruling rather than a reopening of the placement argument above:
`web/` may stage and read **`data/rules/play/resolve.json` alone**, for a Resolve and Adversity
quick reference at `/reference/resolve` — see [`browser.md`](browser.md) for the page itself. No
other play file gets the same treatment, and the reasoning that keeps the rest of this store out
of a browser payload is unchanged; this is one file, named once, for one reason.

**The narrow shape of the exemption, in three parts:**

- **Staged by an explicit single-file item, not a widened glob.** `web/ProwlersAndParagons.Web.csproj`
  still globs `data\rules\*.json` with one star, exactly as `NoProjectGlobsTheRulesDirectoryRecursively`
  requires; `resolve.json` is copied by a second, separate `Copy` naming that one file, so the
  property this store's placement rests on — a single star never descends — stays provably true
  of the glob that would sweep everything else in if it ever changed.
- **Read by its own reader, not by `RulesRepository`.** `ResolveReferenceReader` is a small,
  strict, *display-only* reader in `web/Services/`: `JsonUnmappedMemberHandling.Disallow`, so a
  field this file gains that its models do not name throws rather than silently going unread. It
  computes nothing — no cost, no rank, no derived stat — and feeds nothing back into a character.
  `play/`'s own `PlayRulesRepository` is still the only thing that reads this file to *resolve*
  anything.
- **Fetched lazily, not at boot.** Unlike the character rules, which `Program.cs` fetches before
  the first render because the engine cannot answer a half-loaded question, nothing about this
  file is needed before somebody actually opens the reference page — so the reader fetches it the
  first time that page asks, and caches it for the rest of the visit.

**`PlayPayloadTests.NothingInTheApplicationNamesAPlayRulesFile` is narrowed to match**: under
`web/`, and nowhere else, it removes the one whole path — `rules/play/resolve.json`, in either
separator — before it scans. Nothing shorter is exempt. The directory spelled on its own, another
file under it, or `resolve.json` on its own are all still faults under `web/`, and every other tree
(`engine/`, `sheets/`, `cli/`, `mcp/`) is still forbidden all seven tokens, the exempt path
included. **So the path is spelled whole, and must be**: the first build split it across two
constants and two MSBuild properties so the scan could not see the directory, which reached the
exemption by hiding from the guard rather than by being what it permits — and a split spelling
now fails on the bare file name it leaves behind. The exemption carries its own positive
control, the same shape `TheSecondEngineIsTheOneProjectThatNamesAPlayRulesFile` uses: `web/` is
required to actually name `resolve.json` somewhere, or the allowance would excuse a tree that had
stopped reading the one file it exists for.

## The closed `verified_fields` list

Same discipline as `powers.json`: verification is tracked **per field**, not with a boolean, because a single flag drifts and 27 Power entries once sat unflagged with wrong costs. Each file's header declares the vocabulary and both files must declare the same one:

```
trigger · roll · threshold · effect · duration · cost · description
```

An entry's `verified_fields` must be non‑empty, must be a subset of that list, and must include `description` — the one field that is *written* rather than transcribed, and therefore the one most easily left unchecked.

**And a claimed word has to answer to a key the entry actually carries.** `VerifiedFieldKeys` maps each word to the JSON keys it may cover, and a claim no key can answer goes red. That found three: both band tables declared `threshold` while carrying only net‑success bands — which is the figure left *after* a threshold has been subtracted, not a threshold — and `assisting` declared `trigger` with nothing trigger‑shaped on it. The map is deliberately generous everywhere except `threshold`, because widening it to admit the bands would have made the check say nothing.

## Every fact field is compared, and a reflection walk proves it

`EveryFieldInAPlayRulesFileIsReadByTheTestModels` used to be read as the coverage guarantee. It is not, and it is now called `…DeserializesIntoATestModel`: **loading a value is not verifying it.** An adversarial pass found around twenty fields that deserialized perfectly and were compared to nothing at all — `gm_is_opponent_when_unopposed`, `sixes_explode`, `regain_consciousness`, `wing_it_is_endorsed` and the rest — every one of them reading as verified data with nothing behind it.

`EveryFactFieldOfEveryEntryIsComparedAgainstTheRulebook` walks the test models by reflection and requires every leaf below an entry's envelope to be one of three things:

| | |
|---|---|
| **transcribed** | registered in `CanonicalChecks` against a value in `CanonicalChallengeRules`, which carries the printed sentence in its own comment |
| **derived** | listed in `DerivedPaths` — this project's reading, proved by a named test that *computes* it from transcribed values |
| **prose** | `what_this_is`, `note`, or any `*_note`, asserted non‑empty and nothing else |

Anything else fails, naming the path. **Prose is identified by a naming rule rather than an exemption list**, because a list of "this one is only descriptive" is exactly how twenty fact fields came to be unchecked.

Two properties are load-bearing. The walk carries a **positive control** on itself — it must find at least 90 leaves, against 98 today — because a reflection walk that stopped finding properties would report no faults and prove nothing. And `TheCoverageWalkReportsAFieldNothingComparesToTheRulebook` is its **negative control**: an unregistered field on a throwaway record is fed to the same classifier and must be reported, with the two prose spellings beside it passing. A classifier that faulted nothing would satisfy the main test perfectly.

**What the walk cannot see is a field whose value is null**, since a null leaf and an optional shape an entry does not use are the same thing to reflection. `arduous_exchanges_max` is the only one, and it is asserted by name.

Every entry also carries a `source_ref` in the existing spelling (`"Ultimate Edition, Ch.3 Action, p.67"`) naming a page in its **own** chapter — 67–72 for the two Chapter 3 files, 73–82 for `combat.json` and `gritty.json`, 83–86 for `resolve.json`, 87–104 for `equipment.json`, 105–110 for `environment.json`, 13–65 for `power_effects.json` — or p.7 for the Glossary's rounding rule. `EverySourceRefNamesAPageInItsOwnChapterOrTheGlossary` reads the bound per file rather than per directory, because one 67–86 window across the store would accept a Chapter 4 page in either chapter's file and a Chapter 3 page in Chapter 5's.

**Chapter 4's and Chapter 5's entries carry a `printed_under` as well, and it is checked against the corpus rather than against a constant.** A page in a six‑page chapter is a wide target; the heading the mechanic was transcribed from is a narrow one. `EveryEntryNamesAHeadingPrintedOnThePageItCites` requires the value to be a heading the extractor found *on that page* of `ch05-resolve-and-adversity.json`, so a wrong page and a wrong heading both fail, and the field is exempt from the canonical walk only because that check is the stronger of the two.

`EveryChapterFourEntryNamesAHeadingPrintedOnThePageItCites` does the same for `combat.json` and `gritty.json`, and **checks the two files together on purpose**: they are one chapter split by what a rule *is* rather than by where it is printed, so three of the Gritty headings sit on p.79 beside two of the ordinary ones, and a check scoped to one file would accept a Gritty rule citing a combat heading and the other way round. Its negative control is the pair the chapter itself invites confusion between — p.79's Gritty `ACTIVE DEFENSES` against p.75's `ACTIVE AND PASSIVE DEFENSES`. **One entry's heading does not cover the whole of it and says so**: `pages_and_turns` takes what a page is from p.73's `EDGE` and the sentence that ends a page from `ACTIONS` beside it, so it carries a `printed_under_note`, and `TheOneEntrySplitAcrossTwoHeadingsSaysWhereItsOtherHalfIsPrinted` requires both that the note is there and that it is the only one — a second entry quietly acquiring the same narrowness is a second unrecorded reading.

## `corroborated_by`, and the three rules the book prints twice

Chapter 1's summary reprints three of Chapter 3's rules — the Challenge Rolls bands and the success rule on p.9, the Thresholds table on p.10 — and two of Chapter 5's, on p.11. Refusing those pages under the range rule would have thrown away **the only place in the book where a value here is printed a second time**, so an entry may carry a `corroborated_by` list, and a reference on it must name a page *outside* its own chapter's range: a second citation of the same chapter is not a second printing.

**It is not a decorative citation.** `TheThreeRulesChapterOneReprintsAgreeWithTheTranscription` reads Ch.1 out of the corpus and finds each row there — and **derives the printed row from the canonical record rather than typing it out again**. A threshold row prints as `Superhuman 6 to 8` or `Godlike 12 or more` exactly as its min, max and null ceiling say it should; a band prints as `−1 to 0 Opponent with Embellishment` exactly as its bounds, outcome and embellishment flag say; the success clause is built from the canonical map's own faces. So a wrong value in `CanonicalChallengeRules` builds a string Chapter 1 does not contain, and typing the expected strings out would only have added a fourth transcription to disagree with.

**Chapter 4's three come from Chapter 2 rather than Chapter 1**, and are checked the same way by `ChapterTwoReprintsTheThreatRanksTableAndTheTwoFormulas`. Ch.2 p.13 prints the Threat Ranks table Ch.4 p.77 reprints, and Ch.2 p.60 prints the Edge and Health formulas Ch.4 pp.73 and 75 restate. Each printed row is *built* from the canonical record — a Threat row prints as `Civilians 2d` or `Super 7d or More` exactly as its category, floor and null ceiling say it should, and both sentences are rebuilt out of the operand list parsed from the formula string — so a wrong value builds a string Chapter 2 does not contain.

**Chapter 5's two are checked the same way**, by `ChapterOneReprintsTheAdversityRateAndTheShapeOfTheResolveTable`. The Adversity rate is formatted out of the canonical number — "1 point of Adversity per Hero" is built, not typed — and the *direction* of the Resolve table is computed from its own rows: more room under the cap pays more, so the test looks for "the more powerful you are, the less Resolve you have", and a table that had been inverted would look for a sentence p.11 does not contain.

This is the same argument as the fixture rule below, one step weaker and one step wider: a worked example proves the whole chain on one case, and a second printing proves three tables outright.

## A reading of the page is not a transcription of it: label it, and derive it

`CanonicalChallengeRules` has the same standing as `CanonicalPowers` — **it is the rulebook** — so a value that is this project's reading rather than the book's words has no place in it, and no place in an entry's transcribed rows either.

The Thresholds table is the case that made the rule. The book prints two columns, Difficulty and Threshold; **"the GM chooses inside this row" is nowhere on the page.** It was nonetheless a `gm_discretion` boolean on every row of `challenge.json` and a field of the canonical `Threshold` record, which made a reading look like a third printed column and put it behind the "do not edit this to match the code" notice.

It is now one `interpretation` object beside the table, saying in its own first field that it is ours. **And its value is derived rather than typed**: `TheRowsLeftToGmDiscretionAreExactlyTheOnesPrintedAsARange` computes the list from the rows whose printed threshold is a range — Superhuman 6 to 8, Legendary 9 to 11, Godlike 12 or more — and compares. The version it replaced asserted `Assert.Equal(3, …GmDiscretion)`, which is a count agreeing with the table by coincidence and would go on agreeing after somebody widened a row.

**Chapter 5 shipped the same mistake once, and it is the reason to state the rule as a rule.** `cost_per_point_shared: 1` sat in `spend_assisting_allies` as a transcribed cost, with `SharePointCost = 1` in `CanonicalResolveRules` under the quote it supposedly came from. p.84 prices exactly one share — two points of Resolve for every point shared, and only for a giver who could not actually be assisting — and "as many points as you wish" says how many may move, never what one costs. So the par rate is an inference from the penalty, and the canonical comment was claiming a quote contained a value it does not. It is now an `interpretation` on the entry with the inference stated in its own first field, `ambiguity` says the rate is not printed, and `TheParShareRateIsInferredFromThePrintedPenaltyRate` derives it: the stated rate is a doubling, so par is half of it, and a change to the printed penalty has to move the reading with it.

So: **a derived field is named as derived, kept out of the transcription, and asserted from the transcribed values it is derived from.**

## Descriptions are ours; the book's words are the corpus's

The rule from [`rules-engine.md`](rules-engine.md) applies here unchanged: **a `description` in `data/rules/` is original text written from the entry, never rulebook prose.** The printed text lives in `data/rulebook/` under a permission that does not travel with a fork.

The guard is stronger than a sentence comparison, because the realistic failure is a description built *around* a lifted clause rather than one pasted whole: `NoDescriptionRepeatsARunOfTheBooksOwnWords` fails on any run of **ten consecutive words** shared with Ch.3 or the Introduction, after reducing both sides to letters and digits so re‑punctuating a lifted clause does not dodge it. It carries a positive control — a phrase taken out of the corpus must be *found* in the corpus — because a normaliser that quietly produced an empty haystack would otherwise pass every assertion while checking nothing.

## `ambiguity` is a field, not a comment

Where the book is genuinely unclear, the entry says so in an `ambiguity` string. **An ambiguity nobody wrote down becomes an implementation decision nobody made** — a simulator simply picks a reading, and from then on the choice is invisible. Four are pinned by name because they change results:

- **The sub‑1d floor is reachable by several routes** (the GM's ±4d, Ch.4's wound penalties, the one‑shot Defining Moment's −2d) and nothing says whether they sum before the floor applies once or are floored as each lands.
- **Automatic successes are priced in pairs and the book never addresses an odd pool.** The printed example is 12d taking 6, which is even and settles nothing.
- **"Extra" net successes in a group action has two readings** — the amount above 3, or the whole total once it passes 3. On 5 net successes that is the difference between giving away 2 and giving away 5.
- **The one‑shot Defining Moment may replace the permanent rank loss or be paid on top of it.** The paragraph opens by calling Defining Moments "even more debilitating" in a one‑shot, which reads additively; the only *instead of* the page prints is its closing sentence, which is about **ordinary** games, where the GM *may* offer the swap. So the replacement is stated exactly where it is optional and unstated where it would be the rule.

**The fourth is here because it had been decided instead of recorded.** The entry carried `replaces: "the permanent 1d Ability reduction"` as a fact field, and a test named for that trade asserted nothing of the sort. What is a fact is now `ordinary_games_option` — offered, replacing, and not compulsory, which are the three halves of the one sentence that says any of it — and the reading for one-shots is in `ambiguity` where it belongs. **A fact field is a claim that the page states the thing**; when it does not, the field is the wrong container no matter how likely the reading.

## The fixture rule: pin an example the authors worked through

Everything else in `PlayRulesDataTests` compares one transcription to another, and **two transcriptions can agree and both be wrong**. So each chapter's data has to be exercised by at least one worked example printed in the book.

Chapter 3's is the arm‑wrestling exhibition under the Challenge Rolls table (p.67). Citizen Soldier declines to roll his 12d and banks 6; Gatecrasher rolls `1,2,2,2,3,3,3,5,5,5,6,6` for 7; 1 net success puts him in the Actor‑with‑Embellishment band. The test counts those twelve dice **with the success map the JSON ships**, divides by **the JSON's own automatic‑success rate**, and looks the result up in **the JSON's own band table**, so the whole chain has to be right to reach the printed answer. It asserts the roll is twelve dice first, because a fixture that quietly lost one would still produce *a* number.

Chapter 5's is the Adversity example under Challenge Level (p.85): four Heroes, a Challenge Level 2 scene, eight points to the GM. The award is **computed from the data file's own `award_factors` and `award_operation`**, so dropping the party size from the factor list gives 2 and turning the product into a sum gives 6 — only the transcription the book prints gives 8.

The counting function is a test helper and is deliberately still one now that the simulator exists: `play/Rules/SuccessCounter.cs` is the engine's, and the two reaching the same answer from the same JSON on the same twelve printed dice is a second witness rather than a duplication to tidy away. `PlayWorkedExamples` replays this example through the engine's own path for exactly that reason.

## Chapter 4: the fight, and the ten switches beside it

`combat.json` holds fifty-one entries for pp.73–79 and `gritty.json` eleven for pp.79–81 — the ten optional rules and the paragraph that offers them. They are two files rather than one because the Gritty rules are **settings for a whole table**, taken or not taken before play, where everything in `combat.json` is a thing that happens during one. `TheTenGrittyRulesAreEachATableSetting` names the ten by id and requires the eleventh, `gritty_overview`, to be the only entry that is not one, because a rule quietly dropped from the file would leave every other test green.

**`kind: table_setting` is not what puts an entry in `gritty.json`, and reading it that way is a trap the chapter sets.** `combat.json` carries one of its own: `seize_initiative_gm_alternative`, p.73's offer to the GM of a different effect for the same point of Resolve, which is a choice a table makes and not a thing a character does on a page. It is in `combat.json` because it is printed in the ordinary rules and is not one of the ten optional ones — **the file boundary is the book's, and `kind` describes the entry**. That is why the test lists ten ids rather than selecting on `kind` across the store.

**Chapter 4's printed range runs to p.82 and its text stops on p.81.** The corpus extracts sections for pp.73–81 only, so the `pp.73-82` in both headers' `source_ref` is the chapter's range and not a claim about p.82 — which each header now says, the way `resolve.json`'s already said it about p.86. `TheHeaderSaysWhatWasDeliberatelyLeftOut` checks all three.

**The chapter's worked fight is not an entry, and that is the point.** A worked example is not a mechanic; it is the thing that proves the mechanics, and `TheExampleOfCombatOnPageEightyOneResolvesThroughTheData` steps six of its rolls through the JSON's own tables — the damage rate, the Grappling table, the Minion rate, and then, for its last roll, Chapter 3's narrative-control bands. That is the only fixture in this store that crosses two chapters' files, and it is the strongest thing here: two transcriptions can agree and both be wrong, and the authors' own arithmetic cannot.

**Two of its steps were answering their own question, and both are now read out of the data.** The turn order sorted three Edge scores and then *appended* the Minions, so "Minions act last" was the fixture's assumption rather than `tie_break.minions_act`'s claim — the field now decides where they go, and a file that moved them to the front builds an order p.81 does not print. And the Minion count asserted `MinionsPresent == Math.Min(couldDefeat, MinionsPresent)`, which is true for any `couldDefeat` at or above four: the step is meaningful only because the rate's allowance *overshoots* the mob, so the overshoot is asserted first as the positive control, and the capped answer is required to differ from the uncapped one. "Our Hero could have defeated up to five … turns these four into scrap metal" is exactly that shape, and it is the reason this roll is in the fixture at all.

Five more of the chapter's printed examples are pinned the same way — p.74's movement, p.74's chase, p.76's Mind Control and the escape from it, and p.79's Clint Castle, who is killed at exactly −5 and saved at −4.

**Clint Castle is also where the page contradicts itself, and both halves are on record.** p.79 says a spent Resolve reduces the damage "to 1 point below this fatal threshold" — one point further from zero, −6 at Clint's −5 threshold — but the worked example two sentences later leaves him at −4, one point *above* it, alive. `gritty_fatal_damage.resolve_reduces_damage_to` carries the printed word, because `gritty.json` is the rulebook and not a repair of it; its `interpretation` carries the reading the arithmetic supports, and its `ambiguity` names the contradiction between them. `TheFatalDamagePrintedWordAndItsWorkedExampleDisagree` reads both the word and the example's own three figures out of `ch04-combat.json` rather than off the canonical file, so it fires if the corpus is ever re-extracted differently, and `TheFatalDamageExampleOnPageSeventyNineComesOutAsPrinted` picks its rescue direction from the interpretation rather than assuming it, so mutating either the fact field or the interpretation moves the fixture.

### Three readings, and each one is derived from something the book does print

Chapter 4 prints three figures it never actually states, and all three are `interpretation` blocks rather than fact fields, for the reason `challenge.json`'s Thresholds table established: **a fact field is a claim that the page states the thing.**

| Reading | Where it comes from | Proved by |
|---|---|---|
| A special effect's duration rounds **up** | `play_meta.json`'s book‑wide rule (p.7); p.76's own example turns 5 net successes into 3 pages | `TheSpecialEffectExampleOnPageSeventySixComesOutAsPrinted` |
| Breaking free reduces a duration by half your net successes, rounding **up** | the same rule; p.76's example removes 2 pages for 3 net successes | `TheBreakFreeExampleOnPageSeventySixComesOutAsPrinted` |
| A Health average rounds **up** | the same rule; `DerivedStatsCalculator.CalculateHealth` already does it | `TheEngineComputesTheHealthThisChapterPrintsIncludingTheRounding` |

**Each of the three computes the other direction too and requires it to be wrong**, which is what stops the derivation from being a restatement. Rounding a special effect down gives two pages where p.76 prints three; averaging Toughness 3 with Might 4 downward gives 3 where the engine gives 4.

**A fourth is about grammar rather than arithmetic, and it replaced a fact field that had settled the question flat.** p.81 reads "Whenever you are down to 0 Health or less (which is possible when using the Fatal Damage rules)" — the parenthetical hangs off the whole phrase, and `gritty_wound_penalties` recorded that as `zero_or_less_is_reachable_only_with: "the Fatal Damage rule"`. Exactly 0 needs no optional rule at all: p.75 defeats a character once their Health falls to 0, in any fight. So the flat reading made the −4d band unreachable in an ordinary game and left a defeated character's rolls unpenalised. The fact field now carries p.81's clause as printed, the reading is an `interpretation`, and `TheWoundPenaltyParentheticalCoversTheNegativeHalfOfItsBand` derives its boundary from `combat.json`'s own `damage.defeated_at_health` — with both printed sentences read out of the corpus, so the derivation is against the book rather than against two of this project's files agreeing with each other.

There is a fifth, and it is about duration: p.73 offers the GM an **alternative effect** for the same 1 Resolve that seizes the initiative, and attaches no duration to it. `seize_initiative_gm_alternative` therefore carries no duration of its own; its `interpretation` names the entry it inherits one from, and `TheGmAlternativeToSeizingTheInitiativeInheritsThePurchasesDuration` requires that entry to exist and to have one. **These two values are here because Chapter 5's slice sent them back.** `resolve.json`'s `spend_combat` had carried them as though p.84 stated them; it does not, p.73 does, and the guard written over that file is what found it. The same test checks that Chapter 5 still defers rather than transcribing.

### Tough Minions is the one place in the book where a half goes down

`play_meta.json` has recorded that since the Chapter 3 slice, as the single exception to the Glossary's rounding rule, with the rule itself left to Chapter 4. It is now here: 1 Minion per **2 full** net successes, "note that you are rounding down in this unique case".

`ToughMinionsIsTheOnePlaceAHalfGoesDownward` asserts the pair together and by name, because **either half alone is a statement about a file rather than about the book** — a rounding rule with no exception recorded, and an exception with no rule to except from, would each pass on their own. The printed example separates them: five net successes defeat two Minions, and the book-wide direction would defeat three.

**"One place" means the one the book *names*, and the test says so because the other reading is wrong.** Slow Healing's Medicine roll heals "1 point of damage per 2 net successes rolled" (p.80) — the identical construction — and p.80 prints no direction for it at all. Tough Minions is the exception because p.81 spells its direction out; Slow Healing is **silent**, which is a third state, neither the book-wide rule confirmed nor a second exception. So `gritty_slow_healing` carries an `ambiguity` saying the direction of an odd Medicine roll is unstated, the test asserts that silence beside the exception it is not, and both `CanonicalGrittyRules.ToughMinions` and the exception count's failure message say which claim is being made. Read as "the only rate of this shape", the name would settle a question the book leaves open.

### The two figures the character engine already computes

Chapter 4 prints the Edge formula (p.73) and the Health formula (p.75), and `DerivedStatsCalculator` has implemented both since long before this store existed — so this file reads into `engine/` twice, the same way `resolve.json` does once for the Resolve table. `TheEngineComputesTheEdgeThisChapterPrints` and `TheEngineComputesTheHealthThisChapterPrintsIncludingTheRounding` hold each pair to one answer.

**The expected figure is built from the file's own formula string, not from arithmetic written in the test.** The operand names are parsed out of `edge = perception + max(agility, intellect)` and looked up on the sheet, so a formula naming Willpower instead of Intellect computes a different number and fails, rather than agreeing with a hard-coded expression that happens to say the same thing. Both are reads and they stay reads: nothing wires the engine to these bytes.

### The ambiguities, and the one that is about the corpus

Eight are pinned by name, and the last three are all the same fault: **a sentence that hedges, and a transcription that did not.** A field is a claim that the page states the thing, so an unquantified "high ranks", a parenthesis whose reach is unclear, and "but that's about it" each have to be recorded as printed, with the gap in `ambiguity` beside them.

- **The Throwing table opens at 3d and the formula beside it floors at 0d**, so a throwing rank of 0d, 1d or 2d is reachable in play and printed nowhere. Either the sentence above the table applies and the throw reaches Close Range, or a figure below the table is not a throw the table describes.
- **The Minion group bonus "does not apply when determining whether an attack can penetrate cover or harm characters using Powers like Armor or Force Field"** — but both are decided by the very attack roll the bonus is granted to. Read strictly it asks for two attack totals against one defence roll, and the page offers no such mechanism.
- **The GM's alternative to seizing the initiative** has no stated duration, and no page says whether the GM's choice between the two effects is fixed for a table, for a campaign, or taken per purchase. Chapter 5 raised the same question from the other side and left it open.
- **Slow Healing's Medicine rate halves without saying which way.** "1 point of damage per 2 net successes rolled" is Tough Minions' construction minus Tough Minions' sentence about rounding, so an odd roll goes up by the book-wide default or down by analogy, and p.80 says neither. See the Tough Minions section above.
- **Wound Penalties' `ambiguity` records an extraction fault as well as a rules one**, because a reader comparing the entry against an older corpus would find the heading and not the rule. See below.
- **Movement's open-terrain allowance is offered to "characters with Travel Powers at high ranks" and no page says what a high rank is.** The rule it relaxes prints 6d, but that figure buys the *ordinary* allowance, so reading it in here would make one rank buy both. It was recorded as `open_terrain_gm_may_allow_range_classes_per_page: 3` — a bare number that dropped the floor, the terrain condition and the rank condition all at once; it is now a min of 2, a max of 3, the qualifier, and a GM-discretion flag.
- **The Minion cap is printed as a parenthesis on the area-attack clause and reads wider than where it sits.** "2 Minions per net success rolled when using an area attack (up to the number of Minions in the area of effect or within reach)" — "or within reach" is the phrase for an ordinary attack, not an area one. The field is `area_attack_capped_by`, filed where the parenthesis is printed rather than promoted to the whole entry, and the ambiguity says the ordinary rate is left uncapped in as many words.
- **"But that's about it" is not "and nothing else".** p.78 grants a partially surprised target their active defenses and then declines to say what else, if anything, they keep. `partial_surprise_keeps` carries the grant, `partial_surprise_limit_printed_as` carries the hedge in the book's own words, and the closed reading the field used to assert is gone.

### The two extraction faults this slice fixed

The corpus filed p.81's `WOUND PENALTIES` heading under the Example of Combat's, as one section called `EXAMPLE OF COMBAT — WOUND PENALTIES` — the tenth Gritty Combat rule and the worked fight merged, with the qualifier inverted. **The prose was never damaged; only the heading was**, which is why it survived: both halves read as English.

**Splitting that section off then exposed a second fault underneath it, in the same block.** The Example of Combat prints as ten paragraphs and arrived as one 3,361-character run with no `\n` in it at all, because every line of a full-width block was handed a null leading gap — a full-width line was treated as having no comparable predecessor, the way a column *resuming below* one genuinely does — so `ParagraphJoiner` had nothing to measure. It is the same shape as the heading fault and it survived for the same reason: the words were all there, in the right order, and only the structure was gone. A full-width line is now measured against the lowest line of the band it closes, or against the full-width line before it; the column resuming below one still gets nothing, deliberately, because its top is half a page from where that column left off and inventing a predecessor there would put a break inside a sentence. `TheExampleOfCombatKeepsItsTenPrintedParagraphs` pins the result.

Both are reading-order faults rather than heading-recognition ones, and both are fixed in the extractor rather than worked around here — `data/rulebook/` is never hand-edited. The rules, the third defect the heading fix also repaired on printed p.107, and the one case the positional rule cannot tell apart are in [`rulebook-corpus.md`](rulebook-corpus.md).

## Chapter 5: two currencies, and the one place this store touches `engine/`

`resolve.json` holds twenty-eight entries across pp.83–85 — the chapter's printed range is 83–86 and p.86 carries no chapter text, which the header says so nobody goes looking for it.

**Every spend is keyed to who holds the pool, and that is `CLAUDE.md`'s settled rule turned into data.** "Only Heroes have Resolve; the GM gets Adversity, spendable on any NPC" was a sentence in a list of things not to re-litigate; it is now a `who` field on each of the twelve spends, `hero` or `gm`, both values transcribed from the chapter's own words (p.84 "Because only Heroes have Resolve", p.85 "As the GM, you have … Adversity"). `EveryResolveSpendIsTheHerosAndEveryAdversitySpendIsTheGms` checks it — **and does not trust the id prefix to do it**, because a spend renamed out of `spend_`/`adversity_spend_` would escape a check built on the prefix alone.

**The cross-check that replaced the prefix reached only nine of the twelve, which is why every spend now names its `currency`.** Keying on the cost field — `cost_adversity` is the GM's, `cost_resolve` is a Hero's — says nothing about a spend that prints no cost, and three do not: `spend_combat` defers its costs to Ch.4, `spend_using_powers` charges whatever the Power asks, and `adversity_spend_anything_resolve_can` charges whatever it is imitating. All three were still keyed by their id alone. So `currency` is `resolve` or `adversity` on every spend, transcribed and compared against `CanonicalResolveRules` like any other fact, and the test reads that field rather than the id: rename a spend and drop its `who` and it fails on the entry, not on the naming convention. Where an entry *does* print a cost, the cost and the declared currency have to agree, so the new field cannot drift away from the number beside it.

**The Resolve table is the one mechanic in `data/rules/play/` that the character engine already implements**, so this is the one file here that reads into `engine/` — once, in a test. `DerivedStatsCalculator.CalculateResolve` has computed `(TraitCap − highest relevant rank) × 2` since long before this store existed, and until now the two statements of that rule were unconnected. `TheEngineComputesTheTableThisFileRecords` builds the expected figure out of the *shipped JSON's* rate and pivot and compares it with the engine's answer at three ranks. It is a read and it stays one: nothing wires the engine to these bytes, and `NothingInTheApplicationNamesAPlayRulesFile` still fails if anybody tries. Chapter 5 states the base only — Determination and the Condition/Plot Hook Flaws are Chapter 2's additions to the same figure, and the entry's `ambiguity` records that the chapter never says whether its table is the whole of a character's opening pool.

**All eleven printed names are cross-checked against `powers.json`, and ten of them are checked as exemptions.** `EveryPowerChapterFiveNamesAsExemptIsExemptInTheRulesData` resolves each printed name to its entries — 26 of them, because "Super Senses" is sixteen — and for those ten requires `DerivedStatsCalculator.ResolveAffectedByPower` to answer false, via an explicit `affects_resolve` or via the Movement/Sensory category default. One printed name needs a mapping and **it lives in the test, not in the data**, because it is a reading: the book's "Swinging" is `swing_line` in the rules data. The data transcribes the printed names and nothing else.

**The eleventh is Expertise, and it is not an exemption, so it is not checked as one.** p.83 reads "Expertise (except for combat skills)": what the page governs is the *purchase*, and `affects_resolve: false` on the entry is only the default the carve-out is an exception to. Requiring `false` of that flag would be satisfied by an engine that had **lost the carve-out entirely** — the flag is exactly what stays put when the rule is deleted. So the loop asks that one entry per selection instead, both ways round: nominated to a Talent it is exempt, and nominated to one of the Abilities in `affects_resolve_when_nominated` it counts. A counter asserts that branch was actually taken, or the paragraph would describe a check that did not run.

**That carve-out was a recorded divergence and is now closed.** `powers.json` used to carry one Expertise entry with one unconditional `affects_resolve: false`, a single flag with no room for the nomination, so the engine exempted every Expertise there is. The cross-check had required `false` for all eleven — which made a green suite **ratify** an answer the page contradicts — and was then narrowed to ten, with `ADivergenceTheEngineCannotYetExpress` asserting the gap on purpose and **written to fail when it closed**, because a divergence recorded as a test that would still pass after the fix is one nobody notices was closed. It fired, and the carve-out landed in `engine/` and `powers.json`: `affects_resolve_when_nominated` names the nominations that overturn the default, `DerivedStatsCalculator.ResolveAffectedBySelection` reads it, and the divergence test was replaced by `AnExpertiseNominatedToACombatSkillCountsTowardsResolve`, which asserts both sides on one sheet — 0 Resolve nominated to Might, Agility or Willpower, 12 nominated to Science.

**This store carries the book's silence and not the reading, which is the line between the two files.** `resolve_exceptions`' `ambiguity` says that p.83 never defines a combat skill — the phrase is used once in the whole book — and points at `powers.json` and [`rules-engine.md`](rules-engine.md) for what this repository reads it as. It records the direction of the error too, because that is a property of the ambiguity rather than of the reading: any reading has to guess, guessing towards counting means *less* Resolve for a Hero, and p.83 gives the GM the final say. **A reading itself never goes in a data file here.** The one edit this store took for the carve-out was replacing an `ambiguity` sentence that had gone stale, which claimed the carve-out could not be expressed in `powers.json` at all.

**Two things the chapter states about itself are checked against the file rather than merely recorded.** "Three things you can do with Adversity that Heroes can't" is compared with the number of exclusive Adversity spends the file actually carries, and the six ways of earning are split into the ones a simulator could apply and the ones that need a person — a distinction the book does not draw, so it is an `interpretation`, derived from the entries' own `kind` and required to have both halves non-empty.

**References out, never transcriptions in.** The six combat spends are recorded as ids pointing at Ch.4 with `transcribed_here: false`, and Interludes point at Ch.9 for what an interlude is. Copying either chapter in would create a second transcription to disagree with the first — which is the same reason `challenge.json` does not restate the rounding rule `play_meta.json` holds.

**And that is now a guard, because the entry broke its own rule the first time.** `spend_combat` declared `transcribed_here: false`, pointed at Ch.4, and carried two of Ch.4's values anyway — the GM's alternative to seizing the initiative and how long it lasts — under a description claiming the alternative was "printed here rather than there". It is not: **Ch.4 p.73 prints the whole rule**, cost, duration and alternative, so the two fields were precisely the second transcription the policy exists to prevent, and the one that would have gone stale first when Chapter 4's slice transcribes its own page. `AnEntryThatDefersToAnotherChapterCarriesReferencesAndNothingElse` refuses any fact field beyond the flag, the chapter and the deferred ids on an entry that says it does not transcribe — written over the file rather than over the one entry, so the next chapter this store points at is covered without anybody remembering to.

## What is deliberately not in the data

- **The Sample Thresholds table (p.71).** Nine rows of worked examples illustrating thresholds the Thresholds table already states numerically — no mechanic of its own. It is also the one part of Ch.3 the extractor scrambles, being a three‑column table it reads across rather than down.
- **Describing the Action (p.68).** Advice on how to narrate, with no number and no procedure in it.

From Chapter 4:

- **The chapter opening (p.73)**, an essay about tone, and the **Special Cases preamble (p.78)**, which introduces the nine entries under it and states nothing of its own.
- **The Example of Combat (p.81)** — a worked fight rather than a mechanic, and exercised as a fixture against the entries instead, which is the stronger use for it.
- **Two more worked examples in `gritty.json`**: p.80's sword, which shows Gear Limit arithmetic the entry already states as numbers, and p.79's Clint Castle, likewise a fixture rather than a second transcription.

From Chapter 6, and the list is long because only four pages of a nineteen‑page chapter are here:

- **The Weapon Features glossary (pp.88, 90).** It describes each feature in the book's own prose, and the two figures inside it — Versatile's extra die in two hands, Shield's defensive die — belong to rules nothing in `play/` applies. The feature *names* travel on every weapon row.
- **Armor and its bonus table, Shields, the equipment list (p.91), Custom Gear and its features, Gadgets, Vehicles and Headquarters (pp.91–104).** None is read by an attack, which is the one question this file exists to answer. `data/rules/gear_features.json` already carries the custom features for the *character* engine, where they are priced.

From Chapter 5:

- **The chapter opening (p.83)** — an essay on what makes a character a Hero, with no number and no procedure in it.
- **"Track it with poker chips or glass beads" (pp.83, 85)** — printed twice, and advice about the table rather than a rule of the game.

From Chapter 7, and the list is short because the whole chapter is in:

- **The chapter opening (p.105).** It says what the chapter is for and states no mechanic, the same shape as Chapter 4's and Chapter 5's openings.
- **The Energy Types table's `description` column (p.105).** Nine categories described in the book's own prose; what every rule on the page turns on is the *name*, so the names travel and the prose stays in the corpus.
- **Caustic, Lethal Disease and Non-Lethal Disease (pp.108–109).** Referenced, not transcribed. They are priced in Hero Points on the Powers they modify in `data/rules/powers.json`, where `PowerProConTests` holds them to the page, and a Hero Point figure copied here would be the second transcription this store's deferral policy exists to prevent. Each entry carries `transcribed_here: false` and names the store, the Power and the option; `AnEnvironmentEntryThatDefersToTheCharacterRulesCarriesReferencesAndNothingElse` refuses it any other fact field, and `EveryProOrConTheToxinTablesNameResolvesInTheCharacterRules` requires every reference — those three and every option a row of the two toxin tables names — to resolve.
- **p.110**, which carries no chapter text, the way p.82 and p.86 do not. The header says so, because the `pp.105–110` in its `source_ref` is the chapter's printed range and not a claim about every page in it.

Each file's header names its own omissions, and a test requires the header to keep saying so.

## Chapter 6: the three weapons tables are paired out of the corpus, not typed out again

The book prints each weapons table as four columns — type, class, Weapon Bonus, features — and [`rulebook-corpus.md`](rulebook-corpus.md) records that a table of three or more columns is read **across** rather than down. So each table arrives as two blocks: the names beside their class, and the bonuses beside their features. **Pairing the two blocks row by row is this project's reading**, and it is an `interpretation` on each of the three entries for the reason the Thresholds table's is one — a fact field is a claim that the page states the thing, and the page states a table, not a pairing.

**The rows are therefore on `DerivedPaths` and are in no canonical file at all.** Sixty-three rows typed into `CanonicalEquipmentRules` would be a second transcription to disagree with the first, where the corpus is already the book; `TheThreeWeaponsTablesArePairedOutOfTheCorpusColumns` derives every row from `data/rulebook/ch06-equipment.json` and compares it with the shipped JSON. What the canonical file carries instead is the three **row counts** — 27, 21 and 15 — because a derivation cannot notice a table that has lost half of itself when the expectation lost the same half.

**Three rows are printed a second time, in prose, and they are what anchor the alignment.** p.87's Gear Limit paragraph gives the pistol two dice, p.87's close-combat exception gives the battle axe three, and Ch.4 p.80's own worked example gives a basic sword two — three sentences, in two chapters, none of them in a table. A misalignment of one row moves all three, so this is the same kind of witness `corroborated_by` is elsewhere in this store.

**Two controls on the parse.** Each block has to **tile**: rows are matched end to end from the first character, and what is left over must not begin another row — which matters, because the advanced table is followed on the same page by its feature glossary, so "there is nothing else here" is a claim worth making. And the parser is driven one row past the end of a block and required to throw, because a parser that quietly returned a short list would let a truncated block agree with a truncated expectation. The feature vocabulary the row regex accepts is closed for the same reason: a parse that accepted any word at all would tile any text and prove nothing.

**Two chapters print the Gear Limit and both transcriptions are here.** `gritty_raised_gear_limit` is p.80's summary and `gear_limit` is p.87's detail; `TheTwoChaptersThatPrintTheGearLimitAgreeAboutIt` requires the default rank and the raised options to match, and replays **each chapter's own worked example through the shipped JSON** — p.80's sword and p.87's pistol both looked up in Chapter 6's tables and added to the default rank the file carries. `raising_the_gear_limit` carries the `corroborated_by` pointing back at p.80, which is a page outside its own chapter and so a genuine second printing.

**One thing p.87 states that this store does not settle**, and it is on `gear_limit_close_combat_exception`'s `ambiguity`: the swap to a bare-handed figure is printed as a permission — "you can use your unarmed attack or defense rank instead" — and the page never says who takes it or when it is declared. What the fight engine does with that is in [`play-engine.md`](play-engine.md); the file records the silence.

## Chapter 7: ten tables, and none of them typed out twice

`environment.json` holds twenty-seven entries for pp.105–109 — five on p.105, seven on p.106, four on p.107, eight on p.108 and three on p.109. Ten of them are tables, ninety-four rows between them, and **every row is derived from `data/rulebook/ch07-environment.json` rather than transcribed**, for the reason Chapter 6's weapons tables are: the corpus is already the book, and a second transcription is only a second thing to disagree with the first. `CanonicalEnvironmentRules` carries the chapter's prose figures under the printed sentence each came from, plus the ten **row counts** — because a derivation cannot notice a table that has lost half of itself when the expectation lost the same half.

**Six of the ten need a reading before they are rows, and they do not all need the same one.** The Disaster Results, Lifting, Scorching, Smashing, Scenery and Massive Objects tables are three columns or more, which [`rulebook-corpus.md`](rulebook-corpus.md) records is read **across** rather than down. So each of those six carries an `interpretation` whose first field says the alignment is ours, and their rows are on `DerivedPaths`; the other four the extractor prints straight. **Only three of the six arrive as two blocks** — Disaster Results, Scorching and Smashing, each split into a section of cells and a section of ranks. Lifting arrives as one section whose every row runs onto a second line. Scenery and Massive Objects arrive as one undivided run of name, rank, rank apiece, which is cut rather than paired. This paragraph said all six were two blocks, which sent a reader hunting for corpus sections that are not there; `EveryChapterSevenInterpretationDescribesTheShapeItsCorpusBlockHas` now derives the shape from the corpus and holds each entry's `row_alignment` to it.

**What anchors each alignment is something printed a second time**, which is the same argument `corroborated_by` makes elsewhere here. The disaster counts — 3 goals and 9 — are in the prose above their table. The lifting bands interlock, each floor being the band below's ceiling. The scorching examples alternate strictly between a heat source and an electrical one. The smashing footnote is printed on the last material and explained at the foot of the ranks, so the two blocks are known to end together. And both rank tables print a ceiling that is their own row's rank plus the six dice p.108 allows, which no misalignment preserves — `TheImprovisedWeaponCeilingIsEveryRowsRankPlusTheCapBonus` checks all twenty-one of those rows and then the two the prose works through by hand, the motorcycle and the telephone pole, the second of which is *not* its table row and so is a second claim rather than the first made twice.

**One row group is transcribed rather than derived, and the reason is a property of the extraction.** The Smashing table's material column prints several names to a row separated by the same comma and space that separates one row from the next by a space alone — "…Ice, Rope Plastic, Rubber, Wood Brick…" — so where one row ends is simply not recoverable from the block. The grouping is in `CanonicalEnvironmentRules.SmashingMaterials`, and what the test proves is that it **tiles** the corpus block exactly, which is the strongest claim the extraction supports.

**Two of Chapter 4's rules are printed again here, and both pairs are held to one reading.** p.108's `damaging_cover` is p.75's cover rule in different words, so it carries the `corroborated_by` and `TheTwoChaptersThatPrintDamagingCoverAgreeAboutIt` compares the two clauses' content rather than their wording — and requires them *not* to be the same string, because one copied into the other is what the deferral policy exists to prevent. The second pair is subtler, because neither chapter restates the other: p.74 prints `throwing rank = Might − the object's weight rank` and defines neither operand, while p.108 supplies both — `scenery_as_weapons` rolls a thrown object on a Trait and `massive_objects` puts a weight rank in an object's place. `TheTwoChaptersThatPrintAThrowAgreeAboutItsTwoOperands` parses the operands out of the formula string, so a formula moved onto Agility fails instead of two hard-coded strings agreeing with each other for ever.

**Thirteen ambiguities, and neither of the two that were called result-changing survives contact with another chapter.** The first was the hostile-environment units — a minor hazard's damage stated **per minute** and the ceiling on hazard damage **per page** — with the entry claiming the ceiling would clamp the minor rate down. It cannot: Ch.4 p.73 and the Glossary p.7 both give a page as a few seconds, so a minute is many pages and the ceiling is the *larger* allowance. What is genuinely open is the number, which no page prints, and the overlap of a minor hazard with a major one. The second was "weight rank", said here to be used and never defined. **It is defined, on p.17**: Ch.2 prints the Weight table against Might and then says that "when not referring to Might, the rank that corresponds to an object's weight on this table is sometimes called its weight rank". That settles which of p.108's two columns it is — the Massive Objects column is on that scale, and the Lifting table's threshold column is *half* a weight rank in all twelve rows and so cannot be one. What is left open is the top of it: Ch.2 stops at 24d and a megaton, and the Massive Objects table runs to 69d. `TheWeightRankChapterSevenUsesIsTheOneChapterTwoDefines` derives both halves out of the corpus, anchored on the two objects the two Chapter 7 tables have in common. The other eleven are the chapter's own hedges, one each on `disasters`, `energy_types`, `suffocation`, `swimming`, `leaping`, `lifting`, `scorching`, `smashing`, `scenery_as_weapons`, `toxins` and `drugs_and_poisons_table`: a goal that can be failed with no rule for failing it; a sonic clause offered with an explicit "if you care"; a defeated state the page never says is undone when the damage is; a mask stated for *visual* Perception under a penalty stated for Perception; a free rank granted for one purpose and never scoped beyond it; a lifting maximum this chapter names and Ch.2 prints, leaving only whether its threshold column is meant to be read back as half a weight rank; an attack with no duration attached, so nothing says whether standing in a chemical fire is one attack or one a page; a Body/Structure distinction drawn in the opening sentence and then dropped by every rule under it; an undefined "super strong" that scopes both halves of a rule; an undefined "mundane" that is the whole of the toxin options' scope; and a Drain printed against two named Traits where Chapter 2's Drain is defined over a Source. All thirteen are pinned by entry id in `TheKnownAmbiguitiesAreRecordedOnTheEntryTheyAffect`, which asserts only that each is *present* — what any of them claims is guarded, where it is guarded at all, by the derivations named above.

**Three of its tables are applied and the rest of the chapter is loaded and not.** `PlayRulesRepository` reads `environment.json` and `EnvironmentModels.cs` declares a property for every key — which is what `PlayRulesFileCoverageTests`' `Disallow` read holds it to, because a field nothing reads is a field nothing can hold to the rulebook. What the engine now *reads a figure out of* is `smashing_table`, `scenery_table` and `massive_objects_table`, plus `scenery_as_weapons` and `massive_objects` beside them: Chapter 4's `modifier_cover`, `knockback` and `throwing_range` each name a figure only this chapter prints — the cover's Structure, an object tougher than the target, an object's weight rank — and every one of the three is answered off these rows now. See [`play-engine.md`](play-engine.md).

**Nothing was added to `Encounter.EntriesNotYetApplied` and nothing needed to be.** That set is the engine's record of what it has been *given* to apply and has not, and the rest of this chapter is not that: falling, suffocation, swimming, disasters and the toxin tables are mechanics the engine has no intent for at all, which is the footing multiple actions and combat stunts are on. **Every figure the engine takes out of this file is a field already on its entry's `verified_fields`** — the three tables' rows under `effect`, `scenery_as_weapons`' bonuses and cap under `roll` — so no verification claim was widened to make this slice possible, which is the one thing that would have made it worth less than nothing.

**One mechanical note for whoever transcribes Chapter 8.** `CanonicalEnvironmentRules` is reached through a `using EnvRules =` alias in `PlayRulesDataTests`, and that is not a matter of taste: `AccountsContractTests.NoKeyOrTokenIsInTheRepository` scans `tests/` for a JWT shape — three token runs of 24, 16 and 16 characters joined by dots — and an ordinary C# member path is exactly that shape once the type name reaches twenty-four characters. `CanonicalEquipmentRules` is twenty-three and cleared it by one; `CanonicalEnvironmentRules` is twenty-five and did not. **Shorten the reference; do not widen the scanner.** Its own comment says that widening the identifier-path exclusion is the one edit that could switch the whole scan off while leaving every assertion in it green.
