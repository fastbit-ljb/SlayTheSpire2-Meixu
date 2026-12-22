using System;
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
using STS2RitsuLib.Combat.SecondaryResources;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class CrimsonStarfall : ModCardTemplate
{
    public const string ArcanaUseId = "meixu.crimson_starfall.arcana";
    public const int ArcanaCost = 3;

    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/crimson_starfall.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DamageVar(22m, ValueProp.Move),
            new CardsVar(1),
        };

    public CrimsonStarfall()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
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
        var combat = base.CombatState
            ?? throw new InvalidOperationException("CrimsonStarfall requires live combat state.");
        MeixuVfx.PlayCrimsonStarfallFinisher(base.Owner, combat.Enemies);
        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(combat)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);

        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner);
        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Rose, this);
    }

    protected override void OnUpgrade() => base.DynamicVars.Damage.UpgradeValueBy(6m);
}
