using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Meixu.Cards;
using Meixu.Character;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Events;

/// <summary>
/// Meixu Event #3: Bunny Ears Behind You (背后的兔耳朵).
/// Grants the Event Attack card BunnyEarMischief (兔耳恶作剧) for 5 HP, or gains 60 Gold.
/// </summary>
public sealed class BunnyEarPrank : ModEventTemplate
{
    public const string FallbackPortraitPath = "res://images/events/this_or_that.png";
    public static string ModPortraitPath => "res://Meixu/images/events/bunny_ear_prank.png";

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
        new HpLossVar(5m),
        new GoldVar(60),
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        new EventOption(
            this,
            SnapBack,
            InitialOptionKey("SNAP_BACK"),
            HoverTipFactory.FromCardWithCardHoverTips<BunnyEarMischief>())
            .ThatDoesDamage(DynamicVars.HpLoss.BaseValue),
        new EventOption(
            this,
            LaughItOff,
            InitialOptionKey("LAUGH_IT_OFF")),
    ];

    private async Task SnapBack()
    {
        var owner = Owner ?? throw new InvalidOperationException("BunnyEarPrank has no owner");
        int hpBefore = owner.Creature.CurrentHp;
        await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            owner.Creature,
            DynamicVars.HpLoss.BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered,
            null,
            null);
        var card = owner.RunState.CreateCard<BunnyEarMischief>(owner);
        var result = await CardPileCmd.Add(card, PileType.Deck);
        CardCmd.PreviewCardPileAdd(result, 2f);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] Meixu BunnyEarPrank SNAP_BACK: hp {hpBefore}->{owner.Creature.CurrentHp} added={result.success}");
        SetEventFinished(PageDescription("SNAPPED"));
    }

    private async Task LaughItOff()
    {
        var owner = Owner ?? throw new InvalidOperationException("BunnyEarPrank has no owner");
        int goldBefore = owner.Gold;
        await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, owner);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] Meixu BunnyEarPrank LAUGH_IT_OFF: gold {goldBefore}->{owner.Gold}");
        SetEventFinished(PageDescription("LAUGHED"));
    }
}
