using System;
using System.Collections.Generic;
using System.Linq;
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
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class VenomousWaltz : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/venomous_waltz.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DamageVar(10m, ValueProp.Move),
            new PowerVar<PoisonPower>(5m),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<PoisonPower>()];

    public VenomousWaltz()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("VenomousWaltz requires active combat state.");
        MeixuVfx.PlayVenomousWaltz(base.Owner, combat.Enemies);
        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(combat)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);

        var targets = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (targets.Count > 0)
        {
            await PowerCmd.Apply<PoisonPower>(
                choiceContext,
                targets,
                base.DynamicVars["PoisonPower"].BaseValue,
                base.Owner.Creature,
                this);
        }

        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Rose, this, choiceContext);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(4m);
        base.DynamicVars["PoisonPower"].UpgradeValueBy(2m);
    }
}
