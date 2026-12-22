using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Powers;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class AstralGrimoire : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/astral_grimoire.png",
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Innate];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new PowerVar<AstralGrimoirePower>(1m) };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<AstralGrimoirePower>(),
        HoverTipFactory.FromCard<WovenSpell>(),
    ];

    public AstralGrimoire()
        : base(1, CardType.Power, CardRarity.Ancient, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayAstralGrimoireCast(base.Owner);
        await PowerCmd.Apply<AstralGrimoirePower>(
            choiceContext,
            base.Owner.Creature,
            base.DynamicVars["AstralGrimoirePower"].BaseValue,
            base.Owner.Creature,
            this);
    }

    protected override void OnUpgrade() => base.EnergyCost.UpgradeBy(-1);
}
