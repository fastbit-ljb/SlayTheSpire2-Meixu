using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Powers;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class ArcanaAscension : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/arcana_ascension.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new PowerVar<ArcanaAscensionPower>(1m) };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<ArcanaAscensionPower>(),
        HoverTipFactory.FromPower<VigorPower>(),
    ];

    public ArcanaAscension()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayArcanaAscensionCast(base.Owner);
        await PowerCmd.Apply<ArcanaAscensionPower>(
            choiceContext,
            base.Owner.Creature,
            base.DynamicVars["ArcanaAscensionPower"].BaseValue,
            base.Owner.Creature,
            this);
    }

    protected override void OnUpgrade() => base.EnergyCost.UpgradeBy(-1);
}
