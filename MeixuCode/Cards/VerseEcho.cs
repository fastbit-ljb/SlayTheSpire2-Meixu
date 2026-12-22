using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Powers;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class VerseEcho : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/verse_echo.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { ModCardVars.Int("Arcana", 2m) };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromCard<WovenSpell>()];

    public VerseEcho()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayVerseEcho(base.Owner);
        if (MeixuGrimoire.IsFull(base.Owner))
        {
            var combat = base.CombatState
                ?? throw new InvalidOperationException("VerseEcho requires active combat state.");
            MeixuRune[] snapshot = MeixuGrimoire.GetRunes(base.Owner).ToArray();
            bool doubleStats = base.Owner.Creature.GetPower<AstralGrimoirePower>() is { Amount: > 0 };
            await MeixuGrimoire.TryCompileAsync(base.Owner, this, freeThisTurn: true, choiceContext: choiceContext);

            var second = combat.CreateCard<WovenSpell>(base.Owner);
            second.Configure(snapshot, doubleStats);
            second.SetToFreeThisTurn();
            second.SetFreeArcana();
            await CardPileCmd.AddGeneratedCardToCombat(
                second, PileType.Hand, base.Owner, CardPilePosition.Bottom);
        }
        else
        {
            await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Aether, this, choiceContext);
            await MeixuArcana.Gain(base.Owner, base.DynamicVars["Arcana"].IntValue, this);
        }
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
        base.DynamicVars["Arcana"].UpgradeValueBy(1m);
    }
}
