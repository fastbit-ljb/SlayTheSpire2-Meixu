using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class PentagramSeal : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/pentagram_seal.png",
    };

    private static readonly MeixuRune[] FillOrder =
    [
        MeixuRune.Rose,
        MeixuRune.Gleam,
        MeixuRune.Aether,
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new DynamicVar("Arcana", 2m) };

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromCard<WovenSpell>()];

    public PentagramSeal()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayPentagramSealFinisher(base.Owner);
        int arcanaGain = base.DynamicVars["Arcana"].IntValue;
        await MeixuArcana.Gain(base.Owner, arcanaGain, this);

        int index = 0;
        while (!MeixuGrimoire.IsFull(base.Owner) && index < FillOrder.Length)
        {
            await MeixuGrimoire.TryInscribeAsync(base.Owner, FillOrder[index], this);
            index++;
        }

        var spell = await MeixuGrimoire.TryCompileAsync(base.Owner, this);
        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] PentagramSeal played: +{arcanaGain} Arcana, compiled={spell != null}");
    }

    protected override void OnUpgrade() => base.DynamicVars["Arcana"].UpgradeValueBy(1m);
}
