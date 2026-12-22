using System;
using System.Collections.Generic;
using Godot;
using Meixu.Character;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;

namespace Meixu.Visuals;

/// <summary>
/// Procedural campfire (Rest Site) character animation controller for Meixu (玫叙).
/// Drives seated breathing/sway, pixel-locked blinking (and happy rest smile),
/// independent floating cat familiar bobbing, warm Act-matched campfire rim lighting,
/// and subtle Grimoire sparkles. Zero Harmony, zero custom Godot Node subclasses,
/// deterministic xorshift32 visual PRNG.
/// </summary>
internal static class MeixuRestSiteAnim
{
    public const string AttachmentId = "meixu_rest_site_anim";
    private const string OpenBodyPath = "res://Meixu/images/charui/rest_rig/rest_body_open.png";
    private const string BlinkBodyPath = "res://Meixu/images/charui/rest_rig/rest_body_blink.png";

    private const string CampfireRimShaderCode = """
        shader_type canvas_item;

        uniform vec4 rim_color : source_color = vec4(0.55, 1.0, 0.25, 1.0);
        uniform float glow_strength = 0.22;
        uniform float phase = 0.0;

        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            if (tex.a <= 0.01) {
                COLOR = vec4(0.0);
            } else {
                float flicker = 0.80 + 0.20 * sin(TIME * 4.8 + phase) + 0.09 * sin(TIME * 11.3 + phase * 1.7);
                float side = smoothstep(0.45, 0.92, UV.x);
                float warm_wash = side * glow_strength * flicker;
                float edge_l = texture(TEXTURE, UV + vec2(-TEXTURE_PIXEL_SIZE.x * 2.5, 0.0)).a;
                float rim_mask = side * clamp(tex.a - edge_l * 0.55, 0.0, 1.0);
                vec3 rgb = mix(tex.rgb, rim_color.rgb, clamp(warm_wash * 0.34, 0.0, 0.32));
                rgb += rim_color.rgb * rim_mask * glow_strength * flicker * 0.55;
                COLOR = vec4(clamp(rgb, vec3(0.0), vec3(1.0)), tex.a);
            }
        }
        """;

    private sealed class SparkMote
    {
        public required Sprite2D Sprite;
        public float BaseX;
        public float Age;
        public float Life;
        public float RiseHeight;
        public float DriftX;
        public float MaxScale;
        public float BaseAlpha;
        public float Phase;
        public Color Tint;
    }

    private sealed class RestRigState
    {
        public required NRestSiteCharacter CharacterNode;
        public required ulong PlayerNetId;
        public required Node2D BodyPivot;
        public required Sprite2D BodySprite;
        public required Node2D FamiliarPivot;
        public required Sprite2D LogShadow;
        public required Vector2 FamBasePos;
        public required Vector2 ShadowBaseScale;
        public required List<SparkMote> Sparks;
        public float Phase;
        public float BlinkTimer;
        public float BlinkRemaining;
        public bool PendingDoubleBlink;
        public float SmileTimer;
        public float BoostTimer;
        public bool IsBlinking;
    }

    private static bool _registered;
    private static Shader? _rimShader;
    private static Texture2D? _texOpen;
    private static Texture2D? _texBlink;

    private static NRestSiteRoom? _activeRoom;
    private static readonly List<RestRigState> ActiveRigs = [];
    private static SceneTree? _boundTree;
    private static Action? _tickCallback;
    private static Action<RestSiteOption, bool, ulong>? _optionChosenHandler;
    private static float _elapsed;
    private static uint _seed = 0x52455354u;

    public static void Register()
    {
        if (_registered)
            return;
        _registered = true;

        ModNodeAttachmentRegistry.For(MainFile.ModId)
            .RegisterReadyChild<NRestSiteRoom, Node>(
                AttachmentId,
                _ => new Node(),
                BindRoom,
                new NodeAttachmentOptions
                {
                    Name = "MeixuRestSiteAnimHook",
                    Order = 40,
                    DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName,
                    SetupTiming = NodeAttachmentSetupTiming.AfterAdd,
                });
    }

