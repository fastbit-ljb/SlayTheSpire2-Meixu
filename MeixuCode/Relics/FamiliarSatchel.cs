using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Relics;

public sealed class FamiliarSatchel : ModRelicTemplate
{
    public const int ComboThreshold = 3;
    public const int MaxComboProcsPerTurn = 2;

    private int _cardsPlayedThisTurn;
    private int _comboProcsThisTurn;

    private static string RelicImage(string fileName) =>
        "res://Meixu/images/relics/" + fileName;

    public override RelicAssetProfile AssetProfile => new(
        RelicImage("familiar_satchel.png"),
        RelicImage("familiar_satchel_outline.png"),
        RelicImage("big/familiar_satchel.png"));

    public override RelicRarity Rarity => RelicRarity.Starter;
    protected override bool IncludeEnergyHoverTip => true;
    public override bool ShowCounter => true;
    public override int DisplayAmount =>
        _comboProcsThisTurn >= MaxComboProcsPerTurn ? 0 : _cardsPlayedThisTurn % ComboThreshold;

    public int ComboProcsThisTurn => _comboProcsThisTurn;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new EnergyVar(1),
            new DynamicVar("ComboCards", ComboThreshold),
            new CardsVar(1),
            new DynamicVar("ComboLimit", MaxComboProcsPerTurn),
        };

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is CombatRoom)
            ResetComboCounter();
        return Task.CompletedTask;
    }

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner)
            ResetComboCounter();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetComboCounter();
        return Task.CompletedTask;
    }

    private void ResetComboCounter()
    {
        _cardsPlayedThisTurn = 0;
        _comboProcsThisTurn = 0;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    public override async Task AfterSideTurnStart(
        CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        var combat = Owner.PlayerCombatState!;
        if (!participants.Contains(Owner.Creature) || combat.TurnNumber > 1)
            return;

        Flash();
        int before = combat.Energy;
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        int after = combat.Energy;
        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] FamiliarSatchel fired: energy {before} -> {after}");
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner || _comboProcsThisTurn >= MaxComboProcsPerTurn)
            return;

        _cardsPlayedThisTurn++;
        int mod = _cardsPlayedThisTurn % ComboThreshold;
        if (mod != 0)
        {
            Status = mod == ComboThreshold - 1 ? RelicStatus.Active : RelicStatus.Normal;
            InvokeDisplayAmountChanged();
            return;
        }

        _comboProcsThisTurn++;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
        Flash();
        MeixuVfx.PlayRelicPulse(Owner, MeixuVfx.MagicElement.Starlight);

        await PlayerCmd.GainEnergy(1m, Owner);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] FamiliarSatchel combo fired ({_comboProcsThisTurn}/{MaxComboProcsPerTurn}): +1 energy, draw {DynamicVars.Cards.BaseValue}");
    }
}
