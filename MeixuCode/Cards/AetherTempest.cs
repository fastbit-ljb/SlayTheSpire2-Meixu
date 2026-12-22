using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class AetherTempest : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/aether_tempest.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DamageVar(11m, ValueProp.Move),
            ModCardVars.Int("BoltDamage", 3m),
            new CardsVar(1),
        };

    public AetherTempest()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("AetherTempest requires active combat state.");
        int arcana = MeixuArcana.Get(base.Owner);
        MeixuVfx.PlayAetherTempestFinisher(base.Owner, combat.Enemies, arcana);

        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(combat)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);

        if (arcana > 0)
        {
            await DamageCmd.Attack(base.DynamicVars["BoltDamage"].BaseValue)
                .WithHitCount(arcana)
                .FromCard(this, cardPlay)
                .TargetingRandomOpponents(combat)
                .WithHitFx("vfx/vfx_starry_impact")
                .Execute(choiceContext);
        }
        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(4m);
        base.DynamicVars["BoltDamage"].UpgradeValueBy(2m);
    }
}
