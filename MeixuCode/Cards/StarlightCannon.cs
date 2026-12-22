using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Combat.SecondaryResources;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class StarlightCannon : ModCardTemplate
{
    public const string ArcanaUseId = "meixu.starlight_cannon.arcana";
    public const int ArcanaMinCost = 1;

    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/starlight_cannon.png",
    };

    private static decimal ResolveDamage(CardModel? card, CardPreviewMode previewMode, Creature? _)
    {
        bool upgraded = previewMode == CardPreviewMode.Upgrade || card?.IsUpgraded == true;
        decimal perArcana = upgraded ? 12m : 9m;
        int currentArcana = card?.Owner.PlayerCombatState is not null ? MeixuArcana.Get(card.Owner) : 0;
        return perArcana * Math.Max(1, currentArcana);
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            ModCardVars.Int("PerArcana", 9m),
            ModCardVars.ComputedDamage(
                "Damage",
                9m,
                (card, target) => ResolveDamage(card, CardPreviewMode.None, target),
                (card, mode, target, _) => ResolveDamage(card, mode, target),
                ValueProp.Move),
        };

    public StarlightCannon()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
        EnsureArcanaCost();
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        EnsureArcanaCost();
    }

    private void EnsureArcanaCost()
    {
        this.SecondaryResourceUses().Require(ArcanaUseId, MeixuArcana.Id, ArcanaMinCost);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        // SecondaryResourceUses already committed 1 Arcana; spend all remaining Arcana for bonus multiplier.
        int extra = await MeixuArcana.SpendAllAsync(base.Owner, this, this);
        decimal rawDamage = base.DynamicVars["PerArcana"].BaseValue * (1 + extra);
        MeixuVfx.PlayStarlightCannonFinisher(base.Owner, cardPlay.Target);
        await DamageCmd.Attack(rawDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => base.DynamicVars["PerArcana"].UpgradeValueBy(3m);
}
