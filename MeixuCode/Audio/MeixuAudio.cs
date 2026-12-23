using System;
using Godot;
using Meixu.Character;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using STS2RitsuLib;
using STS2RitsuLib.Audio;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.Persistence;

namespace Meixu.Audio;

public sealed class MeixuAudioSettingsData
{
    public bool PlayCombatBgm { get; set; } = true;
    public bool MuteDuringBossCombat { get; set; } = false;
    public bool PlayNonCombatRunBgm { get; set; } = true;
    public bool PlayCharSelectBgm { get; set; } = true;
}

/// <summary>
/// Standalone streaming BGM &amp; SFX helper for Meixu (玫叙).
/// Plays "res://Meixu/audio/starlight_tears.wav" (星辰泪, ~2m42s looping PCM WAV) seamlessly
/// through RitsuLib's FMOD streaming music API without interrupting playback across rooms.
/// Mutes/pauses only the vanilla "bus:/master/music" bus so NRunMusicController, Act banks,
/// and campfire/room ambience stay completely intact (avoids Rest Site 0xC0000005 crash).
/// Exposes persistent toggles in RitsuLib's Mod Settings menu (main menu &amp; in-run/combat pause menu)
/// so players can turn off combat BGM, preserve Boss BGM, or disable custom BGM anytime.
/// Zero custom Godot Node subclasses; safe to register via a single MeixuAudio.Register() call.
/// </summary>
internal static class MeixuAudio
{
    public const string ThemeBgmPath = "res://Meixu/audio/starlight_tears.wav";
    public const string SelectSfxEvent = "event:/mods/Meixu/meixu_select";
    public const string TransitionSfxEvent = "event:/mods/Meixu/meixu_transition";
    public const string LightningArcSfxEvent = "event:/mods/Meixu/meixu_lightning_arc";
    public const string ThunderClapSfxEvent = "event:/mods/Meixu/meixu_thunder_clap";
    public const string UltimateBloomSfxEvent = "event:/mods/Meixu/meixu_ultimate_bloom";
    public const string SelectSfxPath = "res://Meixu/audio/meixu_select.wav";
    public const string TransitionSfxPath = "res://Meixu/audio/meixu_transition.wav";
    public const string LightningArcSfxPath = "res://Meixu/audio/meixu_lightning_arc.wav";
    public const string ThunderClapSfxPath = "res://Meixu/audio/meixu_thunder_clap.wav";
    public const string UltimateBloomSfxPath = "res://Meixu/audio/meixu_ultimate_bloom.wav";
    public const string AttachmentId = "meixu_char_select_audio";
    private const string AudioPrefsKey = "audio_prefs";
    private const string SettingsPageId = "meixu_audio_settings";
    private const string MusicBusPath = "bus:/master/music";
    private static readonly StringName IsPlayingMethod = new("is_playing");

    private const float BaseMusicGain = 0.85f;
    private const float FadeInSeconds = 0.70f;
    private const float FadeOutSeconds = 0.45f;
    private const float PollIntervalSeconds = 0.15f;

    public enum BgmMode
    {
        Disabled = 0,
        CombatOnly = 1,
        FullRun = 2,
    }

    private static bool _registered;
    private static bool _playCombatBgm = true;
    private static bool _muteDuringBossCombat;
    private static bool _playNonCombatRunBgm = true;
    private static bool _charSelectPreviewEnabled = true;

    private static AudioMusicHandle? _activeHandle;
    private static bool _wantPlaying;
    private static bool _vanillaMusicMuted;
    private static bool _isCharSelectPreviewActive;
    private static bool _isInCombat;
    private static bool _isInBossCombat;
    private static float _fadeMix;
    private static float _pollAccum;
    private static SceneTree? _boundTree;
    private static Action? _tickCallback;

    public static bool PlayCombatBgm => _playCombatBgm;
    public static bool MuteDuringBossCombat => _muteDuringBossCombat;
    public static bool PlayNonCombatRunBgm => _playNonCombatRunBgm;
    public static bool CharSelectPreviewEnabled => _charSelectPreviewEnabled;

