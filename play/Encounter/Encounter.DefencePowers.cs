namespace ProwlersAndParagonsAutomation.Play.Encounter;

/// <summary>
/// The two Chapter 2 Powers that are themselves a defence and that p.75's table means by its
/// "Power" column: Deflection (p.26) and Evasion (p.28).
///
/// <para><b>Evasion</b> stands in for Agility "when making active defense rolls", so it is offered
/// wherever the attack's row offers Agility, halved where Agility would be, and the greater of the
/// two answers (p.75's own rule for choosing).</para>
///
/// <para><b>Deflection</b> is "an active defense against that type of attack" — ranged attacks,
/// never area attacks, of the kind chosen when the Power was bought, physical or energy. A sheet
/// says only whether both were bought; the one kind a character chose, and which kind an attack
/// is, are the fight's setup's word (<see cref="Combatant.Deflects"/>,
/// <see cref="Combatant.AttackKinds"/>). An attack the setup gives no kind to is not deflected,
/// and the ledger says why whenever a character with Deflection is not answering with it.
/// Redirecting a deflected attack is not applied.</para>
/// </summary>
public sealed partial class Encounter
{
    private const string DeflectionId = "deflection";
    private const string EvasionId = "evasion";

    /// <summary>The wording an entry's <c>used_as</c> carries when its rank is an active defence.</summary>
    private const string ActiveDefenceWording = "active defense";

    /// <summary>The Powers whose entries say their rank is rolled as an active defence.</summary>
    private IEnumerable<string> ActiveDefencePowers() =>
        new[] { DeflectionId, EvasionId }.Where(id =>
            _play.GetPowerEffect(id).Defence is { } defence
            && defence.UsedAs.Contains(ActiveDefenceWording, StringComparison.Ordinal));

    /// <summary>
    /// The defence Powers this target may answer this attack with, beside what p.75's row
    /// <paramref name="offered"/>.
    /// </summary>
    private IEnumerable<(string Trait, bool TableHalves)> DefencePowerCandidates(
        EncounterState state, Combatant target, Attack attack,
        IReadOnlyList<(string Trait, bool TableHalves)> offered, bool rowOffersPower, List<LedgerLine> lines)
    {
        if (target.Rank(EvasionId) > 0
            && _play.GetPowerEffect(EvasionId).Defence?.InsteadOf is { } instead
            && offered.FirstOrDefault(c => string.Equals(c.Trait, Normalise(instead), StringComparison.Ordinal))
                is { Trait: not null } agility)
        {
            yield return (EvasionId, agility.TableHalves);
        }

        if (target.Rank(DeflectionId) <= 0 || !rowOffersPower) yield break;

        if (WhyDeflectionDoesNotAnswer(state, target, attack) is { } why)
        {
            var entry = _play.GetPowerEffect(DeflectionId);
            lines.Add(new LedgerLine(
                state.Page, target.Id, entry.Id, entry.SourceRef,
                $"{target.Name}'s Deflection does not answer: {why}"));

            yield break;
        }

        yield return (DeflectionId, false);
    }

    /// <summary>Why p.26 keeps this target's Deflection out of this attack, or null where it answers.</summary>
    private string? WhyDeflectionDoesNotAnswer(EncounterState state, Combatant target, Attack attack)
    {
        var defence = _play.GetPowerEffect(DeflectionId).Defence!;
        var attacker = state[attack.Actor];

        if (attack.Area) return $"it never answers {defence.NotAgainst}";

        var ranged = attack.Type == AttackType.RangedWeapon
            || (attack.Type == AttackType.PhysicalPower && attacker.RangedPowers.Contains(attack.TraitId));

        if (!ranged) return $"it answers only {defence.Against}, and this one is not";

        var key = attack.Item ?? attack.TraitId;

        if (!attacker.AttackKinds.TryGetValue(key, out var kind))
        {
            return $"it answers one kind of attack, physical or energy, and the setup does not say which "
                + $"{attacker.Name}'s {key} is";
        }

        if (!target.Deflects.Contains(kind))
        {
            var deflects = target.Deflects.Count == 0
                ? "no kind the setup gave"
                : string.Join(" and ", target.Deflects.Select(k => k.ToString().ToLowerInvariant()));

            return $"{attacker.Name}'s {key} is {kind.ToString().ToLowerInvariant()}, and it deflects {deflects}";
        }

        return null;
    }
}
