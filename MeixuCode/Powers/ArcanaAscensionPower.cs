using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Combat.SecondaryResources;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class ArcanaAscensionPower : ModPowerTemplate, ISecondaryResourceHookListener
{
    private int _drawsThisTurn;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/arcana_ascension.png",
        BigIconPath: "res://Meixu/images/powers/big/arcana_ascension.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<VigorPower>()];

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner.Player)
            _drawsThisTurn = 0;
        return Task.CompletedTask;
    }

    public decimal ModifyMaxSecondaryResource(SecondaryResourceMaxContext context, decimal amount)
    {
        if (Amount > 0 && context.Player == Owner.Player && context.Definition.Id == MeixuArcana.Id)
            return amount + 3m;
        return amount;
    }

    public async Task AfterSecondaryResourceSpent(SecondaryResourceSpendContext context)
    {
        if (Amount <= 0 || context.Amount <= 0
            || context.Player != Owner.Player
            || context.Definition.Id != MeixuArcana.Id)
        {
            return;
        }

        Flash();
        MeixuVfx.PlayArcanaAscensionProc(context.Player);
        await PowerCmd.Apply<VigorPower>(
            new BlockingPlayerChoiceContext(), Owner, Amount, Owner, null);
        if (_drawsThisTurn < 2)
        {
            _drawsThisTurn++;
            await CardPileCmd.Draw(new BlockingPlayerChoiceContext(), 1m, context.Player);
        }
    }
}
