using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class BloomingVenomPower : ModPowerTemplate
{
    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/blooming_venom.png",
        BigIconPath: "res://Meixu/images/powers/big/blooming_venom.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<PoisonPower>()];

    internal async Task TriggerOnRoseInscribedAsync(PlayerChoiceContext? choiceContext)
    {
        if (Amount <= 0 || Owner.CombatState is not { } combat)
            return;

        var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count == 0)
            return;

        Flash();
        MeixuVfx.PlayBloomingVenomProc(enemies);
        await PowerCmd.Apply<PoisonPower>(
            choiceContext ?? new BlockingPlayerChoiceContext(),
            enemies,
            Amount,
            Owner,
            null);
    }
}
