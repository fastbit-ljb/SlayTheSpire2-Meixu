using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class ChorusOfFamiliars : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/chorus_of_familiars.png",
    };

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new BlockVar(5m, ValueProp.Move) };

    public ChorusOfFamiliars()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.AllAllies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = base.CombatState
            ?? throw new InvalidOperationException("ChorusOfFamiliars requires active combat state.");
        int debuffed = combat.HittableEnemies.Count(
            e => e.IsAlive && e.Powers.Any(p => p.Type == PowerType.Debuff));
        var alivePlayers = combat.Players.Where(p => p.Creature.IsAlive).ToList();
        MeixuVfx.PlayChorusOfFamiliars(base.Owner, alivePlayers.Select(p => p.Creature), debuffed);

        if (debuffed <= 0)
            return;

        decimal blockAmount = base.DynamicVars.Block.BaseValue * debuffed;
        foreach (var player in alivePlayers)
        {
            await PlayerCmd.GainEnergy(debuffed, player);
            await CardPileCmd.Draw(choiceContext, debuffed, player);
            await CreatureCmd.GainBlock(player.Creature, blockAmount, ValueProp.Move, cardPlay);
        }
    }

    protected override void OnUpgrade() => base.DynamicVars.Block.UpgradeValueBy(3m);
}
