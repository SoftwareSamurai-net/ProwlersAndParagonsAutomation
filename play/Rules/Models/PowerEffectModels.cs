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

/// <summary>One entry of <c>power_effects.json</c> — Chapter 2, pp.28–42.</summary>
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
    PowerEffectConditionModel? Condition);
