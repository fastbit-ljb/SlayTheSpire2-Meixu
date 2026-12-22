using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class VenomousBloomPower : ModPowerTemplate
{
    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/venomous_bloom.png",
        BigIconPath: "res://Meixu/images/powers/big/venomous_bloom.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<PoisonPower>()];

    public override decimal ModifyPowerAmountGivenAdditive(
        PowerModel power, Creature giver, decimal amount, Creature? target, CardModel? cardSource)
    {
        if (Amount > 0 && power is PoisonPower && giver == Owner && amount > 0m)
            return Amount * 2m;
        return 0m;
    }

    public override bool TryModifyPowerAmountReceived(
        PowerModel canonicalPower, Creature target, decimal amount, Creature? applier, out decimal modifiedAmount)
    {
        if (Amount > 0 && canonicalPower is PoisonPower && target.Side != Owner.Side && amount < 0m && applier == null)
        {
            modifiedAmount = 0m;
            return true;
        }

        modifiedAmount = amount;
        return false;
    }

    public override Task AfterModifyingPowerAmountReceived(PowerModel power)
    {
        if (Amount > 0 && power is PoisonPower && power.Owner.Side != Owner.Side)
        {
            Flash();
            MeixuVfx.PlayVenomousBloomProc(power.Owner);
        }
        return Task.CompletedTask;
    }
}
