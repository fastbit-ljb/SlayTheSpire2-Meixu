using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class CrimsonPact : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/crimson_pact.png",
    };

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new PowerVar<VigorPower>(6m),
            new PowerVar<ThornsPower>(4m),
            new PowerVar<BufferPower>(1m),
            ModCardVars.Int("Arcana", 3m),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<ThornsPower>(),
        HoverTipFactory.FromPower<BufferPower>(),
    ];

    public CrimsonPact()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.AllAllies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("CrimsonPact requires active combat state.");
        var allies = combat.Players.Select(p => p.Creature).Where(c => c.IsAlive).ToList();
        MeixuVfx.PlayCrimsonPactFinisher(base.Owner, allies);

        foreach (var ally in allies)
        {
            await PowerCmd.Apply<VigorPower>(
                choiceContext, ally, base.DynamicVars["VigorPower"].BaseValue, base.Owner.Creature, this);
            await PowerCmd.Apply<ThornsPower>(
                choiceContext, ally, base.DynamicVars["ThornsPower"].BaseValue, base.Owner.Creature, this);
            await PowerCmd.Apply<BufferPower>(
                choiceContext, ally, base.DynamicVars["BufferPower"].BaseValue, base.Owner.Creature, this);
        }

        await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Rose, this, choiceContext);
        await MeixuArcana.Gain(base.Owner, base.DynamicVars["Arcana"].IntValue, this);
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
        base.DynamicVars["VigorPower"].UpgradeValueBy(3m);
        base.DynamicVars["ThornsPower"].UpgradeValueBy(2m);
    }
}
