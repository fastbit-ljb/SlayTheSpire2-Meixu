using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class BroomstickComet : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/broomstick_comet.png",
    };

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DamageVar(14m, ValueProp.Move),
            new CardsVar(2),
            new BlockVar(10m, ValueProp.Move),
        };

    public BroomstickComet()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    private int CountCardsPlayedThisTurn()
    {
        if (base.CombatState is not { } combat)
            return 0;

        return CombatManager.Instance.History.CardPlaysFinished
            .Count(e => e.HappenedThisTurn(combat) && e.CardPlay.Player == base.Owner);
    }

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        if (card == this && base.CombatState != null && CountCardsPlayedThisTurn() >= 3)
        {
            modifiedCost = 0m;
            return true;
        }

        modifiedCost = originalCost;
        return false;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("BroomstickComet requires active combat state.");
        bool boosted = CountCardsPlayedThisTurn() >= 3;
        MeixuVfx.PlayBroomstickComet(base.Owner, combat.Enemies, boosted);
        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(combat)
            .WithHitFx("vfx/vfx_flying_slash")
            .Execute(choiceContext);

        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner);
        if (boosted)
            await CreatureCmd.GainBlock(base.Owner.Creature, base.DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(4m);
        base.DynamicVars.Cards.UpgradeValueBy(1m);
        base.DynamicVars.Block.UpgradeValueBy(4m);
    }
}
