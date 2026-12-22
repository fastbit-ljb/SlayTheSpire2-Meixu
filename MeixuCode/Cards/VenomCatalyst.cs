using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class VenomCatalyst : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/venom_catalyst.png",
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<PoisonPower>()];

    public VenomCatalyst()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        MeixuVfx.PlayVenomCatalyst(base.Owner, cardPlay.Target);
        int current = cardPlay.Target.GetPowerAmount<PoisonPower>();
        if (current > 0)
        {
            await PowerCmd.Apply<PoisonPower>(
                choiceContext,
                cardPlay.Target,
                current,
                base.Owner.Creature,
                this);
        }
        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Aether, this, choiceContext);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
}
