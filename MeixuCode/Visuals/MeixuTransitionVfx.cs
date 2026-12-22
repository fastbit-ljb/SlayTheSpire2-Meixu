using System;
using System.Collections.Generic;
using Godot;
using Meixu.Character;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.TestSupport;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;

namespace Meixu.Visuals;

/// <summary>
/// Full-color procedural anime embark transition overlay for Meixu (玫叙).
/// Watches NGame.Instance.Transition while on NCharacterSelectScreen and attaches a
/// native Control/Sprite2D/ColorRect overlay above NTransition/SimpleTransition when
/// Meixu's transition shader material is active. Zero Harmony, zero custom Node subclasses.
/// </summary>
internal static class MeixuTransitionVfx
{
    public const string AttachmentId = "meixu_transition_watcher";
    private const string OverlayName = "MeixuTransitionOverlay";
    private const string ShaderMarker = "MEIXU_TRANSITION_SHADER";
    private const float Duration = 0.80f;

    private static bool _registered;
    private static SceneTree? _boundTree;
    private static Action? _tickCallback;
    private static Node? _watcherNode;
    private static bool _triggeredThisTransition;

    // Active overlay state
    private static NTransition? _activeTransition;
    private static Control? _overlayRoot;
    private static Sprite2D? _outerRing;
    private static Sprite2D? _innerRing;
    private static Sprite2D? _peakFlash;
    private static ColorRect? _closingVeil;
    private static Vector2 _vpSize = new(1920f, 1080f);
    private static float _elapsed;
    private static uint _seed = 0x4D585452u;

    private sealed class SwirlingPiece
    {
        public required Sprite2D Sprite;
        public Vector2 StartOffset;
        public float Angle;
        public float StartRadius;
        public float EndRadius;
        public float SwirlDelta;
        public float BaseScale;
        public float Rotation;
        public float SpinSpeed;
        public float Delay;
        public float FlutterPhase;
        public float FlutterSpeed;
        public Color Tint;
        public bool IsBlossom;
        public bool IsSparkle;
    }

    private static readonly List<SwirlingPiece> Pieces = [];

    public static void Register()
    {
        if (_registered)
            return;
        _registered = true;

        ModNodeAttachmentRegistry.For(MainFile.ModId)
            .RegisterReadyChild<NCharacterSelectScreen, Node>(
                AttachmentId,
                _ => new Node(),
                BindWatcher,
                new NodeAttachmentOptions
                {
                    Name = "MeixuTransitionWatcher",
                    Order = 35,
                    DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName,
                    SetupTiming = NodeAttachmentSetupTiming.AfterAdd,
                });
    }

    private static void BindWatcher(NCharacterSelectScreen screen, Node watcher)
    {
        if (watcher.HasMeta("meixu_transition_bound"))
            return;
        watcher.SetMeta("meixu_transition_bound", true);

        _watcherNode = watcher;
        _triggeredThisTransition = false;

        watcher.TreeExiting += () =>
        {
            if (_watcherNode == watcher)
                _watcherNode = null;
            if (_overlayRoot is null || !GodotObject.IsInstanceValid(_overlayRoot))
                UnbindTick();
        };

        EnsureTickBound();
    }

    private static bool IsMeixuTransitionMaterial(ShaderMaterial sm)
    {
        if (string.Equals(sm.ResourcePath, MeixuCharacter.SelectTransitionMatPath, StringComparison.Ordinal))
            return true;
        string? code = sm.Shader?.Code;
        return !string.IsNullOrEmpty(code) && code.Contains(ShaderMarker, StringComparison.Ordinal);
    }

    private static void EnsureTickBound()
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
            return;
        if (_boundTree == tree && _tickCallback is not null && GodotObject.IsInstanceValid(tree))
            return;

