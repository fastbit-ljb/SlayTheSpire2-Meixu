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

public sealed class AlchemistFlask : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/alchemist_flask.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new PowerVar<PoisonPower>(6m),
            ModCardVars.Int("Arcana", 2m),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<PoisonPower>()];

    public AlchemistFlask()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("AlchemistFlask requires active combat state.");
        MeixuVfx.PlayAlchemistFlask(base.Owner, combat.Enemies);
        var targets = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (targets.Count > 0)
        {
            await PowerCmd.Apply<PoisonPower>(
                choiceContext, targets, base.DynamicVars["PoisonPower"].BaseValue, base.Owner.Creature, this);
        }
        await MeixuArcana.Gain(base.Owner, base.DynamicVars["Arcana"].IntValue, this);
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars["PoisonPower"].UpgradeValueBy(3m);
        base.DynamicVars["Arcana"].UpgradeValueBy(1m);
    }
}
