using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Cards;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Relics;

public sealed class ThornBrooch : ModRelicTemplate
{
    private static string RelicImage(string fileName) =>
        "res://Meixu/images/relics/" + fileName;

    public override RelicAssetProfile AssetProfile => new(
        RelicImage("thorn_brooch.png"),
        RelicImage("thorn_brooch_outline.png"),
        RelicImage("big/thorn_brooch.png"));

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<ThornsPower>()];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new PowerVar<ThornsPower>(4m),
            new BlockVar(4m, ValueProp.Unpowered),
        };

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not CombatRoom)
            return;

        Flash();
        MeixuVfx.PlayRelicThornBrooch(Owner);
        decimal thornsAmt = DynamicVars["ThornsPower"].BaseValue;
        await PowerCmd.Apply<ThornsPower>(
            new ThrowingPlayerChoiceContext(),
            Owner.Creature,
            thornsAmt,
            Owner.Creature,
            null);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] ThornBrooch combat start: +{thornsAmt} Thorns");
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner || !IsThornsCard(cardPlay.Card))
            return;

        Flash();
        MeixuVfx.PlayRelicThornBrooch(Owner);
        decimal blockGain = DynamicVars.Block.BaseValue;
        await CreatureCmd.GainBlock(Owner.Creature, blockGain, ValueProp.Unpowered, null);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] ThornBrooch card proc ({cardPlay.Card.Id.Entry}): +{blockGain} Block");
    }

    private static bool IsThornsCard(CardModel card) =>
        card.DynamicVars.ContainsKey("ThornsPower")
        || card is BriarBurst or ThornAura or QueenOfThorns;
}