        UnbindTick();
        _boundTree = tree;
        _tickCallback = Step;
        tree.ProcessFrame += _tickCallback;
    }

    private static void UnbindTick()
    {
        if (_boundTree is not null && _tickCallback is not null && GodotObject.IsInstanceValid(_boundTree))
            _boundTree.ProcessFrame -= _tickCallback;
        _boundTree = null;
        _tickCallback = null;
    }

    private static void Step()
    {
        float dt = _boundTree is not null && GodotObject.IsInstanceValid(_boundTree)
            ? (float)Math.Clamp(_boundTree.Root.GetProcessDeltaTime(), 0.001, 0.05)
            : 1f / 60f;

        NTransition? transition = NGame.Instance?.Transition;

        // 1. Detect start of Meixu embark transition while watching character select
        if (transition is not null && GodotObject.IsInstanceValid(transition))
        {
            if (!transition.InTransition)
            {
                _triggeredThisTransition = false;
            }
            else if (!_triggeredThisTransition
                && !TestMode.IsOn
                && SaveManager.Instance.PrefsSave.FastMode != FastModeType.Instant
                && transition.Material is ShaderMaterial sm
                && IsMeixuTransitionMaterial(sm))
            {
                _triggeredThisTransition = true;
                AttachOverlay(transition);
            }
        }

        // 2. Step active overlay if mounted
        if (_overlayRoot is not null)
        {
            if (!GodotObject.IsInstanceValid(_overlayRoot)
                || _activeTransition is null
                || !GodotObject.IsInstanceValid(_activeTransition))
            {
                CleanupOverlay();
            }
            else
            {
                _elapsed += dt;
                float t = Math.Clamp(_elapsed / Duration, 0f, 1f);

                // Clean up early if FadeIn/RoomFadeIn interrupted transition
                if (_elapsed > 0.15f && !_activeTransition.InTransition)
                {
                    CleanupOverlay();
                }
                else
                {
                    ApplyFrame(t);
                    if (_elapsed >= Duration * 1.06f)
                        CleanupOverlay();
                }
            }
        }

        // 3. Unbind tick once neither watcher nor active overlay exists
        bool watcherAlive = _watcherNode is not null
            && GodotObject.IsInstanceValid(_watcherNode)
            && _watcherNode.IsInsideTree();
        bool overlayAlive = _overlayRoot is not null && GodotObject.IsInstanceValid(_overlayRoot);
        if (!watcherAlive && !overlayAlive)
            UnbindTick();
    }

    private static void AttachOverlay(NTransition transition)
    {
        CleanupOverlay();
        MeixuVfxTextures.EnsureBuilt();

        _activeTransition = transition;
        _elapsed = 0f;
        _seed = 0x4D585452u;

        Rect2 vpRect = transition.GetViewportRect();
        _vpSize = vpRect.Size.X > 10f && vpRect.Size.Y > 10f
            ? vpRect.Size
            : new Vector2(1920f, 1080f);

        var sx = _vpSize.X / 1920f;
        var sy = _vpSize.Y / 1080f;
        float s = MathF.Min(sx, sy);

        var root = new Control
        {
            Name = OverlayName,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ProcessMode = Node.ProcessModeEnum.Always,
        };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.OffsetLeft = 0f;
        root.OffsetTop = 0f;
        root.OffsetRight = 0f;
        root.OffsetBottom = 0f;
        transition.AddChild(root);
        _overlayRoot = root;

        // Compensate GameTransitionRect's (-320, -60) bleed margin so Stage matches visible viewport
        var stage = new Control
        {
            Name = "Stage",
            Position = -transition.Position,
            Size = _vpSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ClipContents = false,
        };
        root.AddChild(stage);

        var center = _vpSize * 0.5f;
        var addMat = MeixuSelectVfx.GetAdditiveMaterial();

        // Layer 1: Centered additive rose-gold peak flash glow
        _peakFlash = new Sprite2D
        {
            Texture = MeixuSelectVfx.GetSunlitMoteTexture(),
            Material = addMat,
            Position = center,
            Scale = Vector2.One * (36f * s),
            Modulate = new Color(1.00f, 0.72f, 0.80f, 0f),
        };
        stage.AddChild(_peakFlash);

        // Layer 2: Two counter-rotating expanding golden-crimson arcane pentagram rings
        _outerRing = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.4f, pulseSpeed: 5.0f, phase: 0.4f),
            Position = center,
            Scale = Vector2.One * (0.35f * s),
            Modulate = new Color(1.00f, 0.86f, 0.52f, 0f),
        };
        stage.AddChild(_outerRing);

        _innerRing = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: -4.2f, pulseSpeed: 5.6f, phase: 1.9f),
            Position = center,
            Scale = Vector2.One * (0.28f * s),
            Modulate = new Color(0.95f, 0.25f, 0.42f, 0f),
        };
        stage.AddChild(_innerRing);

        // Layer 3: 44 swirling anime rose blossoms, petals, and starlight sparkles
        Texture2D texBlossom = MeixuSelectVfx.GetRoseBlossomTexture();
        Texture2D texPetal = MeixuSelectVfx.GetRosePetalTexture();
        Texture2D texSparkle = MeixuSelectVfx.GetDiamondSparkleTexture();

        Color[] rosePalette =
        [
            new Color("E83052"),
            new Color("FF6B93"),
            new Color("FFF0F2"),
            new Color("D42046"),
        ];

        for (int i = 0; i < 44; i++)
        {
            bool isBlossom = i < 10;
            bool isSparkle = i >= 30;
            var sprite = new Sprite2D
            {
                Texture = isSparkle ? texSparkle : (isBlossom ? texBlossom : texPetal),
                Material = isSparkle ? addMat : null,
            };
            stage.AddChild(sprite);

            Color tint = isSparkle
                ? ((i % 2 == 0) ? new Color(1.00f, 0.90f, 0.56f, 1f) : new Color(1.00f, 0.65f, 0.78f, 1f))
                : rosePalette[i % rosePalette.Length];

            float angle = (i / 44f) * MathF.Tau + Range(-0.22f, 0.22f);
            float startR = isBlossom ? Range(260f, 760f) : Range(160f, 840f);
            float endR = startR + Range(260f, 640f);

            Pieces.Add(new SwirlingPiece
            {
                Sprite = sprite,
                StartOffset = new Vector2(Range(-90f, 90f), Range(-60f, 60f)) * s,
                Angle = angle,
                StartRadius = startR * s,
                EndRadius = endR * s,
                SwirlDelta = Range(1.1f, 2.3f) * ((i % 2 == 0) ? 1f : -1f),
                BaseScale = (isSparkle ? Range(0.32f, 0.74f) : (isBlossom ? Range(0.68f, 1.15f) : Range(0.55f, 0.95f))) * s,
                Rotation = Range(0f, MathF.Tau),
                SpinSpeed = Range(-3.4f, 3.4f),
                Delay = Range(0.0f, 0.22f),
                FlutterPhase = Range(0f, MathF.Tau),
                FlutterSpeed = Range(4.5f, 9.5f),
                Tint = tint,
                IsBlossom = isBlossom,
                IsSparkle = isSparkle,
            });
        }

        // Layer 4: Full-bleed closing veil covering NTransition bleed offsets -> pure black at t >= 0.93
        _closingVeil = new ColorRect
        {
            Name = "ClosingVeil",
            Color = new Color(0.09f, 0.015f, 0.05f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _closingVeil.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_closingVeil);

        ApplyFrame(0f);
    }

    private static void ApplyFrame(float t)
    {
        float s = MathF.Min(_vpSize.X / 1920f, _vpSize.Y / 1080f);
        Vector2 center = _vpSize * 0.5f;

        // Expanding arcane rings
        float ringEnv = SmoothStep(0.02f, 0.22f, t) * (1f - SmoothStep(0.68f, 0.95f, t));
        float ringEase = 1f - MathF.Pow(1f - t, 2.1f);
        if (_outerRing is not null && GodotObject.IsInstanceValid(_outerRing))
        {
            float sc = Mathf.Lerp(0.35f, 1.65f, ringEase) * (3.1f * s);
            _outerRing.Scale = Vector2.One * sc;
            _outerRing.Rotation = t * 1.9f;
            _outerRing.Modulate = new Color(1.00f, 0.86f, 0.52f, ringEnv * 0.85f);
        }
        if (_innerRing is not null && GodotObject.IsInstanceValid(_innerRing))
        {
            float sc = Mathf.Lerp(0.35f, 1.50f, ringEase) * (2.6f * s);
            _innerRing.Scale = Vector2.One * sc;
            _innerRing.Rotation = -t * 2.5f;
            _innerRing.Modulate = new Color(0.95f, 0.25f, 0.42f, ringEnv * 0.92f);
        }

        // Peak rose-gold bloom flash around t = 0.48..0.64
        if (_peakFlash is not null && GodotObject.IsInstanceValid(_peakFlash))
        {
            float d = (t - 0.56f) / 0.11f;
            float flashA = MathF.Exp(-0.5f * d * d) * 0.58f;
            _peakFlash.Scale = Vector2.One * ((26f + 22f * t) * s);
            _peakFlash.Modulate = new Color(1.00f, 0.78f, 0.84f, flashA);
        }

        // Swirling rose blossoms, petals, and starlight sparkles
        for (int i = 0; i < Pieces.Count; i++)
        {
            var p = Pieces[i];
            if (!GodotObject.IsInstanceValid(p.Sprite))
                continue;

            float lt = (t - p.Delay) / MathF.Max(0.15f, 1f - p.Delay);
            if (lt <= 0f)
            {
                p.Sprite.Visible = false;
                continue;
            }
            lt = Math.Clamp(lt, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - lt, 1.85f);
            float ang = p.Angle + p.SwirlDelta * ease;
            float rad = Mathf.Lerp(p.StartRadius, p.EndRadius, ease);
            Vector2 pos = center + p.StartOffset + new Vector2(MathF.Cos(ang) * rad, MathF.Sin(ang) * rad);

            float fadeIn = SmoothStep(0.0f, 0.16f, lt);
            float fadeOut = 1f - SmoothStep(0.70f, 1.0f, t);
            float alpha = (p.IsSparkle ? 0.95f : 0.98f) * fadeIn * fadeOut;

            float flutter = p.IsSparkle
                ? 0.72f + 0.35f * MathF.Abs(MathF.Sin(p.FlutterPhase + t * p.FlutterSpeed))
                : (p.IsBlossom
                    ? 0.78f + 0.22f * MathF.Abs(MathF.Cos(p.FlutterPhase + t * p.FlutterSpeed))
                    : 0.45f + 0.55f * MathF.Abs(MathF.Cos(p.FlutterPhase + t * p.FlutterSpeed)));

            p.Sprite.Visible = alpha > 0.01f;
            p.Sprite.Position = pos;
            p.Sprite.Rotation = p.Rotation + p.SpinSpeed * t;
            p.Sprite.Scale = p.IsSparkle
                ? Vector2.One * (p.BaseScale * flutter)
                : new Vector2(p.BaseScale * flutter, p.BaseScale);
            p.Sprite.Modulate = new Color(p.Tint.R, p.Tint.G, p.Tint.B, alpha);
        }

        // Smooth handoff into pure black covering full bleed margins
        if (_closingVeil is not null && GodotObject.IsInstanceValid(_closingVeil))
        {
            if (t > 0.62f)
            {
                float vt = Math.Clamp((t - 0.62f) / 0.31f, 0f, 1f);
                float ease = vt * vt * (3f - 2f * vt);
                _closingVeil.Color = new Color(
                    0.09f * (1f - vt),
                    0.015f * (1f - vt),
                    0.05f * (1f - vt),
                    ease);
            }
            else
            {
                _closingVeil.Color = new Color(0.09f, 0.015f, 0.05f, 0f);
            }
        }
    }

    private static void CleanupOverlay()
    {
        if (_overlayRoot is not null)
        {
            if (GodotObject.IsInstanceValid(_overlayRoot))
            {
                _overlayRoot.GetParent()?.RemoveChild(_overlayRoot);
                _overlayRoot.QueueFree();
            }
            _overlayRoot = null;
        }
        Pieces.Clear();
        _outerRing = null;
        _innerRing = null;
        _peakFlash = null;
        _closingVeil = null;
        _activeTransition = null;
        _elapsed = 0f;
    }

    private static float NextFloat()
    {
        uint x = _seed;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _seed = x;
        return (x & 0x00FFFFFFu) / 16777216f;
    }

    private static float Range(float min, float max) => min + (max - min) * NextFloat();
    private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

    private static float SmoothStep(float e0, float e1, float x)
    {
        float t = Clamp01((x - e0) / MathF.Max(0.0001f, e1 - e0));
        return t * t * (3f - 2f * t);
    }
}
