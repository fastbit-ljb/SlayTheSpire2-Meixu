using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class CrimsonFinale : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/crimson_finale.png",
    };

    private static decimal ResolveDamage(CardModel? card, CardPreviewMode previewMode, Creature? _)
    {
        bool upgraded = previewMode == CardPreviewMode.Upgrade || card?.IsUpgraded == true;
        decimal baseDamage = upgraded ? 24m : 18m;
        decimal bonus = upgraded ? 14m : 10m;
        bool willFill = card?.Owner.PlayerCombatState is not null && MeixuGrimoire.GetRunes(card.Owner).Count >= 2;
        return baseDamage + (willFill ? bonus : 0m);
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            ModCardVars.Int("BonusDamage", 10m),
            ModCardVars.ComputedDamage(
                "Damage",
                18m,
                (card, target) => ResolveDamage(card, CardPreviewMode.None, target),
                (card, mode, target, _) => ResolveDamage(card, mode, target),
                ValueProp.Move),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromCard<WovenSpell>()];

    public CrimsonFinale()
        : base(1, CardType.Attack, CardRarity.Ancient, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        decimal rawDamage = base.DynamicVars.ComputeDynamicValue("Damage", target: cardPlay.Target);
        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Rose, this, choiceContext);
        bool full = MeixuGrimoire.IsFull(base.Owner);
        MeixuVfx.PlayCrimsonFinaleFinisher(base.Owner, cardPlay.Target, full);

        await DamageCmd.Attack(rawDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);

        if (full)
            await MeixuGrimoire.TryCompileAsync(base.Owner, this, freeThisTurn: true, choiceContext: choiceContext);
    }

    protected override void OnUpgrade() => base.DynamicVars["BonusDamage"].UpgradeValueBy(4m);
}
