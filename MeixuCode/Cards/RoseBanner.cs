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

public sealed class RoseBanner : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/rose_banner.png",
    };

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new PowerVar<VulnerablePower>(2m),
            new PowerVar<WeakPower>(2m),
            new PowerVar<PoisonPower>(4m),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<ArtifactPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<PoisonPower>(),
    ];

    public RoseBanner()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("RoseBanner requires active combat state.");
        MeixuVfx.PlayRoseBanner(base.Owner, combat.Enemies);
        var targets = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (targets.Count == 0)
            return;

        foreach (var enemy in targets)
        {
            if (enemy.GetPower<ArtifactPower>() is { Amount: > 0 } artifact)
                await PowerCmd.Decrement(artifact);
        }

        await PowerCmd.Apply<VulnerablePower>(
            choiceContext, targets, base.DynamicVars["VulnerablePower"].BaseValue, base.Owner.Creature, this);
        await PowerCmd.Apply<WeakPower>(
            choiceContext, targets, base.DynamicVars["WeakPower"].BaseValue, base.Owner.Creature, this);
        await PowerCmd.Apply<PoisonPower>(
            choiceContext, targets, base.DynamicVars["PoisonPower"].BaseValue, base.Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["VulnerablePower"].UpgradeValueBy(1m);
        base.DynamicVars["WeakPower"].UpgradeValueBy(1m);
        base.DynamicVars["PoisonPower"].UpgradeValueBy(2m);
    }
}
