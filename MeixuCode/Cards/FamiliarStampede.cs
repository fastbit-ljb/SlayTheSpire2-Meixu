using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Combat;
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

public sealed class FamiliarStampede : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/familiar_stampede.png",
    };

    private static int CountZeroCostPlayedThisTurn(CardModel? card)
    {
        if (card?.CombatState is not { } combat)
            return 0;

        return CombatManager.Instance.History.CardPlaysFinished
            .Count(e => e.HappenedThisTurn(combat)
                && e.CardPlay.Player == card.Owner
                && e.CardPlay.Resources.EnergyValue == 0);
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DamageVar(8m, ValueProp.Move),
            ModCardVars.Computed(
                "TotalHits",
                3m,
                (card, _) => 3 + CountZeroCostPlayedThisTurn(card),
                (card, _, _, _) => 3 + CountZeroCostPlayedThisTurn(card)),
        };

    public FamiliarStampede()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.RandomEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("FamiliarStampede requires active combat state.");
        int hits = 3 + CountZeroCostPlayedThisTurn(this);
        MeixuVfx.PlayFamiliarStampede(base.Owner, combat.HittableEnemies);
        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .TargetingRandomOpponents(combat)
            .WithHitFx("vfx/vfx_scratch")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => base.DynamicVars.Damage.UpgradeValueBy(3m);
}