    public static BgmMode CurrentBgmMode =>
        _playCombatBgm && _playNonCombatRunBgm ? BgmMode.FullRun
        : _playCombatBgm ? BgmMode.CombatOnly
        : BgmMode.Disabled;

    /// <summary>Changes BGM playback mode (persisted &amp; applied immediately).</summary>
    public static void SetBgmMode(BgmMode mode)
    {
        bool combat = mode is BgmMode.FullRun or BgmMode.CombatOnly;
        bool nonCombat = mode == BgmMode.FullRun;
        _playCombatBgm = combat;
        _playNonCombatRunBgm = nonCombat;
        SaveAudioSettings();
        RefreshActivePlayback();
    }

    /// <summary>Enables or disables Meixu custom BGM during battles (persisted &amp; applied immediately).</summary>
    public static void SetPlayCombatBgm(bool enabled)
    {
        _playCombatBgm = enabled;
        SaveAudioSettings();
        RefreshActivePlayback();
    }

    /// <summary>When enabled, pauses Meixu BGM in Boss combats so Boss/custom Boss BGM plays instead.</summary>
    public static void SetMuteDuringBossCombat(bool muted)
    {
        _muteDuringBossCombat = muted;
        SaveAudioSettings();
        RefreshActivePlayback();
    }

    /// <summary>Enables or disables Meixu custom BGM in non-combat rooms (map/shop/rest/events).</summary>
    public static void SetPlayNonCombatRunBgm(bool enabled)
    {
        _playNonCombatRunBgm = enabled;
        SaveAudioSettings();
        RefreshActivePlayback();
    }

    /// <summary>Enables or disables the Character Select screen theme preview (persisted &amp; applied immediately).</summary>
    public static void SetCharSelectPreviewEnabled(bool enabled)
    {
        _charSelectPreviewEnabled = enabled;
        SaveAudioSettings();
        if (!enabled && _isCharSelectPreviewActive && !RunManager.Instance.IsInProgress)
        {
            _isCharSelectPreviewActive = false;
            RequestStop();
        }
    }

    /// <summary>Idempotent registration entry point for MainFile.Content.cs.</summary>
    public static void Register()
    {
        if (_registered)
            return;
        _registered = true;

        RegisterPersistenceAndModSettings();

        try
        {
            VirtualFmodEventRegistry.RegisterOneShot(SelectSfxEvent, SelectSfxPath, FmodStudioRouting.SfxBus, volume: 1.0f, pitch: 1.0f);
            VirtualFmodEventRegistry.RegisterOneShot(TransitionSfxEvent, TransitionSfxPath, FmodStudioRouting.SfxBus, volume: 1.15f, pitch: 1.0f);
            VirtualFmodEventRegistry.RegisterOneShot(LightningArcSfxEvent, LightningArcSfxPath, FmodStudioRouting.SfxBus, volume: 0.90f, pitch: 1.0f);
            VirtualFmodEventRegistry.RegisterOneShot(ThunderClapSfxEvent, ThunderClapSfxPath, FmodStudioRouting.SfxBus, volume: 1.00f, pitch: 1.0f);
            VirtualFmodEventRegistry.RegisterOneShot(UltimateBloomSfxEvent, UltimateBloomSfxPath, FmodStudioRouting.SfxBus, volume: 1.00f, pitch: 1.0f);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[MeixuAudio] Failed to register virtual SFX events: {ex.Message}");
        }

        ModNodeAttachmentRegistry.For(MainFile.ModId)
            .RegisterReadyChild<NCharacterSelectScreen, Node>(
                AttachmentId,
                _ => new Node(),
                BindCharSelectListener,
                new NodeAttachmentOptions
                {
                    Name = "MeixuCharSelectAudioHook",
                    Order = 30,
                    DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName,
                    SetupTiming = NodeAttachmentSetupTiming.AfterAdd,
                });

        RitsuLibFramework.SubscribeLifecycle<RunStartedEvent>(evt => OnRunOrRoomRefresh(evt.RunState));
        RitsuLibFramework.SubscribeLifecycle<RunLoadedEvent>(evt => OnRunOrRoomRefresh(evt.RunState));
        RitsuLibFramework.SubscribeLifecycle<RoomEnteredEvent>(evt =>
        {
            _isInCombat = evt.Room is CombatRoom;
            _isInBossCombat = evt.Room is { RoomType: RoomType.Boss };
            OnRunOrRoomRefresh(evt.RunState);
        });
        RitsuLibFramework.SubscribeLifecycle<CombatStartingEvent>(evt =>
        {
            _isInCombat = true;
            _isInBossCombat = IsBossRoom(evt.RunState);
            TryPreloadCombatSfx();
            OnRunOrRoomRefresh(evt.RunState);
        });
        RitsuLibFramework.SubscribeLifecycle<CombatEndedEvent>(_ =>
        {
            _isInCombat = false;
            _isInBossCombat = false;
            RefreshActivePlayback();
        });
        RitsuLibFramework.SubscribeLifecycle<RunEndedEvent>(_ => OnRunExit());
        RitsuLibFramework.SubscribeLifecycle<RunCleaningUpEvent>(_ => OnRunExit());
    }

