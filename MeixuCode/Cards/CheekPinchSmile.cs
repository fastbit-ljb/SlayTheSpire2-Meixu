using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

/// <summary>
/// Event Card #4: Cheek-Pinch Charm (笑颜魔法), obtained from CheekPinchTease.
/// 1-cost Event Skill: gain 11(15) Block, inscribe an Aether Rune.
/// If your Grimoire has 3 Runes, recite them into an Upgraded 0-Arcana Woven Spell;
/// otherwise gain 2(3) Arcana and draw 1(2) card(s).
/// </summary>
public sealed class CheekPinchSmile : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/cheek_pinch_smile.png",
    };

    public override bool GainsBlock => true;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromCard<WovenSpell>(upgrade: true)];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new BlockVar(11m, ValueProp.Move),
            ModCardVars.Int("Arcana", 2m),
            new CardsVar(1),
        };

    public CheekPinchSmile()
        : base(1, CardType.Skill, CardRarity.Event, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayCheekPinchSmile(base.Owner);
        await CreatureCmd.GainBlock(base.Owner.Creature, base.DynamicVars.Block, cardPlay);

        if (!MeixuGrimoire.IsFull(base.Owner))
            await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Aether, this, choiceContext);

        if (MeixuGrimoire.IsFull(base.Owner))
        {
            var woven = await MeixuGrimoire.TryCompileAsync(
                base.Owner, this, freeThisTurn: true, choiceContext: choiceContext);
            if (woven != null)
            {
                woven.SetFreeArcana();
                if (!woven.IsUpgraded)
                    CardCmd.Upgrade(woven);
            }
        }
        else
        {
            await MeixuArcana.Gain(base.Owner, base.DynamicVars["Arcana"].IntValue, this);
            await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner, fromHandDraw: false);
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Block.UpgradeValueBy(4m);
        base.DynamicVars["Arcana"].UpgradeValueBy(1m);
        base.DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
