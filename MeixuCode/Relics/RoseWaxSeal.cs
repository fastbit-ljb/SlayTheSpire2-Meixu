using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Relics;

public sealed class RoseWaxSeal : ModRelicTemplate
{
    private bool _usedThisCombat;

    private static string RelicImage(string fileName) =>
        "res://Meixu/images/relics/" + fileName;

    public override RelicAssetProfile AssetProfile => new(
        RelicImage("rose_wax_seal.png"),
        RelicImage("rose_wax_seal_outline.png"),
        RelicImage("big/rose_wax_seal.png"));

    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<PoisonPower>()];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new BlockVar(8m, ValueProp.Unpowered),
            new PowerVar<PoisonPower>(3m),
        };

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is CombatRoom)
        {
            _usedThisCombat = false;
            Status = RelicStatus.Active;
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _usedThisCombat = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    internal async Task TriggerOnRoseInscribedAsync(PlayerChoiceContext? choiceContext)
    {
        if (_usedThisCombat || Owner.Creature.CombatState is not { } combat)
            return;

        _usedThisCombat = true;
        Status = RelicStatus.Normal;
        var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        Flash();
        MeixuVfx.PlayRelicRoseWaxSeal(Owner, enemies);

        decimal blockGain = DynamicVars.Block.BaseValue;
        decimal poisonAmt = DynamicVars["PoisonPower"].BaseValue;
        await CreatureCmd.GainBlock(Owner.Creature, blockGain, ValueProp.Unpowered, null);
        if (enemies.Count > 0)
        {
            await PowerCmd.Apply<PoisonPower>(
                choiceContext ?? new BlockingPlayerChoiceContext(),
                enemies,
                poisonAmt,
                Owner.Creature,
                null);
        }

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] RoseWaxSeal fired: +{blockGain} Block, +{poisonAmt} Poison to {enemies.Count} enemy(s)");
    }
}
