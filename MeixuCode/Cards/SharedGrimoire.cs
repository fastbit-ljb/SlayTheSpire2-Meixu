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
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class SharedGrimoire : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/shared_grimoire.png",
    };

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new CardsVar(2),
            new EnergyVar(1),
            ModCardVars.Int("Arcana", 2m),
        };

    public SharedGrimoire()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllAllies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("SharedGrimoire requires active combat state.");
        var alivePlayers = combat.Players.Where(p => p.Creature.IsAlive).ToList();
        MeixuVfx.PlaySharedGrimoire(base.Owner, alivePlayers.Select(p => p.Creature));

        foreach (var player in alivePlayers)
        {
            await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, player);
            await PlayerCmd.GainEnergy(base.DynamicVars.Energy.BaseValue, player);
        }

        await MeixuArcana.Gain(base.Owner, base.DynamicVars["Arcana"].IntValue, this);
    }

    protected override void OnUpgrade() => base.EnergyCost.UpgradeBy(-1);
}
