using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class RoseJudgment : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/rose_judgment.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DamageVar(10m, ValueProp.Move),
            new PowerVar<VulnerablePower>(2m),
            ModCardVars.Int("Blades", 2m),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromCard<WovenSpell>(),
        HoverTipFactory.FromCard<RoseBlade>(),
    ];

    public RoseJudgment()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        MeixuVfx.PlayRoseJudgmentFinisher(base.Owner, cardPlay.Target);
        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);

        await PowerCmd.Apply<VulnerablePower>(
            choiceContext,
            cardPlay.Target,
            base.DynamicVars["VulnerablePower"].BaseValue,
            base.Owner.Creature,
            this);

        await RoseBlade.AddToHandAsync(base.Owner, base.DynamicVars["Blades"].IntValue, base.CombatState);
        WovenSpell? spell = null;
        if (MeixuGrimoire.IsFull(base.Owner))
            spell = await MeixuGrimoire.TryCompileAsync(base.Owner, this);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] RoseJudgment played: dmg={base.DynamicVars.Damage.BaseValue} vuln={base.DynamicVars["VulnerablePower"].BaseValue} compiled={spell != null}");
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(4m);
        base.DynamicVars["VulnerablePower"].UpgradeValueBy(1m);
        base.DynamicVars["Blades"].UpgradeValueBy(1m);
    }
}