    private static void RegisterPersistenceAndModSettings()
    {
        try
        {
            var store = RitsuLibFramework.GetDataStore(MainFile.ModId);
            using (store.BeginRegistrationScope())
            {
                store.Register<MeixuAudioSettingsData>(
                    AudioPrefsKey,
                    "audio_prefs.json",
                    SaveScope.Global,
                    defaultFactory: static () => new MeixuAudioSettingsData(),
                    autoCreateIfMissing: true);
            }

            var loaded = store.Get<MeixuAudioSettingsData>(AudioPrefsKey);
            if (loaded is not null)
            {
                _playCombatBgm = loaded.PlayCombatBgm;
                _muteDuringBossCombat = loaded.MuteDuringBossCombat;
                _playNonCombatRunBgm = loaded.PlayNonCombatRunBgm;
                _charSelectPreviewEnabled = loaded.PlayCharSelectBgm;
            }
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[MeixuAudio] Failed to register audio_prefs store: {ex.Message}");
        }

        try
        {
            var combatBgmBinding = ModSettingsBindings.Callback(
                MainFile.ModId,
                AudioPrefsKey,
                read: static () => _playCombatBgm,
                write: static v =>
                {
                    _playCombatBgm = v;
                    RefreshActivePlayback();
                },
                save: SaveAudioSettings,
                scope: SaveScope.Global);

            var bossMuteBinding = ModSettingsBindings.Callback(
                MainFile.ModId,
                AudioPrefsKey,
                read: static () => _muteDuringBossCombat,
                write: static v =>
                {
                    _muteDuringBossCombat = v;
                    RefreshActivePlayback();
                },
                save: SaveAudioSettings,
                scope: SaveScope.Global);

            var nonCombatBgmBinding = ModSettingsBindings.Callback(
                MainFile.ModId,
                AudioPrefsKey,
                read: static () => _playNonCombatRunBgm,
                write: static v =>
                {
                    _playNonCombatRunBgm = v;
                    RefreshActivePlayback();
                },
                save: SaveAudioSettings,
                scope: SaveScope.Global);

            var charSelectBgmBinding = ModSettingsBindings.Callback(
                MainFile.ModId,
                AudioPrefsKey,
                read: static () => _charSelectPreviewEnabled,
                write: static v =>
                {
                    _charSelectPreviewEnabled = v;
                    if (!v && _isCharSelectPreviewActive && !RunManager.Instance.IsInProgress)
                    {
                        _isCharSelectPreviewActive = false;
                        RequestStop();
                    }
                },
                save: SaveAudioSettings,
                scope: SaveScope.Global);

            RitsuLibFramework.RegisterModSettings(
                MainFile.ModId,
                page => page
                    .WithModDisplayName(LocText("MEIXU_SETTINGS_MOD_NAME.title", "玫叙 / Meixu"))
                    .WithTitle(LocText("MEIXU_SETTINGS_AUDIO_PAGE.title", "玫叙音乐设置"))
                    .WithDescription(LocText("MEIXU_SETTINGS_AUDIO_PAGE.description", "控制玫叙专属背景音乐《星辰泪》的播放范围，可随时切换并实时生效。"))
                    .WithVisibleOnHostSurfaces(ModSettingsHostSurface.All)
                    .AddSection("bgm", section => section
                        .WithTitle(LocText("MEIXU_SETTINGS_BGM_SECTION.title", "背景音乐（BGM）"))
                        .AddToggle(
                            "play_combat_bgm",
                            LocText("MEIXU_SETTINGS_COMBAT_BGM.title", "战斗时播放玫叙专属音乐"),
                            combatBgmBinding,
                            LocText("MEIXU_SETTINGS_COMBAT_BGM.description", "关闭后，战斗中将使用原版游戏或其他模组的战斗与Boss音乐。"))
                        .AddToggle(
                            "mute_boss_bgm",
                            LocText("MEIXU_SETTINGS_BOSS_MUTE.title", "Boss战使用原版或模组音乐"),
                            bossMuteBinding,
                            LocText("MEIXU_SETTINGS_BOSS_MUTE.description", "开启后，进入Boss战时自动暂停玫叙BGM，播放原版或其他模组的Boss音乐。"),
                            visibleWhen: static () => _playCombatBgm)
                        .AddToggle(
                            "play_non_combat_bgm",
                            LocText("MEIXU_SETTINGS_NONCOMBAT_BGM.title", "非战斗房间播放玫叙音乐"),
                            nonCombatBgmBinding,
                            LocText("MEIXU_SETTINGS_NONCOMBAT_BGM.description", "在地图、商店、事件与篝火房间播放玫叙BGM；关闭后使用原版房间音乐。"))
                        .AddToggle(
                            "play_char_select_bgm",
                            LocText("MEIXU_SETTINGS_SELECT_BGM.title", "选人界面预览玫叙音乐"),
                            charSelectBgmBinding,
                            LocText("MEIXU_SETTINGS_SELECT_BGM.description", "在角色选择界面选中玫叙时播放主题曲预览。"))),
                SettingsPageId);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[MeixuAudio] Failed to register RitsuLib ModSettings page: {ex.Message}");
        }
    }

