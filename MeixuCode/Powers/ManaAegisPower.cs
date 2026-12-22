using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Combat.SecondaryResources;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class ManaAegisPower : ModPowerTemplate, ISecondaryResourceHookListener
{
    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/mana_aegis.png",
        BigIconPath: "res://Meixu/images/powers/big/mana_aegis.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public async Task AfterSecondaryResourceSpent(SecondaryResourceSpendContext context)
    {
        if (Amount <= 0 || context.Amount <= 0
            || context.Player != Owner.Player
            || context.Definition.Id != MeixuArcana.Id)
        {
            return;
        }

        Flash();
        MeixuVfx.PlayManaAegisProc(context.Player);
        await CreatureCmd.GainBlock(Owner, (decimal)Amount * context.Amount, ValueProp.Unpowered, null);
    }
}
