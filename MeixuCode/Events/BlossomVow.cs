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
/// Meixu Event #1: Moment of Falling Petals (花瓣纷落的刹那).
/// Grants the Event card PetalVow (繁花之誓) for 6 HP, or heals 14 HP.
/// </summary>
public sealed class BlossomVow : ModEventTemplate
{
    public const string FallbackPortraitPath = "res://images/events/this_or_that.png";
    public static string ModPortraitPath => "res://Meixu/images/events/blossom_vow.png";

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
        new HpLossVar(6m),
        new HealVar(14m),
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        new EventOption(
            this,
            EmbraceVow,
            InitialOptionKey("EMBRACE_VOW"),
            HoverTipFactory.FromCardWithCardHoverTips<PetalVow>())
            .ThatDoesDamage(DynamicVars.HpLoss.BaseValue),
        new EventOption(
            this,
            SavourWarmth,
            InitialOptionKey("SAVOUR_WARMTH")),
    ];

    private async Task EmbraceVow()
    {
        var owner = Owner ?? throw new InvalidOperationException("BlossomVow has no owner");
        int hpBefore = owner.Creature.CurrentHp;
        await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            owner.Creature,
            DynamicVars.HpLoss.BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered,
            null,
            null);
        var card = owner.RunState.CreateCard<PetalVow>(owner);
        var result = await CardPileCmd.Add(card, PileType.Deck);
        CardCmd.PreviewCardPileAdd(result, 2f);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] Meixu BlossomVow EMBRACE_VOW: hp {hpBefore}->{owner.Creature.CurrentHp} added={result.success}");
        SetEventFinished(PageDescription("EMBRACED"));
    }

    private async Task SavourWarmth()
    {
        var owner = Owner ?? throw new InvalidOperationException("BlossomVow has no owner");
        int hpBefore = owner.Creature.CurrentHp;
        await CreatureCmd.Heal(owner.Creature, DynamicVars.Heal.BaseValue);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] Meixu BlossomVow SAVOUR_WARMTH: hp {hpBefore}->{owner.Creature.CurrentHp}");
        SetEventFinished(PageDescription("SAVOURED"));
    }
}
