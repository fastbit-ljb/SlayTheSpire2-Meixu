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
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class AstralSovereign : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/astral_sovereign.png",
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new PowerVar<BufferPower>(2m) };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<BufferPower>()];

    public AstralSovereign()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayAstralSovereign(base.Owner);
        int missing = MeixuArcana.GetMax(base.Owner) - MeixuArcana.Get(base.Owner);
        if (missing > 0)
            await MeixuArcana.Gain(base.Owner, missing, this);

        await PowerCmd.Apply<BufferPower>(
            choiceContext,
            base.Owner.Creature,
            base.DynamicVars["BufferPower"].BaseValue,
            base.Owner.Creature,
            this);

        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Rose, this, choiceContext);
        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Gleam, this, choiceContext);
        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Aether, this, choiceContext);
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
        base.DynamicVars["BufferPower"].UpgradeValueBy(1m);
    }
}
