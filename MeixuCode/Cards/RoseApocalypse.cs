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

public sealed class RoseApocalypse : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/rose_apocalypse.png",
    };

    private static decimal ResolveDamage(CardModel? card, CardPreviewMode previewMode, Creature? _)
    {
        bool upgraded = previewMode == CardPreviewMode.Upgrade || card?.IsUpgraded == true;
        decimal baseDamage = upgraded ? 32m : 24m;
        decimal perCompile = upgraded ? 9m : 6m;
        int compileCount = card?.Owner.PlayerCombatState is not null ? MeixuGrimoire.GetCompileCount(card.Owner) : 0;
        return baseDamage + perCompile * compileCount;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            ModCardVars.Int("PerCompile", 6m),
            ModCardVars.ComputedDamage(
                "Damage",
                24m,
                (card, target) => ResolveDamage(card, CardPreviewMode.None, target),
                (card, mode, target, _) => ResolveDamage(card, mode, target),
                ValueProp.Move),
            new CardsVar(2),
        };

    public RoseApocalypse()
        : base(2, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("RoseApocalypse requires active combat state.");
        decimal rawDamage = base.DynamicVars.ComputeDynamicValue("Damage");
        int compileCount = MeixuGrimoire.GetCompileCount(base.Owner);
        MeixuVfx.PlayRoseApocalypseFinisher(base.Owner, combat.Enemies, compileCount);
        await DamageCmd.Attack(rawDamage)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(combat)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);
        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner);
    }

    protected override void OnUpgrade() => base.DynamicVars["PerCompile"].UpgradeValueBy(3m);
}
