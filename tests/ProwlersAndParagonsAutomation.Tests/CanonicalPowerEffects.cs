namespace ProwlersAndParagonsAutomation.Tests;

/// <summary>
/// The eight Chapter 2 Power descriptions <c>data/rules/play/power_effects.json</c> is checked
/// against — Alternate Form (p.21), Animation (p.22), Deflection (p.26), Evasion (p.28), Luck (p.33),
/// Ensnare (p.28), Mind Control (p.35) and Stun (p.42) —
/// transcribed from the rulebook.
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
    /// <summary>Chapter 2's printed range. Eight Powers of it are transcribed; the header says so.</summary>
    public const int FirstPage = 13;

    /// <inheritdoc cref="FirstPage"/>
    public const int LastPage = 65;

    /// <summary>
    /// p.21: "You can turn into a different form. Create this form as a separate Hero … No matter
    /// how many forms you can assume, you only have one pool of Resolve: use the lowest Resolve
    /// among your various forms as your actual Resolve."
    /// </summary>
    public static class AlternateForm
    {
        public const string FormCreatedAs = "a separate Hero";

        /// <summary>"you only have one pool of Resolve".</summary>
        public const int ResolvePools = 1;

        public const string ResolveIs = "the lowest Resolve among your various forms";
    }

    /// <summary>
    /// p.22: "Animated beings have three Abilities, Agility, Might, and Toughness, plus whatever
    /// Powers they should reasonably possess. … One of your creation's Traits shares this Power's
    /// rank; the rest have a rank equal to half your Animation rank. You determine which Trait uses
    /// your full Power rank on a case-by-case basis. Animated beings are inanimate objects that lack
    /// mental faculties and act only in response to your mental commands. You can animate more than
    /// one thing at a time, but this lowers your effective Animation rank by 1d per extra object.
    /// You can't animate a physical object whose Structure exceeds your Power rank." The duration is
    /// the page's first sentence: "until the end of the scene or until you dismiss them".
    /// </summary>
    public static class Animation
    {
        public static readonly string[] Abilities = ["Agility", "Might", "Toughness"];
        public const string Powers = "whatever Powers they should reasonably possess";

        /// <summary>"One of your creation's Traits shares this Power's rank".</summary>
        public const int TraitsAtFullRank = 1;

        public const string OtherTraitsRank = "half your Animation rank";
        public const string FullRankTraitChosen = "on a case-by-case basis";
        public const string Lacks = "mental faculties";
        public const string ActsOnly = "in response to your mental commands";
        public const string Lasts = "until the end of the scene or until you dismiss them";

        /// <summary>"lowers your effective Animation rank by 1d per extra object".</summary>
        public const int RankLostPerExtraObjectDice = 1;

        public const string StructureLimit = "your Power rank";
    }

    /// <summary>
    /// p.26: "You can deflect and redirect ranged attacks (but not area attacks). Decide whether you
    /// can deflect physical attacks or energy attacks when you select this Power. You can use your
    /// Deflection rank as an active defense against that type of attack."
    /// </summary>
    public static class Deflection
    {
        public const string UsedAs = "an active defense";
        public const string Against = "ranged attacks";
        public const string NotAgainst = "area attacks";
        public static readonly string[] AttackTypes = ["physical attacks", "energy attacks"];
        public const string TypeChosen = "when you select this Power";
    }

    /// <summary>
    /// p.28: "You can use Evasion instead of Agility when making active defense rolls and movement
    /// rolls".
    /// </summary>
    public static class Evasion
    {
        public const string UsedAs = "active defense rolls";
        public const string InsteadOf = "Agility";
    }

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
