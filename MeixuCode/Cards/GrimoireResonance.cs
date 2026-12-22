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

public sealed class GrimoireResonance : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/grimoire_resonance.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new PowerVar<GrimoireResonancePower>(6m) };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<GrimoireResonancePower>(),
        HoverTipFactory.FromCard<WovenSpell>(),
    ];

    public GrimoireResonance()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayArcaneChannel(base.Owner, MeixuVfx.ChannelStyle.GrimoireResonance);
        await PowerCmd.Apply<GrimoireResonancePower>(
            choiceContext,
            base.Owner.Creature,
            base.DynamicVars["GrimoireResonancePower"].BaseValue,
            base.Owner.Creature,
            this);
        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] GrimoireResonance played: +{base.DynamicVars["GrimoireResonancePower"].BaseValue}");
    }

    protected override void OnUpgrade() =>
        base.DynamicVars["GrimoireResonancePower"].UpgradeValueBy(3m);
}
