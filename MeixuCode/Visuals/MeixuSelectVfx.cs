using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Runs;

namespace Meixu.Visuals;

/// <summary>
/// Art-matched, pixel-aligned ambient Character Select VFX for Meixu (玫叙).
/// Mounted directly under the 1920x1080 CharacterSelectBackground TextureRect so local (x, y)
/// maps 1:1 to image pixel (imgX, imgY - 60) and tracks AnimatedBg scaling automatically.
/// Zero external files, zero custom Godot Node subclasses, deterministic visual PRNG.
/// </summary>
internal static class MeixuSelectVfx
{
    private const float BgWidth = 1920f;
    private const float BgHeight = 1080f;
    private static readonly Vector2 HandPocketCenter = new(1375f, 710f);
    private const float HandEddyRadius = 145f;

    // Inline Shader A: Soft curling anime alchemy steam ribbon (blend_mix)
    private const string AlchemySteamShaderCode = """
        shader_type canvas_item;
        render_mode blend_mix;

        uniform float curl_speed = 1.4;
        uniform float curl_amp = 0.08;
        uniform float phase = 0.0;

        void fragment() {
            float t = (TIME + phase) * curl_speed;
            float wave = sin(UV.y * 8.5 - t * 2.2) * curl_amp * (0.25 + 0.75 * (1.0 - UV.y));
            float wave2 = cos(UV.y * 14.0 - t * 3.1) * curl_amp * 0.35;
            vec2 warped = vec2(clamp(UV.x + wave + wave2, 0.0, 1.0), UV.y);
            vec4 tex = texture(TEXTURE, warped);
            float vert_fade = smoothstep(0.0, 0.24, UV.y) * smoothstep(1.0, 0.72, UV.y);
            float alpha = tex.a * COLOR.a * vert_fade;
            if (alpha <= 0.002) {
                COLOR = vec4(0.0);
            } else {
                COLOR = vec4(COLOR.rgb * tex.rgb, alpha);
            }
        }
        """;

    // Inline Shader B: Gentle breathing alchemy potion glow with shimmering top meniscus (blend_add)
    private const string AlchemyLiquidShaderCode = """
        shader_type canvas_item;
        render_mode blend_add;

        uniform float pulse_speed = 1.8;
        uniform float ripple_speed = 2.2;
        uniform float phase = 0.0;

        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            if (tex.a <= 0.002) {
                COLOR = vec4(0.0);
            } else {
                float t = TIME + phase;
                float breathe = 0.84 + 0.22 * sin(t * pulse_speed);
                float ripple = 0.5 + 0.5 * sin(UV.x * 11.0 + t * ripple_speed + sin(UV.y * 7.0 - t * 1.4));
                float meniscus = smoothstep(0.48, 0.20, UV.y) * smoothstep(0.04, 0.22, UV.y) * ripple * 0.52;
                float sheen = pow(ripple, 3.0) * 0.28;
                vec3 rgb = COLOR.rgb * tex.rgb * (breathe + meniscus + sheen);
                float a = clamp(tex.a * COLOR.a * (0.88 + meniscus * 0.38 + sheen * 0.22), 0.0, 1.0);
                COLOR = vec4(rgb, a);
            }
        }
        """;

    private static bool _texturesBuilt;
    private static ImageTexture _texBubble = null!;
    private static ImageTexture _texSteam = null!;
    private static ImageTexture _texLiquidGlow = null!;
    private static ImageTexture _texDiamondSparkle = null!;
    private static ImageTexture _texRoseBlossom = null!;
    private static ImageTexture _texRosePetal = null!;
    private static ImageTexture _texGreenLeaf = null!;
    private static ImageTexture _texSunlitMote = null!;
    private static Shader _steamShader = null!;
    private static Shader _liquidShader = null!;
    private static CanvasItemMaterial _addBlend = null!;

    internal static ImageTexture GetRoseBlossomTexture()
    {
        EnsureTexturesBuilt();
        return _texRoseBlossom;
    }

    internal static ImageTexture GetRosePetalTexture()
    {
        EnsureTexturesBuilt();
        return _texRosePetal;
    }

    internal static ImageTexture GetDiamondSparkleTexture()
    {
        EnsureTexturesBuilt();
        return _texDiamondSparkle;
    }

    internal static ImageTexture GetSunlitMoteTexture()
    {
        EnsureTexturesBuilt();
        return _texSunlitMote;
    }

    internal static CanvasItemMaterial GetAdditiveMaterial()
    {
        EnsureTexturesBuilt();
        return _addBlend;
    }

    private static TextureRect? _hostBgRect;
    private static Node2D? _activeRoot;
    private static bool _isWorkshop;
    private static SceneTree? _boundTree;
    private static Action? _tickCallback;
    private static float _elapsed;
    private static uint _seed = 0x53454C46u;

    // Workshop active pools
    private static readonly List<LiquidGlowNode> LiquidGlows = [];
    private static readonly List<PotionBubble> Bubbles = [];
    private static readonly List<SteamWisp> SteamWisps = [];
    private static readonly List<AmbientSparkle> WorkshopSparkles = [];

    // Sunlit Tracks active pools
    private static readonly List<BotanicalPiece> BotanicalPieces = [];
    private static readonly List<SunlitMote> SunlitMotes = [];

    // ==================== DATA RECORDS ====================

    private readonly struct JarBubbleSpec
    {
        public readonly float XMin, XMax, YBottom, YTop;
        public readonly float MinScale, MaxScale;
        public readonly Color Tint;
        public readonly int Count;

        public JarBubbleSpec(float xMin, float xMax, float yBottom, float yTop, float minScale, float maxScale, Color tint, int count)
        {
            XMin = xMin;
            XMax = xMax;
            YBottom = yBottom;
            YTop = yTop;
            MinScale = minScale;
            MaxScale = maxScale;
            Tint = tint;
            Count = count;
        }
    }

    private readonly struct SteamRimSpec
    {
        public readonly float CenterX, SpreadX, BaseY;
        public readonly float MinRise, MaxRise, MinScale, MaxScale;
        public readonly Color Tint;
        public readonly float PeakAlpha;
        public readonly int Count;

        public SteamRimSpec(
            float centerX, float spreadX, float baseY,
            float minRise, float maxRise, float minScale, float maxScale,
            Color tint, float peakAlpha, int count)
        {
            CenterX = centerX;
            SpreadX = spreadX;
            BaseY = baseY;
            MinRise = minRise;
            MaxRise = maxRise;
            MinScale = minScale;
            MaxScale = maxScale;
            Tint = tint;
            PeakAlpha = peakAlpha;
            Count = count;
        }
    }

