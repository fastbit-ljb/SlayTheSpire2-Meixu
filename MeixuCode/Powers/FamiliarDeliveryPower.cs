using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Cards;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class FamiliarDeliveryPower : ModPowerTemplate
{
    private bool _drewForFirstNoteThisTurn;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/familiar_delivery.png",
        BigIconPath: "res://Meixu/images/powers/big/familiar_delivery.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromCard<RoseNote>()];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
            return;

        _drewForFirstNoteThisTurn = false;
        if (Amount <= 0 || Owner.CombatState is not { } combat)
            return;

        Flash();
        MeixuVfx.PlayFamiliarDeliveryProc(player);
        for (int i = 0; i < Amount; i++)
        {
            var note = combat.CreateCard<RoseNote>(player);
            await CardPileCmd.AddGeneratedCardToCombat(
                note, PileType.Hand, player, CardPilePosition.Bottom);
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Amount <= 0 || _drewForFirstNoteThisTurn
            || cardPlay.Player != Owner.Player
            || cardPlay.Card is not RoseNote)
        {
            return;
        }

        _drewForFirstNoteThisTurn = true;
        Flash();
        await CardPileCmd.Draw(choiceContext, 1m, cardPlay.Player);
    }
}
