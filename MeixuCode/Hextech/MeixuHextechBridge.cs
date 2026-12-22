using System;
using Meixu.Character;
using MegaCrit.Sts2.Core.Entities.Players;
using STS2RitsuLib;
using STS2RitsuLib.Interop;

namespace Meixu.Hextech;

/// <summary>
/// Optional soft-dependency interop bridge for ARAM: Mayhem / HextechRunes (workshop 3747501308).
/// Uses RitsuLib's [AssemblyInterop] stub targeting the "HextechRunes" assembly name per
/// HextechRunes/INTEGRATION.md: zero compile-time DLL reference, zero manifest dependency,
/// and zero raw reflection. Silently skipped when HextechRunes is absent or ApiVersion &lt; 1.
/// </summary>
internal static class MeixuHextechBridge
{
    public const string PoolLabelKey = "MEIXU";
    public const string ConfigSectionTitleKey = "MEIXU_HEXTECH_SECTION";

    private static bool _registered;
    private static bool _attempted;

    public static bool IsActive { get; private set; }
    public static int BoundApiVersion { get; private set; }

    private sealed record RuneSpec(
        Type RuneType,
        string Rarity,
        int CharacterOrder,
        string TagKey);

    private static readonly RuneSpec[] Runes =
    [
        new(typeof(MeixuHexBookmark), "Silver", 10, "RESOURCE"),
        new(typeof(MeixuHexFamiliarEncore), "Silver", 20, "DRAW"),
        new(typeof(MeixuHexAlternatingSonata), "Gold", 30, "OUTPUT"),
        new(typeof(MeixuHexStormPrism), "Gold", 40, "STARLIGHT"),
        new(typeof(MeixuHexSovereignGrimoire), "Prismatic", 50, "COMPREHENSIVE"),
        new(typeof(MeixuHexBriarVenomHalo), "Prismatic", 60, "POISON"),
    ];

    public static void Register()
    {
        if (_registered)
            return;
        _registered = true;

        // ModTypeDiscoveryHub binds [AssemblyInterop] stubs before ModelDb.Init(),
        // and ModelRegistryInitializingEvent fires before SharedRelicPool is enumerated or
        // SavedPropertiesTypeCache freezes.
        RitsuLibFramework.SubscribeLifecycle<ModelRegistryInitializingEvent>(_ => TryRegisterRunes());
    }

    private static bool IsMeixuPlayer(Player player) => player.Character is MeixuCharacter;

    private static void TryRegisterRunes()
    {
        if (_attempted)
            return;
        _attempted = true;

        int apiVersion = SafeGetApiVersion();
        if (apiVersion < 1)
        {
            MainFile.Logger.Info("[Meixu][Hextech] HextechRunes not active (or ApiVersion < 1); skipped optional rune interop.");
            return;
        }

        string? flags = apiVersion >= 2 ? "GuaranteedFirstPick" : null;
        int registeredCount = 0;

        foreach (var spec in Runes)
        {
            try
            {
                HextechAssemblyInteropStub.RegisterPlayerRune(
                    spec.RuneType,
                    spec.Rarity,
                    flags,
                    null,
                    spec.CharacterOrder,
                    spec.TagKey,
                    MainFile.ModId,
                    IsMeixuPlayer);

                if (apiVersion >= 2)
                    HextechAssemblyInteropStub.SetPlayerRuneCharacter(spec.RuneType, typeof(MeixuCharacter));

                HextechAssemblyInteropStub.SetPlayerRunePoolLabel(spec.RuneType, PoolLabelKey);
                registeredCount++;
            }
            catch (Exception ex)
            {
                MainFile.Logger.Warn(
                    $"[Meixu][Hextech] Failed to register rune {spec.RuneType.Name}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        if (registeredCount > 0)
        {
            try
            {
                HextechAssemblyInteropStub.RegisterConfigSectionTitle(MainFile.ModId, ConfigSectionTitleKey);
            }
            catch (Exception ex)
            {
                MainFile.Logger.Warn(
                    $"[Meixu][Hextech] Failed to register config section title: {ex.GetType().Name}: {ex.Message}");
            }

            IsActive = true;
            BoundApiVersion = apiVersion;
            MainFile.Logger.Info(
                $"[Meixu][Hextech] Registered {registeredCount}/{Runes.Length} Meixu Hextech runes via AssemblyInterop (ApiVersion={apiVersion}, flags={flags ?? "None"}).");
        }
    }

    private static int SafeGetApiVersion()
    {
        try
        {
            return HextechAssemblyInteropStub.ApiVersion;
        }
        catch
        {
            return 0;
        }
    }
}

[AssemblyInterop("HextechRunes.HextechRunesInterop, HextechRunes")]
internal static class HextechAssemblyInteropStub
{
    public static int ApiVersion => 0;

    public static void RegisterPlayerRune(
        Type runeType,
        string rarity,
        string? flags,
        string? characterPool,
        int characterOrder,
        string? tagKey,
        string? assetModId,
        Func<Player, bool>? isAvailableForPlayer)
    {
    }

    public static void SetPlayerRuneCharacter(Type runeType, Type characterType)
    {
    }

    public static void SetPlayerRunePoolLabel(Type runeType, string poolKey)
    {
    }

    public static void RegisterConfigSectionTitle(string assetModId, string titleKey)
    {
    }
}
