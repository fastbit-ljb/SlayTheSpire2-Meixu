using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class CelestialSanctum : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/celestial_sanctum.png",
    };

    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new BlockVar(14m, ValueProp.Move),
            new PowerVar<BlurPower>(2m),
            ModCardVars.Int("Notes", 2m),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<BlurPower>(),
        HoverTipFactory.FromCard<RoseNote>(),
    ];

    public CelestialSanctum()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("CelestialSanctum requires active combat state.");
        MeixuVfx.PlayCelestialSanctum(base.Owner);
        await CreatureCmd.GainBlock(base.Owner.Creature, base.DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<BlurPower>(
            choiceContext,
            base.Owner.Creature,
            base.DynamicVars["BlurPower"].BaseValue,
            base.Owner.Creature,
            this);

        int count = base.DynamicVars["Notes"].IntValue;
        for (int i = 0; i < count; i++)
        {
            var note = combat.CreateCard<RoseNote>(base.Owner);
            await CardPileCmd.AddGeneratedCardToCombat(
                note, PileType.Hand, base.Owner, CardPilePosition.Bottom);
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Block.UpgradeValueBy(6m);
        base.DynamicVars["BlurPower"].UpgradeValueBy(1m);
    }
}
