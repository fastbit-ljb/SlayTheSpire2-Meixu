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

public sealed class PrismRift : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/prism_rift.png",
    };

    public override bool GainsBlock => true;

    private static decimal ResolveDamage(CardModel? card, CardPreviewMode previewMode, Creature? _)
    {
        bool upgraded = previewMode == CardPreviewMode.Upgrade || card?.IsUpgraded == true;
        decimal baseDamage = upgraded ? 18m : 14m;
        decimal perArcana = upgraded ? 7m : 5m;
        int currentArcana = card?.Owner.PlayerCombatState is not null ? MeixuArcana.Get(card.Owner) : 0;
        return baseDamage + perArcana * currentArcana;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            ModCardVars.Int("BaseDamage", 14m),
            ModCardVars.Int("PerArcana", 5m),
            ModCardVars.ComputedDamage(
                "Damage",
                14m,
                (card, target) => ResolveDamage(card, CardPreviewMode.None, target),
                (card, mode, target, _) => ResolveDamage(card, mode, target),
                ValueProp.Move),
            new BlockVar(14m, ValueProp.Move),
            new CardsVar(1),
        };

    public PrismRift()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        int spent = await MeixuArcana.SpendAllAsync(base.Owner, this, this);
        decimal rawDamage = base.DynamicVars["BaseDamage"].BaseValue
            + base.DynamicVars["PerArcana"].BaseValue * spent;
        MeixuVfx.PlayPrismRiftFinisher(base.Owner, cardPlay.Target, spent);
        await DamageCmd.Attack(rawDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);

        if (spent >= 4)
            await CreatureCmd.GainBlock(base.Owner.Creature, base.DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["BaseDamage"].UpgradeValueBy(4m);
        base.DynamicVars["PerArcana"].UpgradeValueBy(2m);
        base.DynamicVars.Block.UpgradeValueBy(4m);
    }
}
