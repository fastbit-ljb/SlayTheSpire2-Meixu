using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Cards;
using Meixu.Hextech;
using Meixu.Powers;
using Meixu.Relics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Utils;

namespace Meixu.Mechanics;

public enum MeixuRune
{
    Rose,
    Gleam,
    Aether,
}

internal sealed class MeixuGrimoireState
{
    public List<MeixuRune> Runes { get; } = [];
    public int CompileCount { get; set; }
}

internal static class MeixuGrimoire
{
    public const int Capacity = 3;
    public const int ArcanaPerInscription = 1;
    public const int AlternatingBonusDamage = 6;
    public const int AlternatingBonusBlock = 6;

    private static readonly AttachedState<PlayerCombatState, MeixuGrimoireState> States =
        new(() => new MeixuGrimoireState());

    public static MeixuGrimoireState GetState(Player player) =>
        States.GetOrCreate(player.PlayerCombatState ??
            throw new InvalidOperationException("Grimoire buffer requires active combat state."));

    public static IReadOnlyList<MeixuRune> GetRunes(Player player) =>
        player.PlayerCombatState is null ? Array.Empty<MeixuRune>() : GetState(player).Runes;

    public static bool IsFull(Player player) =>
        GetRunes(player).Count >= Capacity;

    public static int GetCompileCount(Player player) =>
        player.PlayerCombatState is null ? 0 : GetState(player).CompileCount;

    public static int GetDistinctRuneCount(Player player) =>
        player.PlayerCombatState is null ? 0 : GetState(player).Runes.Distinct().Count();

    public static void Clear(Player player)
    {
        if (player.PlayerCombatState is null)
            return;
        GetState(player).Runes.Clear();
        MeixuArcana.Refresh(player);
        MeixuGrimoireHalo.Refresh(player);
        MeixuGrimoireBadge.Refresh(player);
    }

    public static async Task<bool> TryInscribeAsync(
        Player player, MeixuRune rune, AbstractModel? source = null, PlayerChoiceContext? choiceContext = null)
    {
        var state = GetState(player);
        if (state.Runes.Count >= Capacity)
            return false;

        state.Runes.Add(rune);
        MeixuVfx.PlayRuneInscribe(player, rune);
        await MeixuArcana.Gain(player, ArcanaPerInscription, source);
        MeixuArcana.Refresh(player);
        MeixuGrimoireBadge.Refresh(player);

        if (rune == MeixuRune.Rose
            && player.Creature.GetPower<BloomingVenomPower>() is { Amount: > 0 } bloom)
        {
            await bloom.TriggerOnRoseInscribedAsync(choiceContext);
        }

        if (rune == MeixuRune.Rose)
        {
            foreach (var seal in player.Relics.OfType<RoseWaxSeal>().ToList())
                await seal.TriggerOnRoseInscribedAsync(choiceContext);
        }

        if (rune == MeixuRune.Aether
            && player.Creature.GetPower<StormConduitPower>() is { Amount: > 0 } storm)
        {
            await storm.TriggerArcAsync(choiceContext);
        }

        return true;
    }

    public static bool IsAlternatingRhythm(IReadOnlyList<MeixuRune> runes) =>
        runes.Count == Capacity && runes[0] != runes[1] && runes[1] != runes[2];

    public static (int Damage, int Block) ComputeSpellStats(IReadOnlyList<MeixuRune> runes)
    {
        int damage = 0;
        int block = 0;

        for (int i = 0; i < runes.Count; i++)
        {
            int multiplier = i == Capacity - 1 ? 2 : 1;
            switch (runes[i])
            {
                case MeixuRune.Rose:
                    damage += 8 * multiplier;
                    break;
                case MeixuRune.Gleam:
                    block += 6 * multiplier;
                    break;
                case MeixuRune.Aether:
                    damage += 5 * multiplier;
                    block += 5 * multiplier;
                    break;
            }
        }

        if (IsAlternatingRhythm(runes))
        {
            damage += AlternatingBonusDamage;
            block += AlternatingBonusBlock;
        }

        return (damage, block);
    }

