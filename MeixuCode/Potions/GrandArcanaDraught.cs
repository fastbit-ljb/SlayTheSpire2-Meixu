using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Cards;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Potions;

public sealed class GrandArcanaDraught : ModPotionTemplate
{
    private static readonly MeixuRune[] FillOrder =
    [
        MeixuRune.Rose,
        MeixuRune.Gleam,
        MeixuRune.Aether,
    ];

    public override PotionAssetProfile AssetProfile => new(
        ImagePath: "res://Meixu/images/potions/grand_arcana_draught.png",
        OutlinePath: "res://Meixu/images/potions/grand_arcana_draught_outline.png");

    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyPlayer;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [
            HoverTipFactory.ForEnergy(this),
            HoverTipFactory.FromCard<WovenSpell>(),
        ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new EnergyVar(2) };

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        var player = target!.Player!;
        MeixuVfx.PlayPotionGrandArcanaDraught(player);

        int missing = MeixuArcana.GetMax(player) - MeixuArcana.Get(player);
        if (missing > 0)
            await MeixuArcana.Gain(player, missing, this);

        decimal energyGain = DynamicVars.Energy.BaseValue;
        await PlayerCmd.GainEnergy(energyGain, player);

        int index = 0;
        while (!MeixuGrimoire.IsFull(player) && index < FillOrder.Length)
        {
            await MeixuGrimoire.TryInscribeAsync(player, FillOrder[index], this, choiceContext);
            index++;
        }

        var spell = await MeixuGrimoire.TryCompileAsync(
            player, this, freeThisTurn: true, choiceContext: choiceContext);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] GrandArcanaDraught used: arcana+{missing} energy+{energyGain} compiled={spell != null}");
    }
}
