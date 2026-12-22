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

public sealed class GrandGrimoire : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/grand_grimoire.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new PowerVar<GrandGrimoirePower>(1m) };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<GrandGrimoirePower>(),
        HoverTipFactory.FromCard<WovenSpell>(),
    ];

    public GrandGrimoire()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayGrandGrimoireCast(base.Owner);
        await PowerCmd.Apply<GrandGrimoirePower>(
            choiceContext,
            base.Owner.Creature,
            base.DynamicVars["GrandGrimoirePower"].BaseValue,
            base.Owner.Creature,
            this);
    }

    protected override void OnUpgrade() => base.EnergyCost.UpgradeBy(-1);
}
