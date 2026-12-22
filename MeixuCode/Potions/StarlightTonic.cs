using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Potions;

public sealed class StarlightTonic : ModPotionTemplate
{
    public override PotionAssetProfile AssetProfile => new(
        ImagePath: "res://Meixu/images/potions/starlight_tonic.png",
        OutlinePath: "res://Meixu/images/potions/starlight_tonic_outline.png");

    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyPlayer;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DynamicVar("Arcana", 3m),
            new CardsVar(2),
        };

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        var player = target!.Player!;
        int arcanaGain = DynamicVars["Arcana"].IntValue;
        decimal drawCount = DynamicVars.Cards.BaseValue;

        MeixuVfx.PlayArcaneChannel(player, MeixuVfx.ChannelStyle.StarlightTonic);
        await MeixuArcana.Gain(player, arcanaGain, this);
        await CardPileCmd.Draw(choiceContext, drawCount, player, fromHandDraw: false);
        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] StarlightTonic used: +{arcanaGain} Arcana, draw {drawCount}");
    }
}
