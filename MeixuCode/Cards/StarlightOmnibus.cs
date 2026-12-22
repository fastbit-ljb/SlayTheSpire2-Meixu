using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class StarlightOmnibus : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/starlight_omnibus.png",
    };

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new CardsVar(1),
            ModCardVars.Int("Arcana", 2m),
        };

    public StarlightOmnibus()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    private async Task RetrieveFromPileAsync(PileType pileType, int count)
    {
        var pile = pileType.GetPile(base.Owner);
        var preferred = pile.Cards
            .Where(c => c != this && (c.EnergyCost.GetResolved() == 0 || c.Type == CardType.Skill))
            .ToList();
        var fallback = pile.Cards.Where(c => c != this && !preferred.Contains(c)).ToList();

        for (int i = 0; i < count; i++)
        {
            List<CardModel> pool = preferred.Count > 0 ? preferred : fallback;
            if (pool.Count == 0)
                break;

            int idx = base.Owner.RunState.Rng.CombatCardSelection.NextInt(pool.Count);
            CardModel picked = pool[idx];
            pool.RemoveAt(idx);
            await CardPileCmd.Add(picked, PileType.Hand);
            picked.SetToFreeThisTurn();
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayStarlightOmnibus(base.Owner);
        int count = base.DynamicVars.Cards.IntValue;
        await RetrieveFromPileAsync(PileType.Draw, count);
        await RetrieveFromPileAsync(PileType.Discard, count);
        await MeixuArcana.Gain(base.Owner, base.DynamicVars["Arcana"].IntValue, this);
    }

    protected override void OnUpgrade() => base.DynamicVars.Cards.UpgradeValueBy(1m);
}
