using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Audio;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Combat.SecondaryResources;

namespace Meixu.Hextech;

/// <summary>
/// Gold Meixu Hextech Rune: Storm Prism (雷霆秘匣).
/// Increase max Arcana by 3. Whenever you spend Arcana, deal 4 damage per Arcana spent
/// to a random enemy and chain that damage to another random enemy.
/// </summary>
public sealed class MeixuHexStormPrism : MeixuHextechRuneBase, ISecondaryResourceHookListener
{
    protected override string IconSlug => "hextech_storm_prism";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DynamicVar("MaxArcana", 3m),
            new DamageVar(4m, ValueProp.Unpowered),
        };

    public decimal ModifyMaxSecondaryResource(SecondaryResourceMaxContext context, decimal amount)
    {
        if (context.Player == Owner && context.Definition.Id == MeixuArcana.Id)
            return amount + DynamicVars["MaxArcana"].BaseValue;
        return amount;
    }

    public async Task AfterSecondaryResourceSpent(SecondaryResourceSpendContext context)
    {
        if (context.Player != Owner
            || context.Definition.Id != MeixuArcana.Id
            || context.Amount <= 0
            || Owner.Creature.CombatState is not { } combat)
        {
            return;
        }

        var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count == 0)
            return;

        decimal damageAmt = DynamicVars.Damage.BaseValue * context.Amount;
        var primary = enemies[Owner.RunState.Rng.CombatTargets.NextInt(enemies.Count)];

        Flash();
        MeixuAudio.PlayLightningArc(0.75f);
        MeixuVfx.PlayChainLightningHop(Owner.Creature, primary, 0);
        await CreatureCmd.Damage(
            new BlockingPlayerChoiceContext(), primary, damageAmt, ValueProp.Unpowered, Owner.Creature);

        var others = combat.HittableEnemies.Where(e => e.IsAlive && e != primary).ToList();
        if (others.Count > 0)
        {
            var secondary = others[Owner.RunState.Rng.CombatTargets.NextInt(others.Count)];
            MeixuVfx.PlayChainLightningHop(primary, secondary, 1);
            await CreatureCmd.Damage(
                new BlockingPlayerChoiceContext(), secondary, damageAmt, ValueProp.Unpowered, Owner.Creature);
        }
    }
}
