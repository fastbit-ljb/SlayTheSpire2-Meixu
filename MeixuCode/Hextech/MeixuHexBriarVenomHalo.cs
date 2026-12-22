using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Meixu.Hextech;

/// <summary>
/// Prismatic Meixu Hextech Rune: Briar Venom Halo (荆毒星冕).
/// At the start of each combat, gain 6 Thorns and apply 6 Poison to ALL enemies.
/// Whenever you play a 0-cost card, gain 1 Thorns and apply 2 Poison to ALL enemies.
/// </summary>
public sealed class MeixuHexBriarVenomHalo : MeixuHextechRuneBase
{
    protected override string IconSlug => "hextech_briar_venom_halo";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DynamicVar("StartThorns", 6m),
            new DynamicVar("StartPoison", 6m),
            new PowerVar<ThornsPower>(1m),
            new PowerVar<PoisonPower>(2m),
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [
            HoverTipFactory.FromPower<ThornsPower>(),
            HoverTipFactory.FromPower<PoisonPower>(),
        ];

    public override async Task AfterSideTurnStart(
        CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (Owner.PlayerCombatState is not { } combat
            || !participants.Contains(Owner.Creature)
            || combat.TurnNumber > 1
            || Owner.Creature.CombatState is not { } cs)
        {
            return;
        }

        Flash();
        var enemies = cs.HittableEnemies.Where(e => e.IsAlive).ToList();
        MeixuVfx.PlayElementalNova(Owner, enemies, MeixuVfx.MagicElement.Venom);

        var ctx = new BlockingPlayerChoiceContext();
        await PowerCmd.Apply<ThornsPower>(
            ctx, Owner.Creature, DynamicVars["StartThorns"].BaseValue, Owner.Creature, null);
        if (enemies.Count > 0)
        {
            await PowerCmd.Apply<PoisonPower>(
                ctx, enemies, DynamicVars["StartPoison"].BaseValue, Owner.Creature, null);
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner
            || cardPlay.Resources.EnergyValue != 0
            || Owner.Creature.CombatState is not { } cs)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<ThornsPower>(
            choiceContext, Owner.Creature, DynamicVars["ThornsPower"].BaseValue, Owner.Creature, null);

        var enemies = cs.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count > 0)
        {
            await PowerCmd.Apply<PoisonPower>(
                choiceContext, enemies, DynamicVars["PoisonPower"].BaseValue, Owner.Creature, null);
        }
    }
}