    private static void BindRoom(NRestSiteRoom room, Node hook)
    {
        if (hook.HasMeta("meixu_rest_anim_bound"))
            return;
        hook.SetMeta("meixu_rest_anim_bound", true);

        hook.TreeExiting += () =>
        {
            if (_activeRoom == room)
                Cleanup();
        };

        Callable.From(() => AttachRigs(room)).CallDeferred();
    }

    private static void AttachRigs(NRestSiteRoom room)
    {
        if (!GodotObject.IsInstanceValid(room) || !room.IsInsideTree())
            return;

        Cleanup();
        EnsureResources();

        _activeRoom = room;
        _elapsed = 0f;

        for (int i = 0; i < room.Characters.Count; i++)
        {
            NRestSiteCharacter c = room.Characters[i];
            if (!GodotObject.IsInstanceValid(c) || c.Player?.Character is not MeixuCharacter)
                continue;

            var rigRoot = c.GetNodeOrNull<Node2D>("ControlRoot/RigRoot");
            var bodyPivot = rigRoot?.GetNodeOrNull<Node2D>("BodyPivot");
            var bodySprite = bodyPivot?.GetNodeOrNull<Sprite2D>("BodySprite");
            var famPivot = rigRoot?.GetNodeOrNull<Node2D>("FamiliarPivot");
            var famSprite = famPivot?.GetNodeOrNull<Sprite2D>("FamiliarSprite");
            var logShadow = rigRoot?.GetNodeOrNull<Sprite2D>("LogShadow");
            var sparkHolder = rigRoot?.GetNodeOrNull<Node2D>("GrimoireSparks");

            if (rigRoot is null || bodyPivot is null || bodySprite is null || famPivot is null || logShadow is null)
                continue;

            Color rimColor = ResolveActFlameColor(c.Player.RunState.Act?.Id.Entry);
            float phase = i * 1.37f;

            if (_rimShader is not null)
            {
                var bodyMat = new ShaderMaterial { Shader = _rimShader };
                bodyMat.SetShaderParameter("rim_color", rimColor);
                bodyMat.SetShaderParameter("glow_strength", 0.22f);
                bodyMat.SetShaderParameter("phase", phase);
                bodySprite.Material = bodyMat;

                if (famSprite is not null)
                {
                    var famMat = new ShaderMaterial { Shader = _rimShader };
                    famMat.SetShaderParameter("rim_color", rimColor);
                    famMat.SetShaderParameter("glow_strength", 0.20f);
                    famMat.SetShaderParameter("phase", phase + 0.8f);
                    famSprite.Material = famMat;
                }
            }

            if (_texOpen is not null)
                bodySprite.Texture = _texOpen;

            var sparks = new List<SparkMote>(7);
            if (sparkHolder is not null)
            {
                Texture2D starTex = MeixuSelectVfx.GetDiamondSparkleTexture();
                Texture2D moteTex = MeixuSelectVfx.GetSunlitMoteTexture();
                CanvasItemMaterial addMat = MeixuSelectVfx.GetAdditiveMaterial();

                for (int s = 0; s < 7; s++)
                {
                    bool isStar = (s % 2) == 0;
                    var sp = new Sprite2D
                    {
                        Texture = isStar ? starTex : moteTex,
                        Material = addMat,
                    };
                    sparkHolder.AddChild(sp);
                    var mote = new SparkMote
                    {
                        Sprite = sp,
                        Tint = isStar
                            ? new Color(1.00f, 0.89f, 0.56f, 1f)
                            : new Color(1.00f, 0.62f, 0.74f, 1f),
                        MaxScale = isStar ? Range(0.24f, 0.40f) : Range(0.26f, 0.44f),
                        BaseAlpha = isStar ? Range(0.55f, 0.85f) : Range(0.38f, 0.62f),
                    };
                    ResetSpark(mote, prewarm: true);
                    sparks.Add(mote);
                }
            }

            ActiveRigs.Add(new RestRigState
            {
                CharacterNode = c,
                PlayerNetId = c.Player.NetId,
                BodyPivot = bodyPivot,
                BodySprite = bodySprite,
                FamiliarPivot = famPivot,
                LogShadow = logShadow,
                FamBasePos = famPivot.Position,
                ShadowBaseScale = logShadow.Scale,
                Sparks = sparks,
                Phase = phase,
                BlinkTimer = Range(2.6f, 4.2f),
            });
        }

        if (ActiveRigs.Count == 0)
        {
            _activeRoom = null;
            return;
        }

        _optionChosenHandler = OnAfterOptionChosen;
        if (RunManager.Instance?.RestSiteSynchronizer is { } sync)
            sync.AfterPlayerOptionChosen += _optionChosenHandler;

        EnsureTickBound();
    }

