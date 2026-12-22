using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class BottledStarlight : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/bottled_starlight.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            ModCardVars.Int("Arcana", 2m),
            ModCardVars.Int("Notes", 1m),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromCard<RoseNote>()];

    public BottledStarlight()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("BottledStarlight requires active combat state.");
        MeixuVfx.PlayBottledStarlight(base.Owner);
        await MeixuArcana.Gain(base.Owner, base.DynamicVars["Arcana"].IntValue, this);
        int count = base.DynamicVars["Notes"].IntValue;
        for (int i = 0; i < count; i++)
        {
            var note = combat.CreateCard<RoseNote>(base.Owner);
            await CardPileCmd.AddGeneratedCardToCombat(
                note, PileType.Hand, base.Owner, CardPilePosition.Bottom);
        }
        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Gleam, this, choiceContext);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["Arcana"].UpgradeValueBy(1m);
        base.DynamicVars["Notes"].UpgradeValueBy(1m);
    }
}