    private static ModSettingsText LocText(string key, string fallback) =>
        ModSettingsText.LocString("static_hover_tips", key, fallback);

    private static void SaveAudioSettings()
    {
        try
        {
            var store = RitsuLibFramework.GetDataStore(MainFile.ModId);
            store.Modify<MeixuAudioSettingsData>(AudioPrefsKey, data =>
            {
                data.PlayCombatBgm = _playCombatBgm;
                data.MuteDuringBossCombat = _muteDuringBossCombat;
                data.PlayNonCombatRunBgm = _playNonCombatRunBgm;
                data.PlayCharSelectBgm = _charSelectPreviewEnabled;
            });
            store.Save(AudioPrefsKey);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[MeixuAudio] Failed to persist audio_prefs: {ex.Message}");
        }
    }

    private static void RefreshActivePlayback()
    {
        if (!_registered)
            return;

        if (RunManager.Instance.IsInProgress)
        {
            var runState = RunManager.Instance.DebugOnlyGetState();
            if (IsLocalPlayerMeixu(runState) && ShouldPlayDuringRun(_isInCombat, _isInBossCombat))
                EnsurePlaying(preserveFade: _activeHandle is not null && _activeHandle.IsValid);
            else if (!_isCharSelectPreviewActive)
                RequestStop();
        }
    }

    private static bool IsBossRoom(IRunState? runState) =>
        runState?.CurrentRoom is { RoomType: RoomType.Boss };

