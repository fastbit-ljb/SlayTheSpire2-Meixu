using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Combat.SecondaryResources;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Relics;

public sealed class PrismAstrolabe : ModRelicTemplate, ISecondaryResourceHookListener
{
    private static string RelicImage(string fileName) =>
        "res://Meixu/images/relics/" + fileName;

    public override RelicAssetProfile AssetProfile => new(
        RelicImage("prism_astrolabe.png"),
        RelicImage("prism_astrolabe_outline.png"),
        RelicImage("big/prism_astrolabe.png"));

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DynamicVar("MaxArcana", 2m),
            new DynamicVar("SpendThreshold", 3m),
            new DamageVar(12m, ValueProp.Unpowered),
            new BlockVar(6m, ValueProp.Unpowered),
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
            || context.Amount < DynamicVars["SpendThreshold"].IntValue
            || Owner.Creature.CombatState is not { } combat)
        {
            return;
        }

        var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        var target = enemies.Count > 0
            ? enemies[Owner.RunState.Rng.CombatTargets.NextInt(enemies.Count)]
            : null;

        Flash();
        MeixuVfx.PlayRelicPrismAstrolabe(Owner, target);

        decimal damageAmt = DynamicVars.Damage.BaseValue;
        decimal blockAmt = DynamicVars.Block.BaseValue;
        if (target is not null)
        {
            await CreatureCmd.Damage(
                new BlockingPlayerChoiceContext(), target, damageAmt, ValueProp.Unpowered, Owner.Creature);
        }
        await CreatureCmd.GainBlock(Owner.Creature, blockAmt, ValueProp.Unpowered, null);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] PrismAstrolabe fired: spent={context.Amount} dmg={damageAmt} blk={blockAmt}");
    }
}
