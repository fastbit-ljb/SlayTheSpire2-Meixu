using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2RitsuLib.Combat.SecondaryResources;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class ArcanaConduitPower : ModPowerTemplate, ISecondaryResourceHookListener
{
    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/arcana_conduit.png",
        BigIconPath: "res://Meixu/images/powers/big/arcana_conduit.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public decimal ModifyMaxSecondaryResource(SecondaryResourceMaxContext context, decimal amount)
    {
        if (Amount > 0 && context.Player == Owner.Player && context.Definition.Id == MeixuArcana.Id)
            return amount + Amount * 2m;
        return amount;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (Amount <= 0 || player != Owner.Player)
            return;

        Flash();
        MeixuVfx.PlayArcanaConduitProc(player);
        await MeixuArcana.Gain(player, Amount, this);
    }
}