    private static void OnAfterOptionChosen(RestSiteOption option, bool succeeded, ulong playerNetId)
    {
        if (!succeeded)
            return;

        string id = option.OptionId ?? string.Empty;
        bool isHeal = id.Contains("HEAL", StringComparison.OrdinalIgnoreCase)
            || id.Contains("REST", StringComparison.OrdinalIgnoreCase);

        foreach (var rig in ActiveRigs)
        {
            if (rig.PlayerNetId != playerNetId)
                continue;

            rig.BoostTimer = 1.6f;
            if (isHeal)
                rig.SmileTimer = 1.5f;
        }
    }

    private static void Step()
    {
        if (_activeRoom is null
            || !GodotObject.IsInstanceValid(_activeRoom)
            || !_activeRoom.IsInsideTree()
            || NRestSiteRoom.Instance is null)
        {
            Cleanup();
            return;
        }

        float dt = _boundTree is not null && GodotObject.IsInstanceValid(_boundTree)
            ? (float)Math.Clamp(_boundTree.Root.GetProcessDeltaTime(), 0.001, 0.05)
            : 1f / 60f;
        _elapsed += dt;

        for (int i = ActiveRigs.Count - 1; i >= 0; i--)
        {
            var rig = ActiveRigs[i];
            if (!GodotObject.IsInstanceValid(rig.CharacterNode)
                || !GodotObject.IsInstanceValid(rig.BodyPivot)
                || !GodotObject.IsInstanceValid(rig.BodySprite)
                || !GodotObject.IsInstanceValid(rig.FamiliarPivot))
            {
                ActiveRigs.RemoveAt(i);
                continue;
            }

            // 1. Gentle seated breathing & cozy sway (period 3.4s)
            float u = _elapsed * (MathF.Tau / 3.4f) + rig.Phase;
            float breath = MathF.Sin(u);
            float sway = MathF.Sin(u - 0.45f);
            rig.BodyPivot.Scale = new Vector2(1f + 0.018f * breath, 1f - 0.022f * breath);
            rig.BodyPivot.Rotation = 0.020f * sway;
            rig.LogShadow.Scale = new Vector2(
                rig.ShadowBaseScale.X * (1f + 0.016f * breath),
                rig.ShadowBaseScale.Y);

            // 2. Natural blinking & happy rest smile
            bool wantClosed;
            if (rig.SmileTimer > 0f)
            {
                rig.SmileTimer = MathF.Max(0f, rig.SmileTimer - dt);
                wantClosed = true;
            }
            else if (rig.BlinkRemaining > 0f)
            {
                rig.BlinkRemaining -= dt;
                wantClosed = true;
                if (rig.BlinkRemaining <= 0f)
                {
                    if (rig.PendingDoubleBlink)
                    {
                        rig.PendingDoubleBlink = false;
                        rig.BlinkTimer = 0.14f;
                    }
                    else
                    {
                        rig.BlinkTimer = Range(3.2f, 4.6f);
                    }
                }
            }
            else
            {
                wantClosed = false;
                rig.BlinkTimer -= dt;
                if (rig.BlinkTimer <= 0f)
                {
                    rig.BlinkRemaining = 0.15f;
                    rig.PendingDoubleBlink = NextFloat() < 0.22f;
                }
            }

            if (wantClosed != rig.IsBlinking)
            {
                rig.IsBlinking = wantClosed;
                Texture2D? target = wantClosed ? _texBlink : _texOpen;
                if (target is not null)
                    rig.BodySprite.Texture = target;
            }

            // 3. Independent floating cat familiar bobbing (period 2.9s)
            float fu = _elapsed * (MathF.Tau / 2.9f) + rig.Phase * 1.4f;
            float bobY = MathF.Sin(fu) * 11f;
            float bobX = MathF.Sin(fu * 0.5f + 0.7f) * 5f;
            float tilt = MathF.Sin(fu - 0.6f) * (5.5f * MathF.PI / 180f);
            rig.FamiliarPivot.Position = rig.FamBasePos + new Vector2(bobX, bobY);
            rig.FamiliarPivot.Rotation = tilt;

            // 4. Rising subtle Grimoire sparkles (boosted briefly when choosing Rest/Smith)
            float boost = 1f;
            if (rig.BoostTimer > 0f)
            {
                rig.BoostTimer = MathF.Max(0f, rig.BoostTimer - dt);
                boost = 1f + 0.85f * (rig.BoostTimer / 1.6f);
            }

            foreach (var sp in rig.Sparks)
            {
                if (!GodotObject.IsInstanceValid(sp.Sprite))
                    continue;

                sp.Age += dt * (boost > 1.1f ? 1.5f : 1.0f);
                if (sp.Age >= sp.Life)
                    ResetSpark(sp, prewarm: false);

                float t = Clamp01(sp.Age / sp.Life);
                float x = sp.BaseX + sp.DriftX * t + MathF.Sin(_elapsed * 2.1f + sp.Phase) * 6f;
                float y = -sp.RiseHeight * t;
                float env = SmoothStep(0f, 0.22f, t) * (1f - SmoothStep(0.68f, 1.0f, t));
                float tw = 0.60f + 0.40f * MathF.Sin(_elapsed * 6.5f + sp.Phase);

                sp.Sprite.Position = new Vector2(x, y);
                sp.Sprite.Scale = Vector2.One * (sp.MaxScale * (0.55f + 0.45f * env) * (boost > 1.1f ? 1.18f : 1.0f));
                sp.Sprite.Modulate = new Color(sp.Tint.R, sp.Tint.G, sp.Tint.B, Clamp01(sp.BaseAlpha * env * tw * boost));
            }
        }

        if (ActiveRigs.Count == 0)
            Cleanup();
    }

