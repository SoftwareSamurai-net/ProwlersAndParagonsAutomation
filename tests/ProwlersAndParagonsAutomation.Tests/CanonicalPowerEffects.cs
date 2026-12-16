namespace ProwlersAndParagonsAutomation.Tests;

/// <summary>
/// The four Chapter 2 Power descriptions <c>data/rules/play/power_effects.json</c> is checked
/// against — Luck (p.33), Ensnare (p.28), Mind Control (p.35) and Stun (p.42) — transcribed from
/// the rulebook.
///
/// <para><b>Same standing as <see cref="CanonicalCombatRules"/>: this file is the rulebook.</b> Do
/// not "fix" a failing test by editing a value here.</para>
///
/// <para><b>The name is short on purpose.</b> <c>AccountsContractTests</c> scans tests/ for a JWT
/// shape, and a member path through a canonical class whose name reaches twenty-four characters
/// is that shape — which is why <see cref="CanonicalEnvironmentRules"/> is aliased where it is
/// used. Twenty-one characters needs no alias.</para>
/// </summary>
public static class CanonicalPowerEffects
{
    /// <summary>Chapter 2's printed range. Four Powers of it are transcribed; the header says so.</summary>
    public const int FirstPage = 13;

    /// <inheritdoc cref="FirstPage"/>
    public const int LastPage = 65;

    /// <summary>
    /// p.33: "You gain a number of Luck dice equal to your Luck rank at the start of every issue.
    /// Luck dice can be added to either side of any challenge roll that involves you. For example,
    /// you can spend 3 Luck dice to add +3d to one of your challenge rolls. You can also spend 3
    /// Luck dice to oppose the roll of someone acting against you. In that case, you roll the dice,
    /// count your successes, and subtract them from the other person's roll. Much like when you
    /// spend Resolve, this happens automatically, without you needing to do anything."
    /// </summary>
    public static class Luck
    {
        public const string DiceEqualTo = "your Luck rank";
        public const string GainedAt = "the start of every issue";
        public const string UsableOn = "either side of any challenge roll that involves you";

        /// <summary>"spend 3 Luck dice to add +3d" — one die each.</summary>
        public const int DiceAddedPerLuckDie = 1;

        public const int WorkedExampleLuckDice = 3;
        public const string MayOppose = "the roll of someone acting against you";

        /// <summary>"you roll the dice, count your successes, and subtract them".</summary>
        public const bool OpposingDiceSuccessesAreSubtracted = true;

        /// <summary>"this happens automatically, without you needing to do anything".</summary>
        public const bool HappensAutomatically = true;
    }

    /// <summary>
    /// p.28: "You can ensnare an opponent in something like ice, vines, or webbing that prevents
    /// them from taking physical actions for the Power's duration by making an Ensnare roll against
    /// their Might or one of their active defenses. Targets can also use Aura as a passive defense
    /// against this attack."
    /// </summary>
    public static class Ensnare
    {
        public const string Target = "an opponent";
        public const string WhatItDoes = "prevents them from taking physical actions";
        public const string Lasts = "the Power's duration";
        public static readonly string[] ResistedBy = ["Might", "one of their active defenses"];
        public const string AlsoResistedBy = "Aura";
    }

    /// <summary>
    /// p.35: "You can make any living being within Distant Range do what you wish for the Power's
    /// duration by making a Mind Control roll against their Willpower."
    /// </summary>
    public static class MindControl
    {
        public const string Target = "any living being within Distant Range";
        public const string WhatItDoes = "do what you wish";
        public const string Lasts = "the Power's duration";
        public static readonly string[] ResistedBy = ["Willpower"];
    }

    /// <summary>
    /// p.42: "You can incapacitate a living opponent by disabling them, stunning them, paralyzing
    /// them, putting them to sleep, or doing anything else that takes them out of the action by
    /// making a Stun roll against their Toughness or one of their active defenses." The page names
    /// no duration of its own, so <c>lasts</c> is null.
    /// </summary>
    public static class Stun
    {
        public const string Target = "a living opponent";
        public const string WhatItDoes = "takes them out of the action";
        public static readonly string[] ResistedBy = ["Toughness", "one of their active defenses"];
    }
}
