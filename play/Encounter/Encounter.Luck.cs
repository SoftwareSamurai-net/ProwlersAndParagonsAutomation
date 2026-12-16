using ProwlersAndParagonsAutomation.Play.Rules.Models;

namespace ProwlersAndParagonsAutomation.Play.Encounter;

/// <summary>
/// Ch.2 p.33's Luck: a pool of dice the size of the Power, spent on either side of a roll the
/// spender is part of. The rule is <c>power_effects.json</c>'s <c>luck</c>.
///
/// <para><b>What is applied:</b> both of the page's uses on the one kind of challenge roll a fight
/// has — an attack and the defence against it, <see cref="EncounterState.LastAttack"/> — with the
/// outcome decided again exactly as a bought Resolve die decides it. Like Resolve it takes no
/// action, so it is not turn-gated.</para>
///
/// <para><b>What is not:</b> the Control Pro (Luck spent on somebody else, at Distant Range) and
/// the Unbelievable Pro (lucky breaks bought with Luck dice), because neither is a die on a roll;
/// Luck on a roll that is not an attack, because no other roll in this engine stays on the table
/// to be added to; and the refill at the start of the next issue, because an encounter has no next
/// issue. A Luck die subtracted from an attack roll is lost if the attacker then buys a reroll: a
/// reroll is a new roll, and the Luck was spent against the old one.</para>
/// </summary>
public sealed partial class Encounter
{
    private EncounterState ResolveLuckSpend(EncounterState state, SpendLuck spend, List<LedgerLine> lines)
    {
        var entry = _play.GetPowerEffect("luck");
        var luck = entry.Luck!;
        var actor = state[spend.Actor];

        if (actor.Luck < 1)
        {
            return Refuse(state, actor.Id, entry.Id, entry.SourceRef, lines,
                $"{actor.Name} has no Luck dice — the pool is {luck.DiceEqualTo}, and they have none");
        }

        if (spend.Dice < 1)
        {
            return Refuse(state, actor.Id, entry.Id, entry.SourceRef, lines,
                $"{actor.Name} asked to spend {spend.Dice} Luck dice, and a spend of fewer than one is not one");
        }

        if (spend.Dice > actor.Luck)
        {
            return Refuse(state, actor.Id, entry.Id, entry.SourceRef, lines,
                $"{actor.Name} has {actor.Luck} Luck dice and asked to spend {spend.Dice}");
        }

        if (state.LastAttack is not { } last || SideOf(last, actor.Id) is not { } side)
        {
            return Refuse(state, actor.Id, entry.Id, entry.SourceRef, lines,
                $"{actor.Name} has no roll on the table that involves them — Luck goes on "
                + $"{luck.UsableOn}");
        }

        ResolvedAttack improved;

        if (!spend.Oppose)
        {
            var dice = spend.Dice * luck.DiceAddedPerLuckDie;
            var roll = _counter.Roll(dice, _dice);
            var before = side == RollSide.Attack ? last.AttackSuccesses : last.DefenceSuccesses;

            lines.Add(new LedgerLine(
                state.Page, actor.Id, entry.Id, entry.SourceRef,
                $"{actor.Name} spends {spend.Dice} Luck for {dice} more dice on their {SideName(side)} "
                + $"roll, scoring {roll.Successes} more: {before} becomes {before + roll.Successes}"));

            improved = AddToSide(last, side, dice, roll);
        }
        else
        {
            if (!luck.OpposingDiceSuccessesAreSubtracted)
            {
                throw new InvalidOperationException(
                    "luck's opposing_dice_successes_are_subtracted is no longer true. This engine "
                    + "opposes a roll by taking the Luck dice's successes off it, and has no other "
                    + "reading of the page to apply.");
            }

            var roll = _counter.Roll(spend.Dice, _dice);
            var other = side == RollSide.Attack ? RollSide.Defence : RollSide.Attack;
            var before = other == RollSide.Attack ? last.AttackSuccesses : last.DefenceSuccesses;
            var after = Math.Max(0, before - roll.Successes);

            lines.Add(new LedgerLine(
                state.Page, actor.Id, entry.Id, entry.SourceRef,
                $"{actor.Name} spends {spend.Dice} Luck against the {SideName(other)} roll, scoring "
                + $"{roll.Successes} that come off it: {before} becomes {after}"));

            improved = other == RollSide.Attack
                ? last with { AttackSuccesses = after }
                : last with { DefenceSuccesses = after };
        }

        var paid = state.With(actor.SpendingLuck(spend.Dice));
        return ReapplyLastAttack(paid, improved, lines);
    }
}
