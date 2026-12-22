using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class GrimoireBookmark : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/grimoire_bookmark.png",
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new CardsVar(1) };

    public GrimoireBookmark()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayGrimoireBookmark(base.Owner);
        await CardPileCmd.Draw(choiceContext, base.DynamicVars.Cards.BaseValue, base.Owner);
        var runes = MeixuGrimoire.GetRunes(base.Owner);
        MeixuRune toInscribe = runes.Count > 0 ? runes[^1] : MeixuRune.Rose;
        await MeixuGrimoire.TryInscribeAsync(base.Owner, toInscribe, this, choiceContext);
    }

    protected override void OnUpgrade() => base.DynamicVars.Cards.UpgradeValueBy(1m);
}
