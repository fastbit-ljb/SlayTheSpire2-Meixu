using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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

public sealed class NightshadePetal : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/nightshade_petal.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DamageVar(6m, ValueProp.Move),
            new PowerVar<PoisonPower>(4m),
            new PowerVar<WeakPower>(1m),
            ModCardVars.Int("Blades", 1m),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<PoisonPower>(),
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromCard<RoseBlade>(),
    ];

    public NightshadePetal()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("NightshadePetal requires active combat state.");
        MeixuVfx.PlayNightshadePetal(base.Owner, combat.Enemies);
        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(combat)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);

        var targets = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (targets.Count > 0)
        {
            await PowerCmd.Apply<PoisonPower>(
                choiceContext, targets, base.DynamicVars["PoisonPower"].BaseValue, base.Owner.Creature, this);
            await PowerCmd.Apply<WeakPower>(
                choiceContext, targets, base.DynamicVars["WeakPower"].BaseValue, base.Owner.Creature, this);
        }
        await RoseBlade.AddToHandAsync(base.Owner, base.DynamicVars["Blades"].IntValue, combat);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(2m);
        base.DynamicVars["PoisonPower"].UpgradeValueBy(2m);
        base.DynamicVars["WeakPower"].UpgradeValueBy(1m);
        base.DynamicVars["Blades"].UpgradeValueBy(1m);
    }
}
