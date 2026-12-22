using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Potions;

public sealed class VenomRoseElixir : ModPotionTemplate
{
    public override PotionAssetProfile AssetProfile => new(
        ImagePath: "res://Meixu/images/potions/venom_rose_elixir.png",
        OutlinePath: "res://Meixu/images/potions/venom_rose_elixir_outline.png");

    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AllEnemies;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [
            HoverTipFactory.FromPower<PoisonPower>(),
            HoverTipFactory.FromPower<VulnerablePower>(),
            HoverTipFactory.FromPower<WeakPower>(),
        ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new PowerVar<PoisonPower>(7m),
            new PowerVar<VulnerablePower>(2m),
            new PowerVar<WeakPower>(2m),
        };

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        var enemies = Owner.Creature.CombatState!.HittableEnemies.Where(e => e.IsAlive).ToList();
        MeixuVfx.PlayPotionVenomRoseElixir(Owner, enemies);

        decimal poisonAmt = DynamicVars["PoisonPower"].BaseValue;
        decimal vulnAmt = DynamicVars["VulnerablePower"].BaseValue;
        decimal weakAmt = DynamicVars["WeakPower"].BaseValue;

        if (enemies.Count > 0)
        {
            await PowerCmd.Apply<PoisonPower>(choiceContext, enemies, poisonAmt, Owner.Creature, null);
            await PowerCmd.Apply<VulnerablePower>(choiceContext, enemies, vulnAmt, Owner.Creature, null);
            await PowerCmd.Apply<WeakPower>(choiceContext, enemies, weakAmt, Owner.Creature, null);
        }

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] VenomRoseElixir used: poison={poisonAmt} vuln={vulnAmt} weak={weakAmt} enemies={enemies.Count}");
    }
}
