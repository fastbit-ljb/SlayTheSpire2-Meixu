using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class QueenOfThornsPower : ModPowerTemplate
{
    private int _blockThornsThisTurn;
    private bool _isProccing;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/queen_of_thorns.png",
        BigIconPath: "res://Meixu/images/powers/big/queen_of_thorns.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<ThornsPower>()];

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner.Player)
            _blockThornsThisTurn = 0;
        return Task.CompletedTask;
    }

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (Amount <= 0 || _isProccing
            || power is not ThornsPower
            || power.Owner != Owner
            || amount <= 0m
            || Owner.Player is not { } player
            || Owner.CombatState is not { } combat)
        {
            return;
        }

        var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count == 0)
            return;

        int index = player.RunState.Rng.CombatTargets.NextInt(enemies.Count);
        var target = enemies[index];
        _isProccing = true;
        try
        {
            Flash();
            MeixuVfx.PlayQueenOfThornsProc(player, target);
            await CreatureCmd.Damage(
                choiceContext, target, (decimal)power.Amount * Amount, ValueProp.Unpowered, Owner);
        }
        finally
        {
            _isProccing = false;
        }
    }

    public override async Task AfterBlockGained(
        Creature creature, decimal amount, ValueProp props, CardModel? cardSource)
    {
        if (Amount <= 0 || _isProccing || creature != Owner || amount <= 0m || _blockThornsThisTurn >= 4)
            return;

        _blockThornsThisTurn++;
        _isProccing = true;
        try
        {
            await PowerCmd.Apply<ThornsPower>(
                new BlockingPlayerChoiceContext(), Owner, 1m, Owner, null);
        }
        finally
        {
            _isProccing = false;
        }
    }
}
