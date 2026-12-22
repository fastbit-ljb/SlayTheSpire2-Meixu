using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Cards;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Relics;

public sealed class CrimsonDiadem : ModRelicTemplate
{
    private static string RelicImage(string fileName) =>
        "res://Meixu/images/relics/" + fileName;

    public override RelicAssetProfile AssetProfile => new(
        RelicImage("crimson_diadem.png"),
        RelicImage("crimson_diadem_outline.png"),
        RelicImage("big/crimson_diadem.png"));

    public override RelicRarity Rarity => RelicRarity.Rare;
    protected override bool IncludeEnergyHoverTip => true;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [
            HoverTipFactory.FromPower<ThornsPower>(),
            HoverTipFactory.FromCard<WovenSpell>(),
        ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new EnergyVar(1),
            new PowerVar<ThornsPower>(2m),
        };

    internal async Task TriggerOnAlternatingRhythmAsync(PlayerChoiceContext? choiceContext)
    {
        Flash();
        MeixuVfx.PlayRelicCrimsonDiadem(Owner);
        decimal energyGain = DynamicVars.Energy.BaseValue;
        decimal thornsAmt = DynamicVars["ThornsPower"].BaseValue;
        await PlayerCmd.GainEnergy(energyGain, Owner);
        await PowerCmd.Apply<ThornsPower>(
            choiceContext ?? new BlockingPlayerChoiceContext(),
            Owner.Creature,
            thornsAmt,
            Owner.Creature,
            null);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] CrimsonDiadem fired: +{energyGain} energy, +{thornsAmt} Thorns");
    }
}
