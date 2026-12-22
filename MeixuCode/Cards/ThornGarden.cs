using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class ThornGarden : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/thorn_garden.png",
    };

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new BlockVar(8m, ValueProp.Move),
            new PowerVar<ThornsPower>(3m),
            ModCardVars.Int("Blades", 1m),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<ThornsPower>(),
        HoverTipFactory.FromCard<RoseBlade>(),
    ];

    public ThornGarden()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayBarrierWard(base.Owner, MeixuVfx.ShieldStyle.ThornGarden);
        await CreatureCmd.GainBlock(base.Owner.Creature, base.DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<ThornsPower>(
            choiceContext,
            base.Owner.Creature,
            base.DynamicVars["ThornsPower"].BaseValue,
            base.Owner.Creature,
            this);
        await RoseBlade.AddToHandAsync(base.Owner, base.DynamicVars["Blades"].IntValue, base.CombatState);
        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Rose, this);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Block.UpgradeValueBy(3m);
        base.DynamicVars["ThornsPower"].UpgradeValueBy(2m);
        base.DynamicVars["Blades"].UpgradeValueBy(1m);
    }
}
