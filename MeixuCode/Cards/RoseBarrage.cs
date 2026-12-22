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
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class RoseBarrage : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/rose_barrage.png",
    };

    private static decimal ResolveDamage(CardModel? card, CardPreviewMode previewMode, Creature? _)
    {
        bool upgraded = previewMode == CardPreviewMode.Upgrade || card?.IsUpgraded == true;
        decimal perArcana = upgraded ? 14m : 10m;
        int currentArcana = card?.Owner.PlayerCombatState is not null ? MeixuArcana.Get(card.Owner) : 0;
        return perArcana * (1 + currentArcana);
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            ModCardVars.Int("PerArcana", 10m),
            ModCardVars.ComputedDamage(
                "Damage",
                10m,
                (card, target) => ResolveDamage(card, CardPreviewMode.None, target),
                (card, mode, target, _) => ResolveDamage(card, mode, target),
                ValueProp.Move),
        };

    public RoseBarrage()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        int spent = await MeixuArcana.SpendAllAsync(base.Owner, this, this);
        decimal rawDamage = base.DynamicVars["PerArcana"].BaseValue * (1 + spent);
        MeixuVfx.PlayRoseBarrage(base.Owner, cardPlay.Target, spent);
        await DamageCmd.Attack(rawDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);
        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Rose, this, choiceContext);
    }

    protected override void OnUpgrade() => base.DynamicVars["PerArcana"].UpgradeValueBy(4m);
}
