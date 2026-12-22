using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class ArcanaWard : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/arcana_ward.png",
    };

    public override bool GainsBlock => true;

    private static decimal ResolveBlock(CardModel? card, CardPreviewMode previewMode)
    {
        bool upgraded = previewMode == CardPreviewMode.Upgrade || card?.IsUpgraded == true;
        decimal baseBlock = upgraded ? 10m : 7m;
        decimal perArcana = upgraded ? 3m : 2m;
        decimal currentArcana = card?.Owner.PlayerCombatState is not null ? MeixuArcana.Get(card.Owner) : 0m;
        return baseBlock + perArcana * currentArcana;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            ModCardVars.Int("PerArcana", 2m),
            ModCardVars.ComputedBlock(
                "Block",
                7m,
                (card, _) => ResolveBlock(card, CardPreviewMode.None),
                (card, mode, _, _) => ResolveBlock(card, mode),
                ValueProp.Move),
        };

    public ArcanaWard()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal rawBlock = base.DynamicVars.ComputeDynamicValue("Block");
        MeixuVfx.PlayArcanaWard(base.Owner);
        await CreatureCmd.GainBlock(base.Owner.Creature, rawBlock, ValueProp.Move, cardPlay);
    }

    protected override void OnUpgrade() => base.DynamicVars["PerArcana"].UpgradeValueBy(1m);
}