    /// <summary>Reserved SFX helper obeying STS2 non-interactive and combat-ending guards.</summary>
    public static void PlayGuardedSfx(string eventPath, float volume = 1f)
    {
        if (NonInteractiveMode.IsActive || string.IsNullOrWhiteSpace(eventPath))
            return;
        Sts2SfxAlignedFmod.PlayOneShot(eventPath, volume);
    }

    public static void PlayLightningArc(float volume = 0.72f) =>
        PlayGuardedSfx(LightningArcSfxEvent, volume);

    public static void PlayThunderClap(float volume = 0.90f) =>
        PlayGuardedSfx(ThunderClapSfxEvent, volume);

    public static void PlayUltimateBloom(float volume = 0.86f) =>
        PlayGuardedSfx(UltimateBloomSfxEvent, volume);

    private static void TryPreloadCombatSfx()
    {
        if (NonInteractiveMode.IsActive)
            return;
        try
        {
            FmodStudioStreamingFiles.TryPreloadResourceAsSound(LightningArcSfxPath);
            FmodStudioStreamingFiles.TryPreloadResourceAsSound(ThunderClapSfxPath);
            FmodStudioStreamingFiles.TryPreloadResourceAsSound(UltimateBloomSfxPath);
        }
        catch
        {
            // Best-effort preload for low-latency combat lightning playback
        }
    }

    /// <summary>Immediately stops and releases the active music stream handle.</summary>
    public static void Shutdown()
    {
        _wantPlaying = false;
        _isCharSelectPreviewActive = false;
        _isInCombat = false;
        _isInBossCombat = false;
        _fadeMix = 0f;
        _pollAccum = 0f;
        ReleaseHandleImmediate();
        RestoreVanillaMusicBus();
        UnbindTick();
    }

    // ==================== LIFECYCLE HANDLERS ====================

    private static void OnRunOrRoomRefresh(IRunState runState)
    {
        _isCharSelectPreviewActive = false;

        if (!IsLocalPlayerMeixu(runState) || !ShouldPlayDuringRun(_isInCombat, _isInBossCombat))
        {
            if (_activeHandle is not null || _wantPlaying || _vanillaMusicMuted)
                RequestStop();
            return;
        }

        EnsurePlaying(preserveFade: _activeHandle is not null && _activeHandle.IsValid);
    }

    private static void OnRunExit()
    {
        _isInCombat = false;
        _isInBossCombat = false;
        _isCharSelectPreviewActive = false;
        if (_activeHandle is not null || _wantPlaying || _vanillaMusicMuted)
            RequestStop();
    }

    private static void BindCharSelectListener(NCharacterSelectScreen screen, Node hook)
    {
        if (hook.HasMeta("meixu_audio_bound"))
            return;
        hook.SetMeta("meixu_audio_bound", true);

        if (!NonInteractiveMode.IsActive)
        {
            try
            {
                FmodStudioStreamingFiles.TryPreloadResourceAsSound(SelectSfxPath);
                FmodStudioStreamingFiles.TryPreloadResourceAsSound(TransitionSfxPath);
                FmodStudioStreamingFiles.TryPreloadResourceAsSound(LightningArcSfxPath);
                FmodStudioStreamingFiles.TryPreloadResourceAsSound(ThunderClapSfxPath);
                FmodStudioStreamingFiles.TryPreloadResourceAsSound(UltimateBloomSfxPath);
            }
            catch
            {
                // Best-effort preload for 0 ms first playback latency
            }
        }

        Control? bgContainer = screen.GetNodeOrNull<Control>("AnimatedBg");

        void SyncPreview()
        {
            if (!GodotObject.IsInstanceValid(screen) || !GodotObject.IsInstanceValid(hook))
                return;
            if (RunManager.Instance.IsInProgress)
                return;

            bool isMeixu = _charSelectPreviewEnabled
                && (HasMeixuBackground(bgContainer) || screen.Lobby?.LocalPlayer.character is MeixuCharacter);

            if (isMeixu)
            {
                _isCharSelectPreviewActive = true;
                EnsurePlaying(preserveFade: _activeHandle is not null && _activeHandle.IsValid);
            }
            else if (_isCharSelectPreviewActive)
            {
                _isCharSelectPreviewActive = false;
                RequestStop();
            }
        }

        void OnChildChanged(Node _) => Callable.From(SyncPreview).CallDeferred();

        void OnExiting()
        {
            if (bgContainer is not null && GodotObject.IsInstanceValid(bgContainer))
            {
                bgContainer.ChildEnteredTree -= OnChildChanged;
                bgContainer.ChildExitingTree -= OnChildChanged;
            }
            hook.TreeExiting -= OnExiting;

            if (_isCharSelectPreviewActive && !RunManager.Instance.IsInProgress)
            {
                _isCharSelectPreviewActive = false;
                RequestStop();
            }
        }

        if (bgContainer is not null)
        {
            bgContainer.ChildEnteredTree += OnChildChanged;
            bgContainer.ChildExitingTree += OnChildChanged;
        }
        hook.TreeExiting += OnExiting;
        Callable.From(SyncPreview).CallDeferred();
    }

