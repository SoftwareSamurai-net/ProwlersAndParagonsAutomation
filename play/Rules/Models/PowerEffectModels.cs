// Written from the shipped data/rules/play/power_effects.json. Every key of every entry in that
// file has a property here, because PlayRulesFileCoverageTests deserializes it with
// JsonUnmappedMemberHandling.Disallow: a field nothing reads is a field nothing can hold to the
// rulebook.

namespace ProwlersAndParagonsAutomation.Play.Rules.Models;

/// <summary>p.33's Luck: a pool of dice the size of the Power, spent on either side of a roll.</summary>
/// <param name="DiceEqualTo">What the pool is the size of — the Power's rank.</param>
/// <param name="GainedAt">When the pool fills: the start of every issue.</param>
/// <param name="UsableOn">Which rolls a Luck die may be spent on.</param>
/// <param name="DiceAddedPerLuckDie">
/// How many dice one Luck die adds to its owner's own roll. p.33's example spends three for +3d.
/// </param>
/// <param name="WorkedExampleLuckDice">The three dice the page spends in both of its examples.</param>
/// <param name="MayOppose">The other use: a roll someone else makes against the owner.</param>
/// <param name="OpposingDiceSuccessesAreSubtracted">
/// Opposing dice are rolled on their own and their successes come off the other person's roll.
/// </param>
/// <param name="HappensAutomatically">Like Resolve, spending takes no action.</param>
public sealed record PowerEffectLuckModel(
    string DiceEqualTo,
    string GainedAt,
    string UsableOn,
    int DiceAddedPerLuckDie,
    int WorkedExampleLuckDice,
    string MayOppose,
    bool OpposingDiceSuccessesAreSubtracted,
    bool HappensAutomatically);

/// <summary>
/// What one of p.76's three special effects does to its target, as its own Power's page says.
/// </summary>
/// <param name="Target">Who the Power may be used on.</param>
/// <param name="WhatItDoes">The page's own clause for what the effect does.</param>
/// <param name="Lasts">"the Power's duration" where the page says so; Stun's page does not.</param>
/// <param name="ResistedBy">The Traits the page names to resist it — transcribed, not applied.</param>
/// <param name="AlsoResistedBy">A further passive defence the page allows, where it names one.</param>
public sealed record PowerEffectConditionModel(
    string Target,
    string WhatItDoes,
    string? Lasts,
    IReadOnlyList<string> ResistedBy,
    string? AlsoResistedBy);

/// <summary>p.22's Animation: what a being brought to life has, and what it does.</summary>
/// <param name="Abilities">The three Abilities an animated being has, by their printed names.</param>
/// <param name="Powers">The page's clause for its Powers — a GM's call, transcribed and not applied.</param>
/// <param name="TraitsAtFullRank">How many of its Traits share the Power's rank: one.</param>
/// <param name="OtherTraitsRank">What the rest are: half the Animation rank.</param>
/// <param name="FullRankTraitChosen">When the animator picks which Trait is the full-rank one.</param>
/// <param name="Lacks">What it has none of: a mind.</param>
/// <param name="ActsOnly">What it acts on: its maker's mental commands.</param>
/// <param name="Lasts">How long it lasts.</param>
/// <param name="RankLostPerExtraObjectDice">Dice off the Power's rank for each object past the first.</param>
/// <param name="StructureLimit">What an object's Structure may not exceed — transcribed, not applied.</param>
public sealed record PowerEffectAnimationModel(
    IReadOnlyList<string> Abilities,
    string Powers,
    int TraitsAtFullRank,
    string OtherTraitsRank,
    string FullRankTraitChosen,
    string Lacks,
    string ActsOnly,
    string Lasts,
    int RankLostPerExtraObjectDice,
    string StructureLimit);

/// <summary>p.21's Alternate Form: what a character's forms are, and the one thing they share.</summary>
/// <param name="FormCreatedAs">How each form is built: as a separate Hero.</param>
/// <param name="ResolvePools">How many pools of Resolve a character has across every form: one.</param>
/// <param name="ResolveIs">How big it is: the lowest any form would have.</param>
public sealed record PowerEffectAlternateFormModel(string FormCreatedAs, int ResolvePools, string ResolveIs);

/// <summary>
/// A Power that is itself a defence: p.26's Deflection and p.28's Evasion.
/// </summary>
/// <param name="UsedAs">What the rank is rolled as: an active defence.</param>
/// <param name="InsteadOf">The Ability it stands in for, where it stands in for one (Evasion: Agility).</param>
/// <param name="Against">The attacks it answers, where the page limits them: ranged attacks.</param>
/// <param name="NotAgainst">The attacks it never answers: area attacks.</param>
/// <param name="AttackTypes">The kinds of attack the page divides them into: physical and energy.</param>
/// <param name="TypeChosen">When the kind it answers is fixed: when the Power is bought.</param>
public sealed record PowerEffectDefenceModel(
    string UsedAs,
    string? InsteadOf,
    string? Against,
    string? NotAgainst,
    IReadOnlyList<string>? AttackTypes,
    string? TypeChosen);

/// <summary>One entry of <c>power_effects.json</c> — Chapter 2, pp.21–42.</summary>
public sealed record PowerEffectEntry(
    string Id,
    string Name,
    string Kind,
    string PrintedUnder,
    string Description,
    IReadOnlyList<string> VerifiedFields,
    string SourceRef,
    IReadOnlyList<string>? CorroboratedBy,
    string? Ambiguity,
    PowerEffectLuckModel? Luck,
    PowerEffectConditionModel? Condition,
    PowerEffectAnimationModel? Animation,
    PowerEffectAlternateFormModel? AlternateForm,
    PowerEffectDefenceModel? Defence);