    private static void ResetSpark(SparkMote sp, bool prewarm)
    {
        sp.BaseX = Range(-38f, 38f);
        sp.Life = Range(1.9f, 3.4f);
        sp.Age = prewarm ? Range(0f, sp.Life * 0.92f) : 0f;
        sp.RiseHeight = Range(42f, 96f);
        sp.DriftX = Range(-12f, 18f);
        sp.Phase = Range(0f, MathF.Tau);
    }

    private static void Cleanup()
    {
        if (_optionChosenHandler is not null && RunManager.Instance?.RestSiteSynchronizer is { } sync)
        {
            sync.AfterPlayerOptionChosen -= _optionChosenHandler;
        }
        _optionChosenHandler = null;
        ActiveRigs.Clear();
        _activeRoom = null;
        UnbindTick();
    }

    private static void EnsureResources()
    {
        _rimShader ??= new Shader { Code = CampfireRimShaderCode };
        if (_texOpen is null && ResourceLoader.Exists(OpenBodyPath))
            _texOpen = ResourceLoader.Load<Texture2D>(OpenBodyPath);
        if (_texBlink is null && ResourceLoader.Exists(BlinkBodyPath))
            _texBlink = ResourceLoader.Load<Texture2D>(BlinkBodyPath);
    }

    private static Color ResolveActFlameColor(string? actEntry)
    {
        string id = actEntry?.ToUpperInvariant() ?? string.Empty;
        if (id.Contains("OVERGROWTH", StringComparison.Ordinal))
            return new Color(0.55f, 1.00f, 0.25f, 1f);
        if (id.Contains("UNDERDOCKS", StringComparison.Ordinal))
            return new Color(0.32f, 0.88f, 0.96f, 1f);
        if (id.Contains("HIVE", StringComparison.Ordinal))
            return new Color(1.00f, 0.56f, 0.14f, 1f);
        if (id.Contains("GLORY", StringComparison.Ordinal))
            return new Color(0.28f, 0.78f, 1.00f, 1f);
        return new Color(1.00f, 0.68f, 0.28f, 1f);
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
