using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class AlchemicalInfusion : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/alchemical_infusion.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new CardsVar(2) };

    public AlchemicalInfusion()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayArcaneChannel(base.Owner, MeixuVfx.ChannelStyle.AlchemicalInfusion);
        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner, fromHandDraw: false);
        bool inscribed = await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Aether, this);
        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] AlchemicalInfusion played: draw={base.DynamicVars.Cards.BaseValue} inscribed={inscribed}");
    }

    protected override void OnUpgrade() => base.DynamicVars.Cards.UpgradeValueBy(1m);
}
