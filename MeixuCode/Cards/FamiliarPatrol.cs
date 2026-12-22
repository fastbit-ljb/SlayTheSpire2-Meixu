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

public sealed class FamiliarPatrol : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/familiar_patrol.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new PowerVar<FamiliarPatrolPower>(4m) };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<FamiliarPatrolPower>(),
        HoverTipFactory.FromCard<RoseNote>(),
        HoverTipFactory.FromCard<RoseBlade>(),
    ];

    public FamiliarPatrol()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayFamiliarPatrolCast(base.Owner);
        await PowerCmd.Apply<FamiliarPatrolPower>(
            choiceContext,
            base.Owner.Creature,
            base.DynamicVars["FamiliarPatrolPower"].BaseValue,
            base.Owner.Creature,
            this);
    }

    protected override void OnUpgrade() => base.DynamicVars["FamiliarPatrolPower"].UpgradeValueBy(2m);
}
