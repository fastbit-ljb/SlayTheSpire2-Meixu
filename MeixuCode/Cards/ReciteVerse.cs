using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class ReciteVerse : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/recite_verse.png",
    };

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new BlockVar(5m, ValueProp.Move),
            new CardsVar(1),
        };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromCard<WovenSpell>()];

    public ReciteVerse()
        : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayBarrierWard(base.Owner, MeixuVfx.ShieldStyle.ReciteVerse);
        await CreatureCmd.GainBlock(base.Owner.Creature, base.DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner);

        if (MeixuGrimoire.IsFull(base.Owner))
        {
            var spell = await MeixuGrimoire.TryCompileAsync(base.Owner, this);
            MainFile.Logger.Info(
                $"[T2MOD-SELFTEST] ReciteVerse played: compiled={spell != null}");
        }
        else
        {
            bool inscribed = await MeixuGrimoire.TryInscribeAsync(base.Owner, MeixuRune.Gleam, this);
            MainFile.Logger.Info(
                $"[T2MOD-SELFTEST] ReciteVerse played: inscribedGleam={inscribed}");
        }
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
        base.DynamicVars.Block.UpgradeValueBy(3m);
    }
}
