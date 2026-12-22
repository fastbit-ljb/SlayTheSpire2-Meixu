using System.Collections.Generic;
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

public sealed class ThornAuraPower : ModPowerTemplate
{
    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/thorn_aura.png",
        BigIconPath: "res://Meixu/images/powers/big/thorn_aura.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<ThornsPower>(),
        HoverTipFactory.FromPower<WeakPower>(),
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (Amount <= 0 || player != Owner.Player)
            return;

        Flash();
        MeixuVfx.PlayThornAuraProc(player, null);
        await PowerCmd.Apply<ThornsPower>(choiceContext, Owner, Amount, Owner, null);
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (Amount <= 0 || target != Owner || !props.IsPoweredAttack()
            || dealer == null || dealer == Owner || !dealer.IsAlive)
        {
            return;
        }

        Flash();
        MeixuVfx.PlayThornAuraProc(Owner.Player, dealer);
        await PowerCmd.Apply<WeakPower>(choiceContext, dealer, 1m, Owner, null);
    }
}