    // ==================== STREAM PLAYBACK & FADE LOOP ====================

    private static void EnsurePlaying(bool preserveFade = false)
    {
        if (NonInteractiveMode.IsActive || !Godot.FileAccess.FileExists(ThemeBgmPath))
            return;

        _wantPlaying = true;

        if (_activeHandle is not null && _activeHandle.IsValid && !_activeHandle.IsReleased)
        {
            _activeHandle.TryResume();
            MuteVanillaMusicBus();
            if (!preserveFade)
                _fadeMix = Math.Max(_fadeMix, 0f);
            ApplyTargetVolume();
            EnsureTickBound();
            return;
        }

        ReleaseHandleImmediate();

        var options = new AudioPlaybackOptions
        {
            Scope = AudioLifecycleScope.Manual,
            Volume = 0f,
            AutoPlay = true,
            AllowFadeOutOnStop = true,
            DebugName = "MeixuThemeBgm",
            Routing = new AudioRoutingOptions
            {
                Channel = "meixu_theme_bgm",
                ChannelMode = AudioChannelMode.ReplaceExisting,
                AllowFadeOutOnReplace = false,
            },
        };

        var handle = GameAudioService.Shared.PlayMusic(
            AudioSource.StreamingResourceMusic(ThemeBgmPath),
            options);

        if (handle is null || !handle.IsValid)
        {
            _wantPlaying = false;
            RestoreVanillaMusicBus();
            return;
        }

        _activeHandle = handle;
        _fadeMix = preserveFade ? _fadeMix : 0f;
        _pollAccum = 0f;
        MuteVanillaMusicBus();
        ApplyTargetVolume();
        EnsureTickBound();
    }

    private static void RequestStop()
    {
        _wantPlaying = false;

        if (_activeHandle is null || !_activeHandle.IsValid)
        {
            ReleaseHandleImmediate();
            RestoreVanillaMusicBus();
            UnbindTick();
            return;
        }

        EnsureTickBound();
    }

