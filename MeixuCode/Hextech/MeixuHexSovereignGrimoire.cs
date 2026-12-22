using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Cards;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace Meixu.Hextech;

/// <summary>
/// Prismatic Meixu Hextech Rune: Sovereign Grimoire (终章圣典).
/// At the start of each turn, gain 2 Arcana. Whenever you recite a Woven Spell, Upgrade it
/// and deal 12 damage to ALL enemies; Rose, Gleam, and Aether Runes respectively also apply
/// 4 Poison to ALL enemies, grant 8 Block, and draw 1 card (draw up to 2 times per turn).
/// </summary>
public sealed class MeixuHexSovereignGrimoire : MeixuHextechRuneBase
{
    public const int MaxDrawsPerTurn = 2;

    private int _drawsThisTurn;

    protected override string IconSlug => "hextech_sovereign_grimoire";
    public override bool ShowCounter => true;
    public override int DisplayAmount => _drawsThisTurn;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DynamicVar("Arcana", 2m),
            new DamageVar(12m, ValueProp.Unpowered),
            new PowerVar<PoisonPower>(4m),
            new BlockVar(8m, ValueProp.Unpowered),
            new CardsVar(1),
            new DynamicVar("DrawLimit", MaxDrawsPerTurn),
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [
            HoverTipFactory.FromCard<WovenSpell>(),
            HoverTipFactory.FromPower<PoisonPower>(),
        ];

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is CombatRoom)
            ResetCounter();
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner)
            return;

        ResetCounter();
        Flash();
        await MeixuArcana.Gain(Owner, DynamicVars["Arcana"].IntValue, this);
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetCounter();
        return Task.CompletedTask;
    }

    private void ResetCounter()
    {
        _drawsThisTurn = 0;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    internal async Task TriggerOnCompileAsync(
        WovenSpell spell, MeixuRune[] snapshot, PlayerChoiceContext? choiceContext)
    {
        if (Owner.Creature.CombatState is not { } combat)
            return;

        Flash();
        if (spell.IsUpgradable)
            CardCmd.Upgrade(spell);

        var ctx = choiceContext ?? new BlockingPlayerChoiceContext();
        var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        MeixuVfx.PlayElementalNova(Owner, enemies, MeixuVfx.MagicElement.Prism);

        if (enemies.Count > 0)
        {
            await CreatureCmd.Damage(
                ctx, enemies, DynamicVars.Damage.BaseValue, ValueProp.Unpowered, Owner.Creature);
        }

        if (snapshot.Contains(MeixuRune.Rose))
        {
            var alive = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
            if (alive.Count > 0)
            {
                await PowerCmd.Apply<PoisonPower>(
                    ctx, alive, DynamicVars["PoisonPower"].BaseValue, Owner.Creature, null);
            }
        }

        if (snapshot.Contains(MeixuRune.Gleam))
        {
            await CreatureCmd.GainBlock(
                Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Unpowered, null);
        }

        int drawLimit = DynamicVars["DrawLimit"].IntValue;
        if (snapshot.Contains(MeixuRune.Aether) && _drawsThisTurn < drawLimit)
        {
            _drawsThisTurn++;
            Status = _drawsThisTurn >= drawLimit ? RelicStatus.Normal : RelicStatus.Active;
            InvokeDisplayAmountChanged();
            await CardPileCmd.Draw(ctx, DynamicVars.Cards.BaseValue, Owner, fromHandDraw: false);
        }
    }
}
