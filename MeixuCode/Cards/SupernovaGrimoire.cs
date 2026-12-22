using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Combat.SecondaryResources;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class SupernovaGrimoire : ModCardTemplate
{
    public const string ArcanaUseId = "meixu.supernova_grimoire.arcana";
    public const int ArcanaCost = 3;

    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/supernova_grimoire.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DamageVar(26m, ValueProp.Move),
            new CardsVar(1),
        };

    public SupernovaGrimoire()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
        EnsureArcanaCost();
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        EnsureArcanaCost();
    }

    private void EnsureArcanaCost()
    {
        this.SecondaryResourceUses().Require(ArcanaUseId, MeixuArcana.Id, ArcanaCost);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        var combat = base.CombatState
            ?? throw new InvalidOperationException("SupernovaGrimoire requires active combat state.");
        bool rainbow = MeixuGrimoire.GetDistinctRuneCount(base.Owner) >= 3;
        var splashTargets = rainbow
            ? combat.HittableEnemies.Where(e => e.IsAlive && e != cardPlay.Target).ToList()
            : [];
        MeixuVfx.PlaySupernovaGrimoireFinisher(base.Owner, cardPlay.Target, splashTargets);

        decimal primaryDamage = base.DynamicVars.Damage.BaseValue;
        await DamageCmd.Attack(primaryDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_starry_impact")
            .Execute(choiceContext);

        if (rainbow)
        {
            decimal splashDamage = Math.Floor(primaryDamage / 2m);
            foreach (var splash in splashTargets.Where(e => e.IsAlive))
            {
                await DamageCmd.Attack(splashDamage)
                    .FromCard(this, cardPlay)
                    .Targeting(splash)
                    .WithHitFx("vfx/vfx_starry_impact")
                    .Execute(choiceContext);
            }
            await PlayerCmd.GainEnergy(1m, base.Owner);
            await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner);
        }
    }

    protected override void OnUpgrade() => base.DynamicVars.Damage.UpgradeValueBy(10m);
}