    private static void StepFade()
    {
        if (_activeHandle is null || !_activeHandle.IsValid)
        {
            ReleaseHandleImmediate();
            RestoreVanillaMusicBus();
            UnbindTick();
            return;
        }

        if (_boundTree is null || !GodotObject.IsInstanceValid(_boundTree))
        {
            Shutdown();
            return;
        }

        // Safety cleanup: never linger if neither in an active run nor on Meixu char-select preview
        if (_wantPlaying && !_isCharSelectPreviewActive && !RunManager.Instance.IsInProgress)
            _wantPlaying = false;

        float dt = (float)Math.Clamp(_boundTree.Root.GetProcessDeltaTime(), 0.001, 0.05);
        if (_wantPlaying)
        {
            _fadeMix = Math.Min(1f, _fadeMix + dt / FadeInSeconds);
            ApplyTargetVolume();

            _pollAccum += dt;
            if (_pollAccum >= PollIntervalSeconds)
            {
                _pollAccum = 0f;

                if (_vanillaMusicMuted)
                    FmodStudioBusAccess.TrySetMute(MusicBusPath, true);

                // Seamless loop: restart streaming track when WAV playback reaches end of file.
                if (_activeHandle.RawInstance is { } raw
                    && GodotObject.IsInstanceValid(raw)
                    && raw.HasMethod(IsPlayingMethod))
                {
                    try
                    {
                        if (!raw.Call(IsPlayingMethod).AsBool())
                        {
                            ReleaseHandleImmediate();
                            EnsurePlaying(preserveFade: true);
                        }
                    }
                    catch
                    {
                        // Ignore transient native query errors
                    }
                }
            }
        }
        else
        {
            _fadeMix = Math.Max(0f, _fadeMix - dt / FadeOutSeconds);
            ApplyTargetVolume();
            if (_fadeMix <= 0.001f)
            {
                ReleaseHandleImmediate();
                RestoreVanillaMusicBus();
                UnbindTick();
            }
        }
    }

    private static void ApplyTargetVolume()
    {
        if (_activeHandle is null || !_activeHandle.IsValid)
            return;

        float master = 0.5f;
        float bgm = 0.5f;
        var save = SaveManager.Instance?.SettingsSave;
        if (save is not null)
        {
            master = Math.Clamp(save.VolumeMaster, 0f, 1f);
            bgm = Math.Clamp(save.VolumeBgm, 0f, 1f);
        }

        float vol = master * bgm * BaseMusicGain * _fadeMix;
        _activeHandle.TrySetVolume(vol);
    }

    private static void MuteVanillaMusicBus()
    {
        if (NonInteractiveMode.IsActive)
            return;

        _vanillaMusicMuted = true;
        FmodStudioBusAccess.TrySetMute(MusicBusPath, true);
        FmodStudioBusAccess.TrySetPaused(MusicBusPath, true);
    }

    private static void RestoreVanillaMusicBus()
    {
        if (!_vanillaMusicMuted)
            return;

        _vanillaMusicMuted = false;
        FmodStudioBusAccess.TrySetPaused(MusicBusPath, false);
        FmodStudioBusAccess.TrySetMute(MusicBusPath, false);
    }

    private static void ReleaseHandleImmediate()
    {
        if (_activeHandle is not null)
        {
            try
            {
                _activeHandle.Dispose();
            }
            catch
            {
                // Ignore teardown errors during shutdown
            }
            _activeHandle = null;
        }
    }

    private static void EnsureTickBound()
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
            return;
        if (_boundTree == tree && _tickCallback is not null && GodotObject.IsInstanceValid(tree))
            return;

        UnbindTick();
        _boundTree = tree;
        _tickCallback = StepFade;
        tree.ProcessFrame += _tickCallback;
    }

    private static void UnbindTick()
    {
        if (_boundTree is not null && _tickCallback is not null && GodotObject.IsInstanceValid(_boundTree))
            _boundTree.ProcessFrame -= _tickCallback;
        _boundTree = null;
        _tickCallback = null;
    }

    internal static bool ShouldPlayDuringRun(bool inCombat, bool isBossCombat = false)
    {
        if (inCombat)
            return _playCombatBgm && !(_muteDuringBossCombat && isBossCombat);
        return _playNonCombatRunBgm;
    }

    private static bool IsLocalPlayerMeixu(IRunState? runState)
    {
        if (runState is null)
            return false;
        var me = LocalContext.GetMe(runState.Players);
        return me?.Character is MeixuCharacter;
    }

    private static bool HasMeixuBackground(Control? bgContainer)
    {
        if (bgContainer is null || !GodotObject.IsInstanceValid(bgContainer))
            return false;

        foreach (Node child in bgContainer.GetChildren())
        {
            if (!GodotObject.IsInstanceValid(child) || child.IsQueuedForDeletion())
                continue;
            if (child.Name.ToString().Contains("MEIXU", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
