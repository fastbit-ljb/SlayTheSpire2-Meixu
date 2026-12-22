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
/// Meixu Event #4: Spell of a Lifted Smile (嘴角上扬的魔法).
/// Grants the Event Skill card CheekPinchSmile (笑颜魔法) for 40 Gold, or heals 10 HP & +4 Max HP.
/// </summary>
public sealed class CheekPinchTease : ModEventTemplate
{
    public const string FallbackPortraitPath = "res://images/events/this_or_that.png";
    public static string ModPortraitPath => "res://Meixu/images/events/cheek_pinch_tease.png";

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
        new GoldVar(40),
        new HealVar(10m),
        new MaxHpVar(4m),
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool canAfford = Owner is null || Owner.Gold >= DynamicVars.Gold.IntValue;
        return
        [
            new EventOption(
                this,
                canAfford ? PokeCheeks : null,
                InitialOptionKey("POKE_CHEEKS"),
                HoverTipFactory.FromCardWithCardHoverTips<CheekPinchSmile>()),
            new EventOption(
                this,
                ShareASmile,
                InitialOptionKey("SHARE_A_SMILE")),
        ];
    }

    private async Task PokeCheeks()
    {
        var owner = Owner ?? throw new InvalidOperationException("CheekPinchTease has no owner");
        if (owner.Gold < DynamicVars.Gold.IntValue)
            return;

        int goldBefore = owner.Gold;
        await PlayerCmd.LoseGold(DynamicVars.Gold.BaseValue, owner);
        var card = owner.RunState.CreateCard<CheekPinchSmile>(owner);
        var result = await CardPileCmd.Add(card, PileType.Deck);
        CardCmd.PreviewCardPileAdd(result, 2f);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] Meixu CheekPinchTease POKE_CHEEKS: gold {goldBefore}->{owner.Gold} added={result.success}");
        SetEventFinished(PageDescription("POKED"));
    }

    private async Task ShareASmile()
    {
        var owner = Owner ?? throw new InvalidOperationException("CheekPinchTease has no owner");
        int hpBefore = owner.Creature.CurrentHp;
        int maxBefore = owner.Creature.MaxHp;
        await CreatureCmd.GainMaxHp(owner.Creature, DynamicVars.MaxHp.BaseValue);
        await CreatureCmd.Heal(owner.Creature, DynamicVars.Heal.BaseValue);

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] Meixu CheekPinchTease SHARE_A_SMILE: hp {hpBefore}->{owner.Creature.CurrentHp} maxHp {maxBefore}->{owner.Creature.MaxHp}");
        SetEventFinished(PageDescription("SMILED"));
    }
}
