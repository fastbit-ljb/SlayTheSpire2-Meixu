using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class StormConduitPower : ModPowerTemplate
{
    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/storm_conduit.png",
        BigIconPath: "res://Meixu/images/powers/big/storm_conduit.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    internal async Task TriggerArcAsync(PlayerChoiceContext? choiceContext)
    {
        if (Amount <= 0 || Owner.CombatState is not { } combat || Owner.Player is not { } player)
            return;

        var ctx = choiceContext ?? new BlockingPlayerChoiceContext();
        var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count == 0)
            return;

        var first = enemies[player.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
        Flash();
        MeixuVfx.PlayChainLightningHop(Owner, first, hopIndex: 0, isInitialCast: false);
        await CreatureCmd.Damage(ctx, first, Amount, ValueProp.Unpowered, Owner);

        var others = combat.HittableEnemies.Where(e => e.IsAlive && e != first).ToList();
        if (others.Count == 0)
            return;

        await Cmd.CustomScaledWait(0.035f, 0.055f);
        var second = others[player.RunState.Rng.CombatTargets.NextInt(others.Count)];
        MeixuVfx.PlayChainLightningHop(first, second, hopIndex: 1, isInitialCast: false);
        await CreatureCmd.Damage(ctx, second, Amount, ValueProp.Unpowered, Owner);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, MegaCrit.Sts2.Core.Entities.Cards.CardPlay cardPlay)
    {
        if (Amount <= 0 || cardPlay.Player != Owner.Player || cardPlay.Resources.EnergyValue != 0)
            return;

        await TriggerArcAsync(choiceContext);
    }
}
