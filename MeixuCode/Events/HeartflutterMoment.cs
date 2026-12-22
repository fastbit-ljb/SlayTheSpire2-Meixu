using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Meixu.Cards;
using Meixu.Character;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Events;

/// <summary>
/// Meixu Event #2: Heartbeat Under the Brim (帽檐下的心跳).
/// Grants the Event Power card HeartflutterEmbrace (心动拥怀) for 50 Gold, or increases Max HP by 6.
/// </summary>
public sealed class HeartflutterMoment : ModEventTemplate
{
    public const string FallbackPortraitPath = "res://images/events/this_or_that.png";
    public static string ModPortraitPath => "res://Meixu/images/events/heartflutter_moment.png";

    private string DefaultInitialPortraitPath =>
        $"res://images/events/{Id.Entry.ToLowerInvariant()}.png";

    public override EventAssetProfile AssetProfile => new(
        InitialPortraitPath: ResourceLoader.Exists(ModPortraitPath)
            ? ModPortraitPath
            : FallbackPortraitPath);

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Where(path => path != DefaultInitialPortraitPath);

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(p => p.Character is MeixuCharacter);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar(50),
        new MaxHpVar(6m),
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool canAfford = Owner is null || Owner.Gold >= DynamicVars.Gold.IntValue;
        return
        [
            new EventOption(
                this,
                canAfford ? AcceptEmbrace : null,
                InitialOptionKey("ACCEPT_EMBRACE"),
                HoverTipFactory.FromCardWithCardHoverTips<HeartflutterEmbrace>()),
            new EventOption(
                this,
                SteadyHeart,
                InitialOptionKey("STEADY_HEART")),
        ];
    }

    private async Task AcceptEmbrace()
    {
        var owner = Owner ?? throw new InvalidOperationException("HeartflutterMoment has no owner");
        if (owner.Gold < DynamicVars.Gold.IntValue)
            return;

        int goldBefore = owner.Gold;
        await PlayerCmd.LoseGold(DynamicVars.Gold.BaseValue, owner);
        var card = owner.RunState.CreateCard<HeartflutterEmbrace>(owner);
        var result = await CardPileCmd.Add(card, PileType.Deck);
        CardCmd.PreviewCardPileAdd(result, 2f);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] Meixu HeartflutterMoment ACCEPT_EMBRACE: gold {goldBefore}->{owner.Gold} added={result.success}");
        SetEventFinished(PageDescription("EMBRACED"));
    }

    private async Task SteadyHeart()
    {
        var owner = Owner ?? throw new InvalidOperationException("HeartflutterMoment has no owner");
        int maxBefore = owner.Creature.MaxHp;
        await CreatureCmd.GainMaxHp(owner.Creature, DynamicVars.MaxHp.BaseValue);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] Meixu HeartflutterMoment STEADY_HEART: maxHp {maxBefore}->{owner.Creature.MaxHp}");
        SetEventFinished(PageDescription("STEADIED"));
    }
}
