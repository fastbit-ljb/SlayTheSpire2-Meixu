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

public sealed class WitchCackle : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/witch_cackle.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new PowerVar<VulnerablePower>(2m),
            new PowerVar<WeakPower>(2m),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromCard<RoseNote>(),
    ];

    public WitchCackle()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("WitchCackle requires active combat state.");
        MeixuVfx.PlayWitchCackle(base.Owner, combat.Enemies);
        var targets = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (targets.Count > 0)
        {
            await PowerCmd.Apply<VulnerablePower>(
                choiceContext, targets, base.DynamicVars["VulnerablePower"].BaseValue, base.Owner.Creature, this);
            await PowerCmd.Apply<WeakPower>(
                choiceContext, targets, base.DynamicVars["WeakPower"].BaseValue, base.Owner.Creature, this);
        }

        var note = combat.CreateCard<RoseNote>(base.Owner);
        await CardPileCmd.AddGeneratedCardToCombat(
            note, PileType.Hand, base.Owner, CardPilePosition.Bottom);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["VulnerablePower"].UpgradeValueBy(1m);
        base.DynamicVars["WeakPower"].UpgradeValueBy(1m);
    }
}