    public static async Task<WovenSpell?> TryCompileAsync(
        Player player,
        AbstractModel? source = null,
        bool freeThisTurn = false,
        PlayerChoiceContext? choiceContext = null,
        bool allowEcho = true)
    {
        var state = GetState(player);
        if (state.Runes.Count != Capacity)
            return null;

        var combat = player.Creature.CombatState
            ?? throw new InvalidOperationException("Grimoire compile requires active combat state.");

        MeixuRune[] snapshot = state.Runes.ToArray();
        MeixuVfx.PlayGrimoireCompileCollapse(player, snapshot);
        state.Runes.Clear();
        state.CompileCount++;
        MeixuArcana.Refresh(player);
        MeixuGrimoireHalo.Refresh(player);
        MeixuGrimoireBadge.Refresh(player);

        bool doubleStats = player.Creature.GetPower<AstralGrimoirePower>() is { Amount: > 0 };
        bool alternating = IsAlternatingRhythm(snapshot);
        var output = combat.CreateCard<WovenSpell>(player);
        output.Configure(snapshot, doubleStats);
        if (freeThisTurn)
        {
            output.SetToFreeThisTurn();
            output.SetFreeArcana();
        }
        if (alternating)
        {
            foreach (var sonata in player.Relics.OfType<MeixuHexAlternatingSonata>().ToList())
                sonata.ApplyFreeArcana(output);
        }
        await CardPileCmd.AddGeneratedCardToCombat(
            output, PileType.Hand, player, CardPilePosition.Bottom);

        if (player.Creature.GetPower<GrimoireResonancePower>() is { Amount: > 0 } resonance)
        {
            await resonance.TriggerResonanceAsync();
        }

        if (player.Creature.GetPower<MoonlitCadencePower>() is { Amount: > 0 } cadence)
        {
            await cadence.TriggerOnCompileAsync(choiceContext);
        }

        foreach (var quill in player.Relics.OfType<SilverQuill>().ToList())
            await quill.TriggerOnCompileAsync(choiceContext);

        if (alternating)
        {
            foreach (var diadem in player.Relics.OfType<CrimsonDiadem>().ToList())
                await diadem.TriggerOnAlternatingRhythmAsync(choiceContext);

            foreach (var sonata in player.Relics.OfType<MeixuHexAlternatingSonata>().ToList())
                await sonata.TriggerAfterAlternatingCompileAsync(choiceContext);
        }

        foreach (var sovereign in player.Relics.OfType<MeixuHexSovereignGrimoire>().ToList())
            await sovereign.TriggerOnCompileAsync(output, snapshot, choiceContext);

        if (allowEcho && player.Creature.GetPower<GrandGrimoirePower>() is { Amount: > 0 } grand)
        {
            await grand.TryDuplicateWovenAsync(output);
        }

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] MeixuGrimoire compiled: runes={string.Join("-", snapshot)} dmg={output.ConfiguredDamage} blk={output.ConfiguredBlock} free={freeThisTurn}");
        return output;
    }

    public static bool TryInvert(Player player)
    {
        var state = GetState(player);
        if (state.Runes.Count == 0)
            return false;

        state.Runes.Reverse();
        MeixuArcana.Refresh(player);
        MeixuGrimoireHalo.TriggerInvertVisual(player);
        MeixuGrimoireBadge.Refresh(player);
        return true;
    }

    public static string FormatRunes(Player player)
    {
        var runes = GetRunes(player);
        if (runes.Count == 0)
            return "-";

        return string.Join("-", runes.Select(FormatRuneName));
    }

    private static string FormatRuneName(MeixuRune rune) => rune switch
    {
        MeixuRune.Rose => MeixuArcana.ResolveText("MEIXU_RUNE_ROSE.title", "Rose"),
        MeixuRune.Gleam => MeixuArcana.ResolveText("MEIXU_RUNE_GLEAM.title", "Gleam"),
        MeixuRune.Aether => MeixuArcana.ResolveText("MEIXU_RUNE_AETHER.title", "Aether"),
        _ => rune.ToString(),
    };
}
