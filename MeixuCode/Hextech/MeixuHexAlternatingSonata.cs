using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Cards;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;

namespace Meixu.Hextech;

/// <summary>
/// Gold Meixu Hextech Rune: Alternating Sonata (交错乐章).
/// Whenever you trigger Alternating Rhythm while reciting a Woven Spell, that Woven Spell
/// costs 0 Arcana, and you gain 1 Energy and draw 1 card (Energy and draw up to 2 times per turn).
/// </summary>
public sealed class MeixuHexAlternatingSonata : MeixuHextechRuneBase
{
    public const int MaxProcsPerTurn = 2;

    private int _procsThisTurn;

    protected override string IconSlug => "hextech_alternating_sonata";
    public override bool ShowCounter => true;
    public override int DisplayAmount => _procsThisTurn;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new EnergyVar(1),
            new CardsVar(1),
            new DynamicVar("Limit", MaxProcsPerTurn),
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [
            HoverTipFactory.ForEnergy(this),
            HoverTipFactory.FromCard<WovenSpell>(),
        ];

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
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    internal void ApplyFreeArcana(WovenSpell spell)
    {
        spell.SetFreeArcana();
    }

    internal async Task TriggerAfterAlternatingCompileAsync(PlayerChoiceContext? choiceContext)
    {
        Flash();
        MeixuVfx.PlayRelicPulse(Owner, MeixuVfx.MagicElement.Prism);

        int limit = DynamicVars["Limit"].IntValue;
        if (_procsThisTurn >= limit)
            return;

        _procsThisTurn++;
        Status = _procsThisTurn >= limit ? RelicStatus.Normal : RelicStatus.Active;
        InvokeDisplayAmountChanged();

        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await CardPileCmd.Draw(
            choiceContext ?? new BlockingPlayerChoiceContext(),
            DynamicVars.Cards.BaseValue,
            Owner,
            fromHandDraw: false);
    }
}