    private sealed class LiquidGlowNode
    {
        public required Sprite2D Sprite;
        public required Color BaseTint;
        public required float BaseAlpha;
        public required float PulseSpeed;
        public required float Phase;
    }

    private sealed class PotionBubble
    {
        public required Sprite2D Sprite;
        public required JarBubbleSpec Spec;
        public float BaseX;
        public float Age;
        public float Life;
        public float TargetScale;
        public float SwayAmp;
        public float SwayFreq;
        public float Phase;
    }

    private sealed class SteamWisp
    {
        public required Sprite2D Sprite;
        public required SteamRimSpec Spec;
        public float StartX;
        public float Age;
        public float Life;
        public float RiseHeight;
        public float DriftX;
        public float StartScale;
        public float EndScale;
        public float SwayFreq;
        public float Phase;
    }

    private sealed class AmbientSparkle
    {
        public required Sprite2D Sprite;
        public float XMin, XMax, YMin, YMax;
        public float BaseX, BaseY;
        public float Age, Life;
        public float MaxScale;
        public float RiseSpeed;
        public float DriftX;
        public float SpinSpeed;
        public float BaseAlpha;
        public Color Tint;
        public float Phase;
        public bool IsWindowDust;
    }

    private enum BotanicalLayer
    {
        DistantSky = 0,
        Midground = 1,
        HeroHand = 2,
    }

    private sealed class BotanicalPiece
    {
        public required Sprite2D Sprite;
        public BotanicalLayer Layer;
        public Vector2 Pos;
        public Vector2 SpawnPos;
        public float Speed;
        public float BaseScale;
        public float Rotation;
        public float SpinSpeed;
        public float FlutterPhase;
        public float FlutterSpeed;
        public float SwayPhase;
        public float SwayFreq;
        public float SwayAmp;
        public float MaxAlpha;
        public float Age;
        public bool IsBlossom;
        public bool IsLeaf;
        public Color Tint;
    }

    private sealed class SunlitMote
    {
        public required Sprite2D Sprite;
        public Vector2 Pos;
        public float Speed;
        public float BaseScale;
        public float BaseAlpha;
        public float TwinkleSpeed;
        public float Phase;
        public bool HandPocket;
        public Vector2 AnchorOffset;
    }

    // ==================== PUBLIC LIFECYCLE ====================

    public static void AttachOrSwitch(TextureRect bgRect, bool isWorkshop)
    {
        if (!GodotObject.IsInstanceValid(bgRect))
            return;

        if (_hostBgRect == bgRect
            && _isWorkshop == isWorkshop
            && _activeRoot is not null
            && GodotObject.IsInstanceValid(_activeRoot)
            && _activeRoot.IsInsideTree())
        {
            return;
        }

        Detach();
        EnsureTexturesBuilt();

        _hostBgRect = bgRect;
        _isWorkshop = isWorkshop;
        _elapsed = 0f;

        var root = new Node2D
        {
            Name = "MeixuSelectVfxRoot",
            ZIndex = 0,
        };
        bgRect.AddChild(root);
        _activeRoot = root;

        if (isWorkshop)
            BuildWorkshopVfx(root);
        else
            BuildRailwayVfx(root);

        BindTick();
    }

    public static void Detach()
    {
        if (_activeRoot is not null)
        {
            if (GodotObject.IsInstanceValid(_activeRoot))
                _activeRoot.QueueFree();
            _activeRoot = null;
        }

        LiquidGlows.Clear();
        Bubbles.Clear();
        SteamWisps.Clear();
        WorkshopSparkles.Clear();
        BotanicalPieces.Clear();
        SunlitMotes.Clear();

        _hostBgRect = null;
        UnbindTick();
    }

    private static void BindTick()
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
        if (_activeRoot is null
            || !GodotObject.IsInstanceValid(_activeRoot)
            || !_activeRoot.IsInsideTree()
            || _hostBgRect is null
            || !GodotObject.IsInstanceValid(_hostBgRect)
            || !_hostBgRect.IsVisibleInTree()
            || RunManager.Instance.IsInProgress)
        {
            Detach();
            return;
        }

        float dt = _boundTree is not null && GodotObject.IsInstanceValid(_boundTree)
            ? (float)Math.Clamp(_boundTree.Root.GetProcessDeltaTime(), 0.001, 0.05)
            : 1f / 60f;
        _elapsed += dt;

