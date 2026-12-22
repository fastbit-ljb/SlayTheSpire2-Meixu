using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Combat.SecondaryResources;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class AstralSurge : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/astral_surge.png",
    };

    public const string ArcanaUseId = "meixu.astral_surge.arcana";
    public const int ArcanaCost = 2;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new EnergyVar(2),
            new CardsVar(2),
        };

    public AstralSurge()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
        EnsureArcanaCost();
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        EnsureArcanaCost();
    }

    private void EnsureArcanaCost()
    {
        this.SecondaryResourceUses().Require(ArcanaUseId, MeixuArcana.Id, ArcanaCost);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayArcaneChannel(base.Owner, MeixuVfx.ChannelStyle.AstralSurge);
        await PlayerCmd.GainEnergy(base.DynamicVars.Energy.BaseValue, base.Owner);
        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner, fromHandDraw: false);
        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] AstralSurge played: +{base.DynamicVars.Energy.BaseValue} energy, draw={base.DynamicVars.Cards.BaseValue}");
    }

    protected override void OnUpgrade() => base.DynamicVars.Energy.UpgradeValueBy(1m);
}
