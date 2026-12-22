using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

/// <summary>
/// Event Card #1: Petal Vow (繁花之誓), obtained from BlossomVow.
/// 0-cost Retain Exhaust Skill: gain Arcana, inscribe Rose & Gleam Runes, gain Energy, and draw cards.
/// </summary>
public sealed class PetalVow : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/petal_vow.png",
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Retain, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            ModCardVars.Int("Arcana", 3m),
            new EnergyVar(1),
            new CardsVar(2),
        };

    public PetalVow()
        : base(0, CardType.Skill, CardRarity.Event, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayPetalVow(base.Owner);
        await MeixuArcana.Gain(base.Owner, base.DynamicVars["Arcana"].IntValue, this);
        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Rose, this, choiceContext);
        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Gleam, this, choiceContext);
        await PlayerCmd.GainEnergy(base.DynamicVars.Energy.BaseValue, base.Owner);
        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner, fromHandDraw: false);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Arcana"].UpgradeValueBy(1m);
        base.DynamicVars.Energy.UpgradeValueBy(1m);
        base.DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
