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

public sealed class ChainArc : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/chain_arc.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DamageVar(7m, ValueProp.Move),
            ModCardVars.Int("ArcDamage", 5m),
            ModCardVars.Int("Bounces", 2m),
            new CardsVar(1),
        };

    public ChainArc()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        var combat = base.CombatState
            ?? throw new InvalidOperationException("ChainArc requires active combat state.");

        var primary = cardPlay.Target;
        MeixuVfx.PlayChainLightningHop(base.Owner.Creature, primary, hopIndex: 0, isInitialCast: true);
        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(primary)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);

        int bounces = (int)base.DynamicVars["Bounces"].BaseValue;
        decimal arcDamage = base.DynamicVars["ArcDamage"].BaseValue;
        var prev = primary;
        var hitSet = new HashSet<Creature> { primary };

        for (int hop = 1; hop <= bounces; hop++)
        {
            var alive = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
            if (alive.Count == 0)
                break;

            var others = alive.Where(e => e != prev).ToList();
            if (others.Count > 0)
            {
                var unhit = others.Where(e => !hitSet.Contains(e)).ToList();
                var pool = unhit.Count > 0 ? unhit : others;
                var next = pool[base.Owner.RunState.Rng.CombatTargets.NextInt(pool.Count)];

                await Cmd.CustomScaledWait(0.045f, 0.075f);
                MeixuVfx.PlayChainLightningHop(prev, next, hopIndex: hop, isInitialCast: false);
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
                // Single-enemy (Boss) fallback: strike down one extra light bolt and stop.
                var solo = alive[0];
                await Cmd.CustomScaledWait(0.045f, 0.075f);
                MeixuVfx.PlayChainLightningHop(solo, solo, hopIndex: hop, isInitialCast: false);
                await DamageCmd.Attack(arcDamage)
                    .FromCard(this, cardPlay)
                    .Targeting(solo)
                    .WithHitFx("vfx/vfx_starry_impact")
                    .Execute(choiceContext);
                break;
            }
        }

        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Aether, this, choiceContext);
        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(2m);
        base.DynamicVars["ArcDamage"].UpgradeValueBy(2m);
        base.DynamicVars["Bounces"].UpgradeValueBy(1m);
    }
}
