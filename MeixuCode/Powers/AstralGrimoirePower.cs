using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Cards;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class AstralGrimoirePower : ModPowerTemplate
{
    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/grimoire_resonance.png",
        BigIconPath: "res://Meixu/images/powers/big/grimoire_resonance.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromCard<WovenSpell>()];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Amount <= 0 || cardPlay.Player != Owner.Player
            || cardPlay.Card == null
            || cardPlay.Card is AstralGrimoire
            || MeixuGrimoire.IsFull(cardPlay.Player))
        {
            return;
        }

        MeixuRune? rune = cardPlay.Card.Type switch
        {
            CardType.Attack => MeixuRune.Rose,
            CardType.Skill => MeixuRune.Gleam,
            CardType.Power => MeixuRune.Aether,
            _ => null,
        };
        if (rune is not { } toInscribe)
            return;

        Flash();
        bool inscribed = await MeixuGrimoire.TryInscribeAsync(cardPlay.Player, toInscribe, this, choiceContext);
        if (inscribed)
            MeixuVfx.PlayAstralGrimoireProc(cardPlay.Player, toInscribe);
    }
}
