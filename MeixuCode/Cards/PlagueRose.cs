using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class PlagueRose : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/plague_rose.png",
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new PowerVar<PoisonPower>(6m),
            new CardsVar(1),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<PoisonPower>()];

    public PlagueRose()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("PlagueRose requires active combat state.");
        MeixuVfx.PlayPlagueRoseFinisher(base.Owner, combat.Enemies);
        var targets = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (targets.Count > 0)
        {
            await PowerCmd.Apply<PoisonPower>(
                choiceContext,
                targets,
                base.DynamicVars["PoisonPower"].BaseValue,
                base.Owner.Creature,
                this);

            foreach (var enemy in targets)
            {
                if (enemy.IsAlive && enemy.GetPower<PoisonPower>() is { Amount: > 0 } poison)
                {
                    await poison.Trigger();
                }
            }
        }
        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner);
    }

    protected override void OnUpgrade() => base.DynamicVars["PoisonPower"].UpgradeValueBy(3m);
}
