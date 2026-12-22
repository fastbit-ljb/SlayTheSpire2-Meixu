using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class RoseExecution : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/rose_execution.png",
    };

    private static int CountDebuffStacks(Creature? target)
    {
        if (target == null)
            return 0;
        return target.GetPowerAmount<VulnerablePower>()
            + target.GetPowerAmount<WeakPower>()
            + target.GetPowerAmount<PoisonPower>();
    }

    private static decimal ResolveDamage(CardModel? card, CardPreviewMode previewMode, Creature? target)
    {
        bool upgraded = previewMode == CardPreviewMode.Upgrade || card?.IsUpgraded == true;
        decimal baseDamage = upgraded ? 24m : 18m;
        decimal perStack = upgraded ? 5m : 3m;
        return baseDamage + perStack * CountDebuffStacks(target);
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            ModCardVars.Int("PerStack", 3m),
            ModCardVars.ComputedDamage(
                "Damage",
                18m,
                (card, target) => ResolveDamage(card, CardPreviewMode.None, target),
                (card, mode, target, _) => ResolveDamage(card, mode, target),
                ValueProp.Move),
            new CardsVar(1),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<PoisonPower>(),
    ];

    public RoseExecution()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        decimal rawDamage = base.DynamicVars.ComputeDynamicValue("Damage", target: cardPlay.Target);
        int stacks = CountDebuffStacks(cardPlay.Target);
        MeixuVfx.PlayRoseExecutionFinisher(base.Owner, cardPlay.Target, stacks);
        await DamageCmd.Attack(rawDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);
        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner);
    }

    protected override void OnUpgrade() => base.DynamicVars["PerStack"].UpgradeValueBy(2m);
}
