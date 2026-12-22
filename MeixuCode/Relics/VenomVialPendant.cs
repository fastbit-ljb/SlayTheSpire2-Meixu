using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Relics;

public sealed class VenomVialPendant : ModRelicTemplate
{
    private HashSet<Creature> _weakenedEnemies = [];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _weakenedEnemies = [];
    }

    private static string RelicImage(string fileName) =>
        "res://Meixu/images/relics/" + fileName;

    public override RelicAssetProfile AssetProfile => new(
        RelicImage("venom_vial_pendant.png"),
        RelicImage("venom_vial_pendant_outline.png"),
        RelicImage("big/venom_vial_pendant.png"));

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [
            HoverTipFactory.FromPower<PoisonPower>(),
            HoverTipFactory.FromPower<WeakPower>(),
        ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new PowerVar<PoisonPower>(4m),
            new DynamicVar("Threshold", 10m),
            new PowerVar<WeakPower>(2m),
        };

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is CombatRoom)
            _weakenedEnemies.Clear();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _weakenedEnemies.Clear();
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || Owner.PlayerCombatState!.TurnNumber > 1
            || Owner.Creature.CombatState is not { } combat)
        {
            return;
        }

        var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count == 0)
            return;

        Flash();
        MeixuVfx.PlayRelicVenomVialPendant(Owner, enemies);
        decimal poisonAmt = DynamicVars["PoisonPower"].BaseValue;
        await PowerCmd.Apply<PoisonPower>(
            choiceContext, enemies, poisonAmt, Owner.Creature, null);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] VenomVialPendant combat start: +{poisonAmt} Poison to {enemies.Count} enemy(s)");
    }

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power is not PoisonPower || power.Owner.IsPlayer || !power.Owner.IsAlive)
            return;
        if (power.Amount < DynamicVars["Threshold"].IntValue)
            return;
        if (!_weakenedEnemies.Add(power.Owner))
            return;

        Flash();
        MeixuVfx.PlayRelicVenomVialPendant(Owner, [power.Owner]);
        decimal weakAmt = DynamicVars["WeakPower"].BaseValue;
        await PowerCmd.Apply<WeakPower>(
            choiceContext, power.Owner, weakAmt, Owner.Creature, null);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] VenomVialPendant threshold proc: Poison={power.Amount} -> +{weakAmt} Weak on {power.Owner.Name}");
    }
}
