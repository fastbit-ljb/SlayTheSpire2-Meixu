using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Cards;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class FamiliarPatrolPower : ModPowerTemplate
{
    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/familiar_patrol.png",
        BigIconPath: "res://Meixu/images/powers/big/familiar_patrol.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromCard<RoseNote>(),
        HoverTipFactory.FromCard<RoseBlade>(),
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (Amount <= 0 || player != Owner.Player || Owner.CombatState is not { } combat)
            return;

        Flash();
        var note = combat.CreateCard<RoseNote>(player);
        await CardPileCmd.AddGeneratedCardToCombat(
            note, PileType.Hand, player, CardPilePosition.Bottom);
        await RoseBlade.AddToHandAsync(player, 1, combat);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Amount <= 0 || cardPlay.Player != Owner.Player
            || cardPlay.Resources.EnergyValue != 0
            || Owner.CombatState is not { } combat)
        {
            return;
        }

        var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count == 0)
            return;

        int index = cardPlay.Player.RunState.Rng.CombatTargets.NextInt(enemies.Count);
        var target = enemies[index];
        Flash();
        MeixuVfx.PlayFamiliarPatrolProc(cardPlay.Player, target);
        await CreatureCmd.Damage(choiceContext, target, Amount, ValueProp.Unpowered, Owner);
    }
}
