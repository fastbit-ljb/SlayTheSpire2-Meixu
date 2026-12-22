using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Cards;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class GrimoireResonancePower : ModPowerTemplate
{
    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/grimoire_resonance.png",
        BigIconPath: "res://Meixu/images/powers/big/grimoire_resonance.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromCard<WovenSpell>()];

    internal async Task TriggerResonanceAsync()
    {
        if (Amount <= 0)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        MainFile.Logger.Info($"[T2MOD-SELFTEST] GrimoireResonancePower fired: +{Amount} block");
    }
}
