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

public sealed class ThornAura : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/thorn_aura.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new PowerVar<ThornAuraPower>(3m) };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<ThornAuraPower>(),
        HoverTipFactory.FromPower<ThornsPower>(),
        HoverTipFactory.FromPower<WeakPower>(),
    ];

    public ThornAura()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayThornAuraCast(base.Owner);
        await PowerCmd.Apply<ThornAuraPower>(
            choiceContext,
            base.Owner.Creature,
            base.DynamicVars["ThornAuraPower"].BaseValue,
            base.Owner.Creature,
            this);
    }

    protected override void OnUpgrade() => base.DynamicVars["ThornAuraPower"].UpgradeValueBy(2m);
}
