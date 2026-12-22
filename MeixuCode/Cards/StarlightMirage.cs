using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class StarlightMirage : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/starlight_mirage.png",
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust, CardKeyword.Retain];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new CardsVar(1) };

    public StarlightMirage()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayStarlightMirage(base.Owner);
        var prefs = new CardSelectorPrefs(base.SelectionScreenPrompt, 1);
        CardModel? selection = (await CardSelectCmd.FromHand(
            choiceContext, base.Owner, prefs, c => c != this, this)).FirstOrDefault();
        if (selection == null)
            return;

        int copies = base.DynamicVars.Cards.IntValue;
        for (int i = 0; i < copies; i++)
        {
            CardModel copy = selection.CreateClone();
            copy.SetToFreeThisTurn();
            copy.AddKeyword(CardKeyword.Exhaust);
            await CardPileCmd.AddGeneratedCardToCombat(
                copy, PileType.Hand, base.Owner, CardPilePosition.Bottom);
        }
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
        base.DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
