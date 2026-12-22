using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

/// <summary>
/// Event Card #3: Bunny-Ear Mischief (兔耳恶作剧), obtained from BunnyEarPrank.
/// 1-cost Event Attack: deal 7(10) damage twice, apply 2(3) Weak and 2(3) Vulnerable,
/// and add 1 Rose Blade and 1 Rose Note into your Hand.
/// </summary>
public sealed class BunnyEarMischief : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/bunny_ear_mischief.png",
    };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromCard<RoseBlade>(),
        HoverTipFactory.FromCard<RoseNote>(),
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DamageVar(7m, ValueProp.Move),
            new PowerVar<WeakPower>(2m),
            new PowerVar<VulnerablePower>(2m),
        };

    public BunnyEarMischief()
        : base(1, CardType.Attack, CardRarity.Event, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        MeixuVfx.PlayBunnyEarMischief(base.Owner, cardPlay.Target);
        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .WithHitCount(2)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
        await PowerCmd.Apply<WeakPower>(
            choiceContext, cardPlay.Target, base.DynamicVars.Weak.BaseValue, base.Owner.Creature, this);
        await PowerCmd.Apply<VulnerablePower>(
            choiceContext, cardPlay.Target, base.DynamicVars.Vulnerable.BaseValue, base.Owner.Creature, this);

        if (base.CombatState is { } combat)
        {
            await RoseBlade.AddToHandAsync(base.Owner, 1, combat);
            var note = combat.CreateCard<RoseNote>(base.Owner);
            await CardPileCmd.AddGeneratedCardToCombat(
                note, PileType.Hand, base.Owner, CardPilePosition.Bottom);
        }
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(3m);
        base.DynamicVars.Weak.UpgradeValueBy(1m);
        base.DynamicVars.Vulnerable.UpgradeValueBy(1m);
    }
}