        if (_isWorkshop)
            StepWorkshop(dt);
        else
            StepRailway(dt);
    }

    // ==================== MODE 1: ALCHEMY WORKSHOP ====================

    private static void BuildWorkshopVfx(Node2D root)
    {
        // 1. Soft breathing potion liquid glows aligned to foreground jars & shelf flasks
        AddLiquidGlow(root, new Vector2(962f, 1010f), new Vector2(1.22f, 0.52f), new Color(1.00f, 0.34f, 0.46f, 0.34f), 1.6f);
        AddLiquidGlow(root, new Vector2(1116f, 1010f), new Vector2(1.12f, 0.56f), new Color(1.00f, 0.68f, 0.46f, 0.28f), 1.9f);
        AddLiquidGlow(root, new Vector2(1184f, 1030f), new Vector2(0.74f, 0.34f), new Color(1.00f, 0.78f, 0.54f, 0.26f), 2.1f);
        AddLiquidGlow(root, new Vector2(1880f, 1015f), new Vector2(0.86f, 0.48f), new Color(1.00f, 0.30f, 0.44f, 0.36f), 1.5f);
        AddLiquidGlow(root, new Vector2(366f, 335f), new Vector2(0.44f, 0.36f), new Color(1.00f, 0.54f, 0.72f, 0.24f), 1.7f);
        AddLiquidGlow(root, new Vector2(442f, 345f), new Vector2(0.44f, 0.36f), new Color(0.84f, 0.92f, 0.44f, 0.24f), 2.0f);
        AddLiquidGlow(root, new Vector2(960f, 635f), new Vector2(0.70f, 0.24f), new Color(1.00f, 0.78f, 0.62f, 0.16f), 1.4f);

        // 2. Effervescent anime potion bubbles rising inside each jar (26 total)
        JarBubbleSpec[] bubbleSpecs =
        [
            new(918f, 1004f, 1042f, 795f, 0.17f, 0.36f, new Color(1.00f, 0.72f, 0.80f, 0.90f), 9),
            new(1078f, 1152f, 1052f, 855f, 0.16f, 0.32f, new Color(1.00f, 0.86f, 0.74f, 0.86f), 7),
            new(1156f, 1210f, 1068f, 955f, 0.14f, 0.28f, new Color(1.00f, 0.90f, 0.80f, 0.84f), 4),
            new(1852f, 1906f, 1045f, 925f, 0.15f, 0.31f, new Color(1.00f, 0.68f, 0.78f, 0.88f), 4),
            new(354f, 378f, 355f, 290f, 0.11f, 0.20f, new Color(1.00f, 0.78f, 0.88f, 0.74f), 1),
            new(430f, 454f, 365f, 295f, 0.11f, 0.20f, new Color(0.88f, 0.96f, 0.56f, 0.74f), 1),
        ];

        foreach (var spec in bubbleSpecs)
        {
            for (int i = 0; i < spec.Count; i++)
            {
                var sprite = new Sprite2D
                {
                    Texture = _texBubble,
                    Material = _addBlend,
                };
                root.AddChild(sprite);
                var bubble = new PotionBubble
                {
                    Sprite = sprite,
                    Spec = spec,
                };
                ResetBubble(bubble, prewarm: true);
                Bubbles.Add(bubble);
            }
        }

        // 4. Stylized curling rosy-gold alchemy steam wisps above jar rims (10 total)
        SteamRimSpec[] steamSpecs =
        [
            new(962f, 22f, 785f, 138f, 196f, 0.56f, 1.06f, new Color(1.00f, 0.89f, 0.91f, 1f), 0.33f, 3),
            new(1118f, 20f, 845f, 130f, 182f, 0.50f, 0.94f, new Color(1.00f, 0.93f, 0.79f, 1f), 0.29f, 3),
            new(1184f, 14f, 925f, 118f, 165f, 0.44f, 0.84f, new Color(1.00f, 0.93f, 0.79f, 1f), 0.27f, 2),
            new(1878f, 18f, 925f, 130f, 188f, 0.48f, 0.96f, new Color(1.00f, 0.89f, 0.91f, 1f), 0.30f, 2),
        ];

        foreach (var spec in steamSpecs)
        {
            for (int i = 0; i < spec.Count; i++)
            {
                var mat = new ShaderMaterial { Shader = _steamShader };
                mat.SetShaderParameter("curl_speed", Range(1.1f, 1.65f));
                mat.SetShaderParameter("curl_amp", Range(0.055f, 0.095f));
                mat.SetShaderParameter("phase", Range(0f, MathF.Tau));

                var sprite = new Sprite2D
                {
                    Texture = _texSteam,
                    Material = mat,
                };
                root.AddChild(sprite);
                var wisp = new SteamWisp
                {
                    Sprite = sprite,
                    Spec = spec,
                };
                ResetSteam(wisp, prewarm: true);
                SteamWisps.Add(wisp);
            }
        }

        // 5. Rising 4-point alchemy diamond sparkles around foreground jars (18 total)
        for (int i = 0; i < 18; i++)
        {
            bool rightCluster = i >= 14;
            bool gold = (i % 2) == 0;
            var sprite = new Sprite2D
            {
                Texture = _texDiamondSparkle,
                Material = _addBlend,
            };
            root.AddChild(sprite);
            var sp = new AmbientSparkle
            {
                Sprite = sprite,
                XMin = rightCluster ? 1825f : 895f,
                XMax = rightCluster ? 1905f : 1235f,
                YMin = rightCluster ? 820f : 725f,
                YMax = rightCluster ? 1045f : 1030f,
                Tint = gold ? new Color(1.00f, 0.91f, 0.60f, 1f) : new Color(1.00f, 0.61f, 0.71f, 1f),
                BaseAlpha = Range(0.55f, 0.92f),
                MaxScale = Range(0.20f, 0.44f),
                IsWindowDust = false,
            };
            ResetWorkshopSparkle(sp, prewarm: true);
            WorkshopSparkles.Add(sp);
        }

        // 6. Slow drifting warm dust motes in upper-right window sunbeam (14 total)
        for (int i = 0; i < 14; i++)
        {
            var sprite = new Sprite2D
            {
                Texture = _texSunlitMote,
                Material = _addBlend,
            };
            root.AddChild(sprite);
            var dust = new AmbientSparkle
            {
                Sprite = sprite,
                XMin = 1500f,
                XMax = 1880f,
                YMin = 95f,
                YMax = 540f,
                Tint = new Color(1.00f, 0.93f, 0.78f, 1f),
                BaseAlpha = Range(0.24f, 0.50f),
                MaxScale = Range(0.18f, 0.36f),
                IsWindowDust = true,
            };
            ResetWorkshopSparkle(dust, prewarm: true);
            WorkshopSparkles.Add(dust);
        }
    }

    private static void AddLiquidGlow(Node2D root, Vector2 pos, Vector2 scale, Color tint, float pulseSpeed)
    {
        float phase = Range(0f, MathF.Tau);
        var mat = new ShaderMaterial { Shader = _liquidShader };
        mat.SetShaderParameter("pulse_speed", pulseSpeed);
        mat.SetShaderParameter("ripple_speed", Range(1.8f, 2.6f));
        mat.SetShaderParameter("phase", phase);

        var sprite = new Sprite2D
        {
            Texture = _texLiquidGlow,
            Material = mat,
            Position = pos,
            Scale = scale,
            Modulate = tint,
        };
        root.AddChild(sprite);
        LiquidGlows.Add(new LiquidGlowNode
        {
            Sprite = sprite,
            BaseTint = tint,
            BaseAlpha = tint.A,
            PulseSpeed = pulseSpeed,
            Phase = phase,
        });
    }

    private static void ResetBubble(PotionBubble b, bool prewarm)
    {
        b.BaseX = Range(b.Spec.XMin, b.Spec.XMax);
        b.Life = Range(2.2f, 4.1f);
        b.Age = prewarm ? Range(0f, b.Life * 0.95f) : 0f;
        b.TargetScale = Range(b.Spec.MinScale, b.Spec.MaxScale);
        b.SwayAmp = Range(4f, 11f);
        b.SwayFreq = Range(1.6f, 3.0f);
        b.Phase = Range(0f, MathF.Tau);
    }

    private static void ResetSteam(SteamWisp w, bool prewarm)
    {
        w.StartX = w.Spec.CenterX + Range(-w.Spec.SpreadX, w.Spec.SpreadX);
        w.Life = Range(3.8f, 5.8f);
        w.Age = prewarm ? Range(0f, w.Life * 0.96f) : 0f;
        w.RiseHeight = Range(w.Spec.MinRise, w.Spec.MaxRise);
        // Gentle leftward drift keeps rising vapor clear of Meixu's face around (1450, 560)
        w.DriftX = Range(-30f, -6f);
        w.StartScale = Range(w.Spec.MinScale, w.Spec.MinScale + 0.14f);
        w.EndScale = Range(w.Spec.MaxScale - 0.14f, w.Spec.MaxScale);
        w.SwayFreq = Range(0.8f, 1.5f);
        w.Phase = Range(0f, MathF.Tau);
    }

    private static void ResetWorkshopSparkle(AmbientSparkle s, bool prewarm)
    {
        s.BaseX = Range(s.XMin, s.XMax);
        s.BaseY = Range(s.YMin, s.YMax);
        s.Life = s.IsWindowDust ? Range(5.2f, 8.8f) : Range(1.9f, 3.6f);
        s.Age = prewarm ? Range(0f, s.Life * 0.96f) : 0f;
        s.RiseSpeed = s.IsWindowDust ? Range(6f, 14f) : Range(16f, 34f);
        s.DriftX = s.IsWindowDust ? Range(-14f, 10f) : Range(-9f, 9f);
        s.SpinSpeed = s.IsWindowDust ? 0f : Range(-1.2f, 1.2f);
        s.Phase = Range(0f, MathF.Tau);
    }

    private static void StepWorkshop(float dt)
    {
        foreach (var glow in LiquidGlows)
        {
            if (!GodotObject.IsInstanceValid(glow.Sprite))
                continue;
            float a = glow.BaseAlpha * (0.82f + 0.22f * MathF.Sin(_elapsed * glow.PulseSpeed + glow.Phase));
            glow.Sprite.Modulate = WithAlpha(glow.BaseTint, a);
        }

        foreach (var b in Bubbles)
        {
            if (!GodotObject.IsInstanceValid(b.Sprite))
                continue;
            b.Age += dt;
            if (b.Age >= b.Life)
                ResetBubble(b, prewarm: false);

            float t = Clamp01(b.Age / b.Life);
            float rise = MathF.Pow(t, 0.90f);
            float x = b.BaseX + MathF.Sin(_elapsed * b.SwayFreq + b.Phase) * b.SwayAmp;
            float y = Mathf.Lerp(b.Spec.YBottom, b.Spec.YTop, rise);
            float popBoost = t > 0.90f ? 1f + SmoothStep(0.90f, 1.0f, t) * 0.35f : 1f;
            float grow = Mathf.Lerp(0.45f, 1.0f, SmoothStep(0f, 0.25f, t)) * popBoost;
            float fadeIn = SmoothStep(0f, 0.14f, t);
            float fadeOut = 1f - SmoothStep(0.90f, 1.0f, t);

            b.Sprite.Position = new Vector2(x, y);
            b.Sprite.Scale = Vector2.One * (b.TargetScale * grow);
            b.Sprite.Modulate = WithAlpha(b.Spec.Tint, b.Spec.Tint.A * fadeIn * fadeOut);
        }

        foreach (var w in SteamWisps)
        {
            if (!GodotObject.IsInstanceValid(w.Sprite))
                continue;
            w.Age += dt;
            if (w.Age >= w.Life)
                ResetSteam(w, prewarm: false);

            float t = Clamp01(w.Age / w.Life);
            float x = w.StartX + w.DriftX * t + MathF.Sin(_elapsed * w.SwayFreq + w.Phase) * 10f;
            float y = w.Spec.BaseY - w.RiseHeight * t;
            float scale = Mathf.Lerp(w.StartScale, w.EndScale, t);
            float alpha = w.Spec.PeakAlpha * SmoothStep(0f, 0.22f, t) * (1f - SmoothStep(0.55f, 1.0f, t));

            w.Sprite.Position = new Vector2(x, y);
            w.Sprite.Scale = new Vector2(scale * 0.86f, scale * 1.15f);
            w.Sprite.Modulate = WithAlpha(w.Spec.Tint, alpha);
        }

        foreach (var s in WorkshopSparkles)
        {
            if (!GodotObject.IsInstanceValid(s.Sprite))
                continue;
            s.Age += dt;
            if (s.Age >= s.Life)
                ResetWorkshopSparkle(s, prewarm: false);

            float t = Clamp01(s.Age / s.Life);
            float x = s.BaseX + s.DriftX * t + MathF.Sin(_elapsed * 1.8f + s.Phase) * (s.IsWindowDust ? 12f : 6f);
            float y = s.BaseY - s.RiseSpeed * t;
            float env = SmoothStep(0f, 0.22f, t) * (1f - SmoothStep(0.72f, 1.0f, t));
            float twinkle = s.IsWindowDust
                ? 0.78f + 0.22f * MathF.Sin(_elapsed * 2.0f + s.Phase)
                : 0.50f + 0.50f * MathF.Sin(_elapsed * 7.5f + s.Phase);
            float sc = s.MaxScale * (0.45f + 0.55f * env) * (0.78f + 0.26f * twinkle);

            s.Sprite.Position = new Vector2(x, y);
            s.Sprite.Rotation += dt * s.SpinSpeed;
            s.Sprite.Scale = Vector2.One * sc;
            s.Sprite.Modulate = WithAlpha(s.Tint, s.BaseAlpha * env * twinkle);
        }
    }

    // ==================== MODE 2: SUNLIT TRACKS ====================

    private static void BuildRailwayVfx(Node2D root)
    {
        // Layer 1: Distant upper sky/meadow petals (12) & green leaves (6)
        for (int i = 0; i < 12; i++)
            SpawnBotanical(root, BotanicalLayer.DistantSky, isBlossom: false, isLeaf: false, prewarm: true, i);
        for (int i = 0; i < 6; i++)
            SpawnBotanical(root, BotanicalLayer.DistantSky, isBlossom: false, isLeaf: true, prewarm: true, i);

        // Layer 2: Midground breeze stream — 8 whole roses, 22 petals, 12 green leaves
        for (int i = 0; i < 8; i++)
            SpawnBotanical(root, BotanicalLayer.Midground, isBlossom: true, isLeaf: false, prewarm: true, i);
        for (int i = 0; i < 22; i++)
            SpawnBotanical(root, BotanicalLayer.Midground, isBlossom: false, isLeaf: false, prewarm: true, i);
        for (int i = 0; i < 12; i++)
            SpawnBotanical(root, BotanicalLayer.Midground, isBlossom: false, isLeaf: true, prewarm: true, i);

        // Layer 3: Hero "reaching-out hand" breeze lane (3 roses, 5 petals, 3 leaves)
        for (int i = 0; i < 3; i++)
            SpawnBotanical(root, BotanicalLayer.HeroHand, isBlossom: true, isLeaf: false, prewarm: true, i);
        for (int i = 0; i < 5; i++)
            SpawnBotanical(root, BotanicalLayer.HeroHand, isBlossom: false, isLeaf: false, prewarm: true, i);
        for (int i = 0; i < 3; i++)
            SpawnBotanical(root, BotanicalLayer.HeroHand, isBlossom: false, isLeaf: true, prewarm: true, i);

        // Layer 4: Sunlit golden pollen motes drifting diagonally (16) + hovering hand glints (4)
        for (int i = 0; i < 16; i++)
        {
            var sprite = new Sprite2D
            {
                Texture = _texSunlitMote,
                Material = _addBlend,
                Modulate = (i % 3 == 0) ? new Color(1.00f, 0.89f, 0.84f, 1f) : new Color(1.00f, 0.96f, 0.78f, 1f),
            };
            root.AddChild(sprite);
            SunlitMotes.Add(new SunlitMote
            {
                Sprite = sprite,
                Pos = new Vector2(Range(80f, 1920f), Range(40f, 1060f)),
                Speed = Range(38f, 78f),
                BaseScale = Range(0.22f, 0.48f),
                BaseAlpha = Range(0.32f, 0.62f),
                TwinkleSpeed = Range(2.0f, 4.2f),
                Phase = Range(0f, MathF.Tau),
                HandPocket = false,
            });
        }

        for (int i = 0; i < 4; i++)
        {
            var sprite = new Sprite2D
            {
                Texture = _texDiamondSparkle,
                Material = _addBlend,
                Modulate = new Color(1.00f, 0.96f, 0.82f, 1f),
            };
            root.AddChild(sprite);
            SunlitMotes.Add(new SunlitMote
            {
                Sprite = sprite,
                Pos = HandPocketCenter,
                Speed = 0f,
                BaseScale = Range(0.16f, 0.28f),
                BaseAlpha = Range(0.45f, 0.78f),
                TwinkleSpeed = Range(3.2f, 5.4f),
                Phase = i * (MathF.Tau / 4f),
                HandPocket = true,
                AnchorOffset = new Vector2(Range(-52f, 52f), Range(-38f, 28f)),
            });
        }
    }

    private static void SpawnBotanical(Node2D root, BotanicalLayer layer, bool isBlossom, bool isLeaf, bool prewarm, int index)
    {
        var sprite = new Sprite2D
        {
            Texture = isLeaf ? _texGreenLeaf : (isBlossom ? _texRoseBlossom : _texRosePetal),
        };
        root.AddChild(sprite);

        var p = new BotanicalPiece
        {
            Sprite = sprite,
            Layer = layer,
            IsBlossom = isBlossom,
            IsLeaf = isLeaf,
            Tint = PickBotanicalTint(layer, isBlossom, isLeaf, index),
        };
        ResetBotanical(p, prewarm, index);
        BotanicalPieces.Add(p);
    }

    private static Color PickBotanicalTint(BotanicalLayer layer, bool isBlossom, bool isLeaf, int index)
    {
        if (isLeaf)
            return (index % 2 == 0) ? new Color("58BC48") : new Color("82CF4E");

        if (layer == BotanicalLayer.HeroHand && isBlossom)
        {
            return (index % 3) switch
            {
                0 => new Color("E83052"),
                1 => new Color("FF84A6"),
                _ => new Color("FFF4F0"),
            };
        }

        float roll = NextFloat();
        if (roll < 0.50f)
            return new Color("E83052");
        if (roll < 0.80f)
            return new Color("FF84A6");
        return new Color("FFF4F0");
    }

    private static void ResetBotanical(BotanicalPiece p, bool prewarm, int index)
    {
        Vector2 windDir = new(0.86f, 0.50f);

        if (p.Layer == BotanicalLayer.DistantSky)
        {
            p.SpawnPos = new Vector2(Range(-120f, 1450f), Range(-90f, 380f));
            p.Speed = Range(65f, 105f);
            p.BaseScale = Range(0.28f, 0.44f);
            p.MaxAlpha = Range(0.74f, 0.88f);
            p.SpinSpeed = Range(-1.6f, 1.6f);
            p.SwayAmp = Range(14f, 28f);
            p.SwayFreq = Range(1.1f, 1.9f);
            p.FlutterSpeed = Range(2.0f, 3.4f);
            p.Pos = prewarm ? p.SpawnPos + windDir * Range(0f, 1400f) : p.SpawnPos;
        }
        else if (p.Layer == BotanicalLayer.Midground)
        {
            // Spawn along top and left edges so wind fills the whole sky & track diagonally
            p.SpawnPos = NextFloat() < 0.62f
                ? new Vector2(Range(-80f, 1520f), Range(-110f, -20f))
                : new Vector2(Range(-130f, -20f), Range(-40f, 680f));
            p.Speed = Range(115f, 185f);
            p.BaseScale = p.IsBlossom ? Range(0.50f, 0.78f) : Range(0.46f, 0.74f);
            p.MaxAlpha = Range(0.90f, 1.00f);
            p.SpinSpeed = p.IsBlossom ? Range(-1.4f, 1.4f) : Range(-2.6f, 2.6f);
            p.SwayAmp = Range(18f, 38f);
            p.SwayFreq = Range(1.2f, 2.2f);
            p.FlutterSpeed = p.IsBlossom ? Range(1.4f, 2.4f) : Range(2.5f, 4.4f);
            p.Pos = prewarm ? p.SpawnPos + windDir * Range(0f, 1650f) : p.SpawnPos;
        }
        else
        {
            // Hero lane crafted so the diagonal breeze glides right through Meixu's outstretched palm (1465, 645)
            float laneJitterX = Range(-55f, 55f);
            float laneJitterY = Range(-35f, 35f);
            Vector2 targetPalm = new(HandPocketCenter.X + laneJitterX, HandPocketCenter.Y + laneJitterY);
            float backDist = Range(960f, 1360f);
            p.SpawnPos = targetPalm - windDir * backDist;
            p.Speed = p.IsBlossom ? Range(120f, 148f) : Range(132f, 168f);
            p.BaseScale = p.IsBlossom ? Range(0.62f, 0.82f) : Range(0.50f, 0.72f);
            p.MaxAlpha = 1.0f;
            p.SpinSpeed = p.IsBlossom ? Range(-1.15f, 1.15f) : Range(-2.2f, 2.2f);
            p.SwayAmp = Range(10f, 22f);
            p.SwayFreq = Range(1.1f, 1.8f);
            p.FlutterSpeed = p.IsBlossom ? Range(1.2f, 2.0f) : Range(2.2f, 3.6f);

            if (prewarm)
            {
                // Stagger hero items cleanly so one rose/petal is already drifting near her hand when opened
                float frac = (index % 3) == 0 ? 0.88f : Range(0.10f, 1.15f);
                p.Pos = p.SpawnPos + windDir * (backDist * frac);
            }
            else
            {
                p.Pos = p.SpawnPos;
            }
        }

        p.Rotation = Range(0f, MathF.Tau);
        p.FlutterPhase = Range(0f, MathF.Tau);
        p.SwayPhase = Range(0f, MathF.Tau);
        p.Age = prewarm ? 1.0f : 0f;
    }

    private static void StepRailway(float dt)
    {
        float gust = 1.0f + 0.28f * MathF.Sin(_elapsed * 0.65f) + 0.14f * MathF.Sin(_elapsed * 1.48f);
        Vector2 windDir = new(0.86f, 0.50f);
        Vector2 perp = new(-0.50f, 0.86f);

        for (int i = 0; i < BotanicalPieces.Count; i++)
        {
            var p = BotanicalPieces[i];
            if (!GodotObject.IsInstanceValid(p.Sprite))
                continue;

            p.Age += dt;
            float speedMul = gust;
            float extraLift = 0f;
            float extraSpin = 0f;

            // Gentle wind-pocket eddy over Meixu's outstretched palm so hero blossoms visibly linger & flutter
            if (p.Layer == BotanicalLayer.HeroHand)
            {
                float dist = p.Pos.DistanceTo(HandPocketCenter);
                if (dist < HandEddyRadius)
                {
                    float prox = 1f - dist / HandEddyRadius;
                    speedMul *= 1f - 0.38f * prox;
                    extraLift = -26f * prox;
                    extraSpin = 0.85f * prox;
                }
            }

            float sway = MathF.Cos(_elapsed * p.SwayFreq + p.SwayPhase) * p.SwayAmp;
            p.Pos += windDir * (p.Speed * speedMul * dt) + perp * (sway * dt) + new Vector2(0f, extraLift * dt);
            p.Rotation += (p.SpinSpeed + extraSpin) * dt;
            p.FlutterPhase += p.FlutterSpeed * dt;

            if (p.Pos.X > BgWidth + 110f || p.Pos.Y > BgHeight + 110f)
            {
                p.Tint = PickBotanicalTint(p.Layer, p.IsBlossom, p.IsLeaf, i);
                ResetBotanical(p, prewarm: false, i);
            }

            float flutterX = p.IsBlossom
                ? 0.72f + 0.28f * MathF.Abs(MathF.Cos(p.FlutterPhase))
                : 0.38f + 0.62f * MathF.Abs(MathF.Cos(p.FlutterPhase));
            float fadeIn = SmoothStep(0f, 0.55f, p.Age);
            float fadeOutX = 1f - SmoothStep(BgWidth - 10f, BgWidth + 100f, p.Pos.X);
            float fadeOutY = 1f - SmoothStep(BgHeight - 10f, BgHeight + 100f, p.Pos.Y);

            p.Sprite.Position = p.Pos;
            p.Sprite.Rotation = p.Rotation;
            p.Sprite.Scale = new Vector2(p.BaseScale * flutterX, p.BaseScale);
            p.Sprite.Modulate = WithAlpha(p.Tint, p.MaxAlpha * fadeIn * fadeOutX * fadeOutY);
        }

        foreach (var m in SunlitMotes)
        {
            if (!GodotObject.IsInstanceValid(m.Sprite))
                continue;

            if (m.HandPocket)
            {
                float t = _elapsed * 0.9f + m.Phase;
                m.Sprite.Position = HandPocketCenter + m.AnchorOffset + new Vector2(MathF.Cos(t) * 14f, MathF.Sin(t * 1.3f) * 10f);
                float tw = 0.45f + 0.55f * MathF.Sin(_elapsed * m.TwinkleSpeed + m.Phase);
                m.Sprite.Scale = Vector2.One * (m.BaseScale * (0.7f + 0.4f * tw));
                m.Sprite.Rotation += dt * 0.6f;
                m.Sprite.Modulate = WithAlpha(m.Sprite.Modulate, m.BaseAlpha * tw);
            }
            else
            {
                m.Pos += windDir * (m.Speed * gust * dt) + new Vector2(0f, MathF.Sin(_elapsed * 1.6f + m.Phase) * 12f * dt);
                if (m.Pos.X > BgWidth + 40f || m.Pos.Y > BgHeight + 40f)
                {
                    m.Pos = NextFloat() < 0.6f
                        ? new Vector2(Range(0f, 1550f), -25f)
                        : new Vector2(-25f, Range(0f, 760f));
                }
                float tw = 0.55f + 0.45f * MathF.Sin(_elapsed * m.TwinkleSpeed + m.Phase);
                m.Sprite.Position = m.Pos;
                m.Sprite.Scale = Vector2.One * (m.BaseScale * (0.82f + 0.24f * tw));
                m.Sprite.Modulate = WithAlpha(m.Sprite.Modulate, m.BaseAlpha * tw);
            }
        }
    }

    // ==================== PROCEDURAL TEXTURES ====================

    private static void EnsureTexturesBuilt()
    {
        if (_texturesBuilt)
            return;

        _steamShader = new Shader { Code = AlchemySteamShaderCode };
        _liquidShader = new Shader { Code = AlchemyLiquidShaderCode };
        _addBlend = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

        _texBubble = BuildAnimeBubbleTexture();
        _texSteam = BuildAlchemySteamTexture();
        _texLiquidGlow = BuildLiquidGlowTexture();
        _texDiamondSparkle = BuildDiamondSparkleTexture();
        _texRoseBlossom = BuildAnimeRoseBlossomTexture();
        _texRosePetal = BuildAnimeRosePetalTexture();
        _texGreenLeaf = BuildAnimeGreenLeafTexture();
        _texSunlitMote = BuildSunlitMoteTexture();

        _texturesBuilt = true;
    }

    /// <summary>64x64 translucent anime potion bubble with crisp rim and upper-left specular glint.</summary>
    private static ImageTexture BuildAnimeBubbleTexture()
    {
        const int size = 64;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float r = MathF.Sqrt(nx * nx + ny * ny);
                if (r > 0.94f)
                    continue;

                float inside = 1f - SmoothStep(0.76f, 0.85f, r);
                float rim = Gauss(r - 0.80f, 0.055f) * 0.92f;
                float fill = inside * (0.14f + 0.10f * r * r);

                float brDist = MathF.Sqrt((nx - 0.24f) * (nx - 0.24f) + (ny - 0.26f) * (ny - 0.26f));
                float bounce = Gauss(r - 0.62f, 0.12f) * (1f - SmoothStep(0.20f, 0.72f, brDist)) * 0.36f * inside;

                float sx = nx + 0.30f;
                float sy = ny + 0.30f;
                float spec1 = MathF.Exp(-(sx * sx + sy * sy) * 34f) * 1.0f;
                float s2x = nx + 0.10f;
                float s2y = ny + 0.44f;
                float spec2 = MathF.Exp(-(s2x * s2x + s2y * s2y) * 90f) * 0.72f;

                float alpha = Clamp01(fill + rim + bounce + spec1 + spec2);
                if (alpha <= 0.004f)
                    continue;

                int idx = row + x * 4;
                bytes[idx] = 255;
                bytes[idx + 1] = 255;
                bytes[idx + 2] = 255;
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>128x128 delicate S-curved vertical anime vapor ribbon with tapered tips.</summary>
    private static ImageTexture BuildAlchemySteamTexture()
    {
        const int size = 128;
        var bytes = new byte[size * size * 4];

        for (int y = 0; y < size; y++)
        {
            float v = y / (float)(size - 1);
            int row = y * size * 4;
            float spineX = 0.50f + MathF.Sin(v * MathF.Tau * 1.15f) * 0.14f;
            float halfW = 0.075f + 0.115f * MathF.Sin(v * MathF.PI);
            float vertEnv = SmoothStep(0.02f, 0.24f, v) * (1f - SmoothStep(0.70f, 0.99f, v));

            for (int x = 0; x < size; x++)
            {
                float u = x / (float)(size - 1);
                float d = (u - spineX) / MathF.Max(0.02f, halfW);
                float core = MathF.Exp(-d * d * 2.2f);
                float curlX = spineX + MathF.Cos(v * MathF.Tau * 1.6f) * 0.17f;
                float curlD = (u - curlX) / MathF.Max(0.02f, halfW * 0.65f);
                float wisp = MathF.Exp(-curlD * curlD * 2.8f) * 0.52f * SmoothStep(0.18f, 0.55f, v);

                float alpha = Clamp01((core + wisp) * vertEnv * 0.85f);
                if (alpha <= 0.004f)
                    continue;

                int idx = row + x * 4;
                bytes[idx] = 255;
                bytes[idx + 1] = 255;
                bytes[idx + 2] = 255;
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>128x128 soft elliptical potion liquid glow with brighter top meniscus band.</summary>
    private static ImageTexture BuildLiquidGlowTexture()
    {
        const int size = 128;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float r2 = nx * nx * 1.15f + ny * ny * 1.25f;
                if (r2 > 1.0f)
                    continue;

                float body = MathF.Exp(-r2 * 3.1f) * 0.78f;
                float meniscus = Gauss(ny + 0.34f, 0.13f) * MathF.Exp(-nx * nx * 2.4f) * 0.45f;
                float alpha = Clamp01((body + meniscus) * (1f - SmoothStep(0.65f, 1.0f, r2)));
                if (alpha <= 0.004f)
                    continue;

                int idx = row + x * 4;
                bytes[idx] = 255;
                bytes[idx + 1] = 255;
                bytes[idx + 2] = 255;
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>64x64 crisp 4-point anime diamond sparkle matching Meixu's hat charm.</summary>
    private static ImageTexture BuildDiamondSparkleTexture()
    {
        const int size = 64;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float r = MathF.Sqrt(nx * nx + ny * ny);
                if (r > 0.96f)
                    continue;

                float star = MathF.Exp(-MathF.Abs(nx * ny) * 26f) * MathF.Exp(-r * 2.5f);
                float core = MathF.Exp(-r * r * 18f);
                float alpha = Clamp01(star * 1.15f + core * 0.90f);
                if (alpha <= 0.004f)
                    continue;

                int idx = row + x * 4;
                bytes[idx] = 255;
                bytes[idx + 1] = 255;
                bytes[idx + 2] = 255;
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>96x96 cel-shaded multi-layered anime rose blossom in neutral-light tones for clean tinting.</summary>
    private static ImageTexture BuildAnimeRoseBlossomTexture()
    {
        const int size = 96;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float r = MathF.Sqrt(nx * nx + ny * ny);
                if (r > 0.95f)
                    continue;

                float theta = MathF.Atan2(ny, nx);
                float outerEdge = 0.78f + 0.10f * MathF.Sin(theta * 5f + 0.4f);
                float midEdge = 0.50f + 0.08f * MathF.Sin(theta * 4f - 0.8f);
                float budEdge = 0.30f + 0.03f * MathF.Sin(theta * 3f + 0.2f);

                float outerMask = 1f - SmoothStep(outerEdge - 0.035f, outerEdge + 0.025f, r);
                if (outerMask <= 0.004f)
                    continue;

                // Neutral-light rose base so Modulate yields vivid crimson, rose-pink, and cream-blush cleanly
                bool sunlit = (nx + ny) < 0.05f;
                float cr, cg, cb;
                if (r > midEdge)
                {
                    cr = sunlit ? 0.98f : 0.84f;
                    cg = sunlit ? 0.93f : 0.76f;
                    cb = sunlit ? 0.94f : 0.79f;
                }
                else if (r > budEdge)
                {
                    cr = sunlit ? 0.94f : 0.76f;
                    cg = sunlit ? 0.84f : 0.65f;
                    cb = sunlit ? 0.86f : 0.69f;
                }
                else
                {
                    float swirl = 0.5f + 0.5f * MathF.Sin(theta * 3f + r * 14f);
                    cr = swirl > 0.46f ? 0.90f : 0.68f;
                    cg = swirl > 0.46f ? 0.76f : 0.54f;
                    cb = swirl > 0.46f ? 0.79f : 0.58f;
                }

                // Soft thin dark-plum contour along outer petal rim, layer seams & inner spiral crease
                float outerInk = Gauss(r - outerEdge, 0.028f) * 0.85f;
                float midInk = Gauss(r - midEdge, 0.022f) * 0.72f * outerMask;
                float budInk = Gauss(r - budEdge, 0.018f) * 0.68f * outerMask;
                float spiralCrease = r < budEdge - 0.02f
                    ? Gauss(MathF.Sin(theta * 3f + r * 14f), 0.16f) * 0.46f
                    : 0f;
                float ink = Clamp01(MathF.Max(MathF.Max(outerInk, midInk), MathF.Max(budInk, spiralCrease)));

                // Dark contour color (RGB ~ 0.28, 0.08, 0.14 blended softly so it never looks harsh black)
                cr = Mathf.Lerp(cr, 0.28f, ink * 0.82f);
                cg = Mathf.Lerp(cg, 0.08f, ink * 0.82f);
                cb = Mathf.Lerp(cb, 0.14f, ink * 0.82f);

                int idx = row + x * 4;
                bytes[idx] = (byte)(Clamp01(cr) * 255f + 0.5f);
                bytes[idx + 1] = (byte)(Clamp01(cg) * 255f + 0.5f);
                bytes[idx + 2] = (byte)(Clamp01(cb) * 255f + 0.5f);
                bytes[idx + 3] = (byte)(outerMask * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>64x64 cel-shaded heart-notched rose petal with 2-tone gradient, center vein & thin ink edge.</summary>
    private static ImageTexture BuildAnimeRosePetalTexture()
    {
        const int size = 64;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float curveX = nx - 0.10f * (ny * ny - 0.25f);
                float t = (ny + 0.82f) / 1.64f;
                if (t <= 0f || t >= 1f)
                    continue;

                float halfW = MathF.Sin(MathF.Pow(t, 0.76f) * MathF.PI) * 0.58f;
                float notch = ny < -0.50f ? MathF.Exp(-curveX * curveX * 38f) * 0.19f : 0f;
                float effT = t - notch;
                if (effT <= 0.01f || halfW <= 0.01f)
                    continue;

                float edgeNorm = MathF.Abs(curveX) / halfW;
                if (edgeNorm > 1.08f)
                    continue;

                float mask = (1f - SmoothStep(0.90f, 1.05f, edgeNorm))
                    * SmoothStep(0.01f, 0.09f, effT)
                    * (1f - SmoothStep(0.93f, 1.0f, t));
                if (mask <= 0.004f)
                    continue;

                // 2-tone sunlit tip -> richer base + subtle curved center vein
                float shade = t < 0.52f ? 1.0f : 0.83f;
                float vein = MathF.Exp(-MathF.Pow(curveX / 0.045f, 2f)) * (1f - MathF.Abs(t - 0.5f) * 1.8f) * 0.12f;
                float cr = Clamp01(0.98f * shade + vein);
                float cg = Clamp01(0.90f * shade + vein * 0.8f);
                float cb = Clamp01(0.92f * shade + vein * 0.8f);

                float ink = SmoothStep(0.76f, 0.94f, edgeNorm) * 0.80f;
                cr = Mathf.Lerp(cr, 0.28f, ink);
                cg = Mathf.Lerp(cg, 0.08f, ink);
                cb = Mathf.Lerp(cb, 0.14f, ink);

                int idx = row + x * 4;
                bytes[idx] = (byte)(cr * 255f + 0.5f);
                bytes[idx + 1] = (byte)(cg * 255f + 0.5f);
                bytes[idx + 2] = (byte)(cb * 255f + 0.5f);
                bytes[idx + 3] = (byte)(mask * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>64x64 cel-shaded pointed rose leaf with midrib, side veins & dark-olive thin ink outline.</summary>
    private static ImageTexture BuildAnimeGreenLeafTexture()
    {
        const int size = 64;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                // Gentle graceful leaf curve
                float curveX = nx - 0.14f * (ny * ny - 0.30f);
                float t = (ny + 0.86f) / 1.72f;
                if (t <= 0f || t >= 1f)
                    continue;

                // Pointed teardrop taper at both ends
                float halfW = MathF.Pow(MathF.Sin(t * MathF.PI), 0.86f) * 0.44f;
                if (halfW <= 0.008f)
                    continue;

                float edgeNorm = MathF.Abs(curveX) / halfW;
                if (edgeNorm > 1.08f)
                    continue;

                float mask = (1f - SmoothStep(0.88f, 1.04f, edgeNorm))
                    * SmoothStep(0.0f, 0.06f, t)
                    * (1f - SmoothStep(0.94f, 1.0f, t));
                if (mask <= 0.004f)
                    continue;

                // 2-tone cel shading: sunlit upper-left half vs richer lower-right half
                bool sunlit = curveX < 0f;
                float cr = sunlit ? 0.96f : 0.72f;
                float cg = sunlit ? 1.00f : 0.84f;
                float cb = sunlit ? 0.86f : 0.70f;

                // Pale lime center midrib + 2 subtle angled side veins
                float midrib = Gauss(curveX, 0.028f) * (1f - SmoothStep(0.82f, 0.98f, MathF.Abs(ny)));
                float side1 = Gauss((t - 0.36f) - MathF.Abs(curveX) * 0.78f, 0.020f) * (1f - SmoothStep(0.75f, 0.95f, edgeNorm));
                float side2 = Gauss((t - 0.62f) - MathF.Abs(curveX) * 0.72f, 0.020f) * (1f - SmoothStep(0.75f, 0.95f, edgeNorm));
                float vein = Clamp01(MathF.Max(midrib, MathF.Max(side1, side2) * 0.68f));
                cr = Mathf.Lerp(cr, 1.00f, vein * 0.55f);
                cg = Mathf.Lerp(cg, 1.00f, vein * 0.55f);
                cb = Mathf.Lerp(cb, 0.92f, vein * 0.55f);

                // Delicate dark-olive thin ink outline (#204B24 in tinted space)
                float ink = SmoothStep(0.78f, 0.95f, edgeNorm) * 0.86f;
                cr = Mathf.Lerp(cr, 0.24f, ink);
                cg = Mathf.Lerp(cg, 0.38f, ink);
                cb = Mathf.Lerp(cb, 0.24f, ink);

                int idx = row + x * 4;
                bytes[idx] = (byte)(Clamp01(cr) * 255f + 0.5f);
                bytes[idx + 1] = (byte)(Clamp01(cg) * 255f + 0.5f);
                bytes[idx + 2] = (byte)(Clamp01(cb) * 255f + 0.5f);
                bytes[idx + 3] = (byte)(mask * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>48x48 soft golden-cream sunlit bokeh dot with subtle 4-ray glint.</summary>
    private static ImageTexture BuildSunlitMoteTexture()
    {
        const int size = 48;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float r = MathF.Sqrt(nx * nx + ny * ny);
                if (r > 0.98f)
                    continue;

                float bokeh = MathF.Exp(-r * r * 5.2f) * 0.85f;
                float glint = (MathF.Exp(-MathF.Abs(ny) * 16f) + MathF.Exp(-MathF.Abs(nx) * 16f))
                    * MathF.Exp(-r * 3.8f) * 0.38f;
                float alpha = Clamp01(bokeh + glint);
                if (alpha <= 0.004f)
                    continue;

                int idx = row + x * 4;
                bytes[idx] = 255;
                bytes[idx + 1] = 255;
                bytes[idx + 2] = 255;
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    // ==================== DETERMINISTIC MATH HELPERS ====================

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
    private static float Gauss(float x, float sigma) => MathF.Exp(-(x * x) / (2f * sigma * sigma));

    private static float SmoothStep(float e0, float e1, float x)
    {
        float t = Clamp01((x - e0) / MathF.Max(0.0001f, e1 - e0));
        return t * t * (3f - 2f * t);
    }

    private static Color WithAlpha(Color c, float alpha) => new(c.R, c.G, c.B, Clamp01(alpha));
}
