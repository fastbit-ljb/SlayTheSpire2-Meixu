using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class CrimsonMantle : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/crimson_mantle.png",
    };

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new BlockVar(7m, ValueProp.Move),
            ModCardVars.Int("Blades", 1m),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromCard<RoseBlade>()];

    public CrimsonMantle()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayBarrierWard(base.Owner, MeixuVfx.ShieldStyle.CrimsonMantle);
        await CreatureCmd.GainBlock(base.Owner.Creature, base.DynamicVars.Block, cardPlay);
        await RoseBlade.AddToHandAsync(base.Owner, base.DynamicVars["Blades"].IntValue, base.CombatState);
        bool inscribed = await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Gleam, this);
        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] CrimsonMantle played: blk={base.DynamicVars.Block.BaseValue} inscribed={inscribed}");
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Block.UpgradeValueBy(3m);
        base.DynamicVars["Blades"].UpgradeValueBy(1m);
    }
}
