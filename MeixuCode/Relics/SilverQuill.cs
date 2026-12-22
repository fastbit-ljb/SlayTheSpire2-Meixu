using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Cards;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Relics;

public sealed class SilverQuill : ModRelicTemplate
{
    private const int MaxProcsPerTurn = 2;
    private int _procsThisTurn;

    private static string RelicImage(string fileName) =>
        "res://Meixu/images/relics/" + fileName;

    public override RelicAssetProfile AssetProfile => new(
        RelicImage("silver_quill.png"),
        RelicImage("silver_quill_outline.png"),
        RelicImage("big/silver_quill.png"));

    public override RelicRarity Rarity => RelicRarity.Shop;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Math.Max(0, MaxProcsPerTurn - _procsThisTurn);

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromCard<WovenSpell>()];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DynamicVar("Arcana", 1m),
            new CardsVar(1),
            new DynamicVar("Limit", MaxProcsPerTurn),
        };

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is CombatRoom)
            ResetCounter();
        return Task.CompletedTask;
    }

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner)
            ResetCounter();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetCounter();
        return Task.CompletedTask;
    }

    private void ResetCounter()
    {
        _procsThisTurn = 0;
        InvokeDisplayAmountChanged();
    }

    internal async Task TriggerOnCompileAsync(PlayerChoiceContext? choiceContext)
    {
        if (_procsThisTurn >= MaxProcsPerTurn)
            return;

        _procsThisTurn++;
        InvokeDisplayAmountChanged();
        Flash();
        MeixuVfx.PlayRelicSilverQuill(Owner);

        int arcanaGain = DynamicVars["Arcana"].IntValue;
        decimal drawCount = DynamicVars.Cards.BaseValue;
        await MeixuArcana.Gain(Owner, arcanaGain, this);
        await CardPileCmd.Draw(
            choiceContext ?? new BlockingPlayerChoiceContext(), drawCount, Owner);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] SilverQuill fired ({_procsThisTurn}/{MaxProcsPerTurn}): +{arcanaGain} Arcana, draw {drawCount}");
    }
}
