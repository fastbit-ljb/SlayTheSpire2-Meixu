using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Cards;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace Meixu.Hextech;

/// <summary>
/// Silver Meixu Hextech Rune: Familiar Encore (使魔协奏).
/// At the start of each combat, add 1 Rose Note and 1 Rose Blade into your Hand.
/// Whenever you play a Rose Note or Rose Blade, gain 3 Block.
/// </summary>
public sealed class MeixuHexFamiliarEncore : MeixuHextechRuneBase
{
    protected override string IconSlug => "hextech_familiar_encore";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new CardsVar(1),
            new BlockVar(3m, ValueProp.Unpowered),
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [
            HoverTipFactory.FromCard<RoseNote>(),
            HoverTipFactory.FromCard<RoseBlade>(),
        ];

    public override async Task AfterSideTurnStart(
        CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (Owner.PlayerCombatState is not { } combat
            || !participants.Contains(Owner.Creature)
            || combat.TurnNumber > 1
            || Owner.Creature.CombatState is not { } cs)
        {
            return;
        }

        Flash();
        MeixuVfx.PlayRelicPulse(Owner, MeixuVfx.MagicElement.Starlight);

        int count = DynamicVars.Cards.IntValue;
        for (int i = 0; i < count; i++)
        {
            var note = cs.CreateCard<RoseNote>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(
                note, PileType.Hand, Owner, CardPilePosition.Bottom);
        }

        await RoseBlade.AddToHandAsync(Owner, count, cs);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner || cardPlay.Card is not (RoseNote or RoseBlade))
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Unpowered, null);
    }
}
