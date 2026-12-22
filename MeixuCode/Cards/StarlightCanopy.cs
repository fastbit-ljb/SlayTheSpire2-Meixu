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
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class StarlightCanopy : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/starlight_canopy.png",
    };

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new BlockVar(11m, ValueProp.Move),
            new PowerVar<BlurPower>(1m),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<BlurPower>()];

    public StarlightCanopy()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllAllies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("StarlightCanopy requires active combat state.");
        var allies = combat.Players.Select(p => p.Creature).Where(c => c.IsAlive).ToList();
        bool grantsBlur = MeixuArcana.Get(base.Owner) >= 2;
        MeixuVfx.PlayStarlightCanopy(base.Owner, allies, grantsBlur);

        foreach (var ally in allies)
        {
            await CreatureCmd.GainBlock(ally, base.DynamicVars.Block, cardPlay);
            if (grantsBlur)
            {
                await PowerCmd.Apply<BlurPower>(
                    choiceContext, ally, base.DynamicVars["BlurPower"].BaseValue, base.Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade() => base.DynamicVars.Block.UpgradeValueBy(4m);
}
