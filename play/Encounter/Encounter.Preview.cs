using ProwlersAndParagonsAutomation.Play.Dice;

namespace ProwlersAndParagonsAutomation.Play.Encounter;

/// <summary>
/// What an attack would throw, on both sides, before anybody throws it.
/// </summary>
/// <param name="AttackPool">The attacker's dice, every modifier included.</param>
/// <param name="DefenceTrait">The Trait the target would answer with — the one p.75 picks.</param>
/// <param name="DefencePool">The target's dice for it.</param>
/// <param name="DefenceIsActive">Whether that defence is an active one.</param>
/// <param name="AttackRank">The rank the attack brings to bear (Gear Limit and Weapon Bonus included).</param>
/// <param name="Aftermath">
/// The fight as it would stand had every die come up 1: what making the attack commits its maker
/// to, such as p.78's halved defences after going all-out, without anything the dice would have
/// done.
/// </param>
public sealed record AttackPreview(
    int AttackPool, string DefenceTrait, int DefencePool, bool DefenceIsActive, int AttackRank,
    EncounterState Aftermath);

public sealed partial class Encounter
{
    /// <summary>
    /// The two pools an attack would meet, or null where the engine would refuse it — worked out by
    /// resolving the attack for real on dice that score nothing, and reading the roll it left.
    ///
    /// <para><b>It is the engine's own answer, not a second copy of it.</b> Every modifier on the
    /// attack and every choice of defence lives in <see cref="Step"/>, and a policy that worked the
    /// pools out for itself would be a second engine to disagree with the first. The step is taken
    /// on a scratch encounter whose dice always come up 1, and the state it returns is thrown away —
    /// <see cref="Step"/> never changes the state it is given — so this has no effect on the fight,
    /// on this encounter's dice, or on anybody's pools.</para>
    ///
    /// <para><b>It may ask about anybody's attack, whoever's turn it is.</b> The question is
    /// hypothetical — "what would the Villain throw at me if I went all-out?" — so the turn is moved
    /// to the attacker for the scratch step. An attacker with no turn on this page at all (out of
    /// the order, or forfeited) has nothing to preview and gets null.</para>
    ///
    /// <para><b>What it cannot see is what the dice would have caused.</b> An attack that would
    /// have landed and sent a stray round elsewhere (p.80's Friendly Fire) is previewed as the
    /// attack alone, which is all a policy choosing it is asking about.</para>
    /// </summary>
    public AttackPreview? Preview(EncounterState state, Attack attack)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(attack);

        var turn = state.TurnOrder.ToList().IndexOf(attack.Actor);
        if (turn < 0) return null;

        var scratch = new Encounter(_play, new NothingDice(), state.Table);
        var result = scratch.Step(state with { TurnIndex = turn }, attack);

        if (result.State.LastAttack is not { } last || ReferenceEquals(last, state.LastAttack)) return null;

        var line = result.Added.FirstOrDefault(LedgerReading.IsAnAttack);
        var trait = line is null ? "" : LedgerReading.DefenceTraitIn(line);

        return new AttackPreview(
            last.AttackPool, trait, last.DefencePool, last.DefenceWasActive, last.AttackRank,
            result.State with { TurnIndex = state.TurnIndex });
    }

    /// <summary>Dice that always come up 1: no success, and nothing to explode.</summary>
    private sealed class NothingDice : IDiceSource
    {
        public int[] Roll(int count)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            return Enumerable.Repeat(1, count).ToArray();
        }
    }
}
