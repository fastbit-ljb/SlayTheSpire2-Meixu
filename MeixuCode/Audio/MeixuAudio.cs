using System;
using Godot;
using Meixu.Character;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using STS2RitsuLib;
using STS2RitsuLib.Audio;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;

namespace Meixu.Audio;

/// <summary>
/// Standalone streaming BGM &amp; SFX helper for Meixu (玫叙).
/// Plays "res://Meixu/audio/starlight_tears.wav" (星辰泪, ~2m42s looping PCM WAV) seamlessly
/// through RitsuLib's FMOD streaming music API without interrupting playback across rooms.
/// Mutes/pauses only the vanilla "bus:/master/music" bus so NRunMusicController, Act banks,
/// and campfire/room ambience stay completely intact (avoids Rest Site 0xC0000005 crash).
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
    private static BgmMode _bgmMode = BgmMode.FullRun;
    private static bool _charSelectPreviewEnabled = true;

    private static AudioMusicHandle? _activeHandle;
    private static bool _wantPlaying;
    private static bool _vanillaMusicMuted;
    private static bool _isCharSelectPreviewActive;
    private static bool _isInCombat;
    private static float _fadeMix;
    private static float _pollAccum;
    private static SceneTree? _boundTree;
    private static Action? _tickCallback;

    public static BgmMode CurrentBgmMode => _bgmMode;
    public static bool CharSelectPreviewEnabled => _charSelectPreviewEnabled;

    /// <summary>Changes BGM playback mode (safe to wire into a future settings toggle).</summary>
    public static void SetBgmMode(BgmMode mode)
    {
        _bgmMode = mode;
        if (!_registered)
            return;

        if (RunManager.Instance.IsInProgress)
        {
            var runState = RunManager.Instance.DebugOnlyGetState();
            if (IsLocalPlayerMeixu(runState) && ShouldPlayDuringRun(_isInCombat))
                EnsurePlaying(preserveFade: false);
            else if (!_isCharSelectPreviewActive)
                RequestStop();
        }
    }

    /// <summary>Enables or disables the Character Select screen theme preview.</summary>
    public static void SetCharSelectPreviewEnabled(bool enabled)
    {
        _charSelectPreviewEnabled = enabled;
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
            _isInCombat = false;
            OnRunOrRoomRefresh(evt.RunState);
        });
        RitsuLibFramework.SubscribeLifecycle<CombatStartingEvent>(evt =>
        {
            _isInCombat = true;
            TryPreloadCombatSfx();
            OnRunOrRoomRefresh(evt.RunState);
        });
        RitsuLibFramework.SubscribeLifecycle<CombatEndedEvent>(_ =>
        {
            _isInCombat = false;
            if (_bgmMode == BgmMode.CombatOnly && !_isCharSelectPreviewActive)
                RequestStop();
        });
        RitsuLibFramework.SubscribeLifecycle<RunEndedEvent>(_ => OnRunExit());
        RitsuLibFramework.SubscribeLifecycle<RunCleaningUpEvent>(_ => OnRunExit());
    }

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

        if (!IsLocalPlayerMeixu(runState) || !ShouldPlayDuringRun(_isInCombat))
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

    private static bool ShouldPlayDuringRun(bool inCombat) => _bgmMode switch
    {
        BgmMode.FullRun => true,
        BgmMode.CombatOnly => inCombat,
        _ => false,
    };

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
