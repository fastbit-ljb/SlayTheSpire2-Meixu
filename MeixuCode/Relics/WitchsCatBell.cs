using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Utils;

namespace Meixu.Relics;

public sealed class WitchsCatBell : ModRelicTemplate
{
    private const int Threshold = 3;

    private static readonly SavedAttachedState<WitchsCatBell, int> ProgressState =
        new($"{MainFile.ModId}_witchs_cat_bell_progress", () => 0);

    private static string RelicImage(string fileName) =>
        "res://Meixu/images/relics/" + fileName;

    public override RelicAssetProfile AssetProfile => new(
        RelicImage("witchs_cat_bell.png"),
        RelicImage("witchs_cat_bell_outline.png"),
        RelicImage("big/witchs_cat_bell.png"));

    public override RelicRarity Rarity => RelicRarity.Rare;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Progress;

    public int Progress => ProgressState[this];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DynamicVar("Cards", Threshold),
            new DamageVar(7m, ValueProp.Unpowered),
            new BlockVar(5m, ValueProp.Unpowered),
        };

    private void SetProgress(int value)
    {
        AssertMutable();
        ProgressState[this] = value;
        InvokeDisplayAmountChanged();
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner
            || cardPlay.Resources.EnergyValue != 0
            || Owner.Creature.CombatState is not { } combat)
        {
            return;
        }

        int next = (Progress + 1) % Threshold;
        SetProgress(next);
        Status = next == Threshold - 1 ? RelicStatus.Active : RelicStatus.Normal;
        if (next != 0)
            return;

        Status = RelicStatus.Normal;
        var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        Flash();
        MeixuVfx.PlayRelicWitchsCatBell(Owner, enemies);

        decimal damageAmt = DynamicVars.Damage.BaseValue;
        decimal blockAmt = DynamicVars.Block.BaseValue;
        if (enemies.Count > 0)
        {
            await CreatureCmd.Damage(
                choiceContext, enemies, damageAmt, ValueProp.Unpowered, Owner.Creature);
        }
        await CreatureCmd.GainBlock(Owner.Creature, blockAmt, ValueProp.Unpowered, null);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] WitchsCatBell fired: dmg={damageAmt} to {enemies.Count} enemy(s), blk={blockAmt}");
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }
}
