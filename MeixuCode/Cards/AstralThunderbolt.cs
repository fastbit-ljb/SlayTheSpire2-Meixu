using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class AstralThunderbolt : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/astral_thunderbolt.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DamageVar(14m, ValueProp.Move),
            ModCardVars.Int("ArcDamage", 7m),
            ModCardVars.Int("SoloDamage", 4m),
            ModCardVars.Int("BaseBounces", 2m),
            new CardsVar(1),
        };

    public AstralThunderbolt()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        var combat = base.CombatState
            ?? throw new InvalidOperationException("AstralThunderbolt requires active combat state.");

        int spent = await MeixuArcana.SpendAllAsync(base.Owner, this, this);
        int totalBounces = (int)base.DynamicVars["BaseBounces"].BaseValue + spent;
        decimal arcDamage = base.DynamicVars["ArcDamage"].BaseValue;
        decimal soloDamage = base.DynamicVars["SoloDamage"].BaseValue;

        var primary = cardPlay.Target;
        MeixuVfx.PlayAstralThunderboltClimax(base.Owner, primary, spent);
        await Cmd.CustomScaledWait(0.08f, 0.11f);

        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(primary)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);

        var prev = primary;
        var hitSet = new HashSet<Creature> { primary };

        for (int hop = 1; hop <= totalBounces; hop++)
        {
            var alive = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
            if (alive.Count == 0)
                break;

            await Cmd.CustomScaledWait(0.035f, 0.055f);
            var others = alive.Where(e => e != prev).ToList();
            if (others.Count > 0)
            {
                var unhit = others.Where(e => !hitSet.Contains(e)).ToList();
                var pool = unhit.Count > 0 ? unhit : others;
                var next = pool[base.Owner.RunState.Rng.CombatTargets.NextInt(pool.Count)];

                MeixuVfx.PlayChainLightningHop(prev, next, hopIndex: hop, isInitialCast: false, highVoltage: true);
                await DamageCmd.Attack(arcDamage)
                    .FromCard(this, cardPlay)
                    .Targeting(next)
                    .WithHitFx("vfx/vfx_starry_impact")
                    .Execute(choiceContext);

                prev = next;
                hitSet.Add(next);
            }
            else
            {
                var solo = alive[0];
                MeixuVfx.PlayChainLightningHop(solo, solo, hopIndex: hop, isInitialCast: false, highVoltage: true);
                await DamageCmd.Attack(soloDamage)
                    .FromCard(this, cardPlay)
                    .Targeting(solo)
                    .WithHitFx("vfx/vfx_starry_impact")
                    .Execute(choiceContext);
            }
        }

        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(4m);
        base.DynamicVars["ArcDamage"].UpgradeValueBy(3m);
        base.DynamicVars["SoloDamage"].UpgradeValueBy(2m);
    }
}
