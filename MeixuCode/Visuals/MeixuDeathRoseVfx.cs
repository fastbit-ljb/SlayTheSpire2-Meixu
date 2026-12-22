using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace Meixu.Visuals;

/// <summary>
/// Poetic death VFX for Meixu (玫叙): her body organically dissolves along a glowing
/// crimson-rose-gold frontier into ~92 fluttering rose petals, full rose blossoms, and
/// golden stardust that tumble through the air and settle permanently on the battlefield floor.
/// Works seamlessly for both the V3 Spine skeleton and the classic Chibi sprite,
/// and cleanly reverses if Meixu is revived in multiplayer.
/// Zero Harmony, zero reflection, zero custom Godot Node subclasses, ZIndex = 0, deterministic PRNG.
/// </summary>
internal static class MeixuDeathRoseVfx
{
    private const string DissolveShaderCode = """
        shader_type canvas_item;

        uniform float dissolve : hint_range(0.0, 1.0) = 0.0;
        uniform vec2 char_uv_center = vec2(0.28, 0.62);
        uniform vec2 char_uv_size = vec2(0.18, 0.34);
        uniform vec4 edge_color : source_color = vec4(0.96, 0.22, 0.44, 1.0);
        uniform vec4 core_color : source_color = vec4(1.0, 0.88, 0.64, 1.0);

        float hash21(vec2 p) {
            p = fract(p * vec2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return fract(p.x * p.y);
        }

        float noise2(vec2 p) {
            vec2 i = floor(p);
            vec2 f = fract(p);
            vec2 u = f * f * (3.0 - 2.0 * f);
            float a = hash21(i);
            float b = hash21(i + vec2(1.0, 0.0));
            float c = hash21(i + vec2(0.0, 1.0));
            float d = hash21(i + vec2(1.0, 1.0));
            return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
        }

        float fbm(vec2 p) {
            float v = 0.0;
            float amp = 0.55;
            for (int i = 0; i < 4; i++) {
                v += amp * noise2(p);
                p = p * 2.07 + vec2(17.1, 31.7);
                amp *= 0.5;
            }
            return v;
        }

        void fragment() {
            vec4 base = texture(TEXTURE, UV) * COLOR;
            if (base.a <= 0.01) {
                COLOR = vec4(0.0);
            } else {
                vec2 rel = (SCREEN_UV - char_uv_center) / max(char_uv_size, vec2(0.02));
                float n = fbm(rel * 7.2 + vec2(1.7, 3.3));
                // Sweep organically from outer edges & lower hem upward through torso to hat
                float vertical_bias = clamp(0.55 - rel.y * 0.75, 0.0, 1.0) * 0.28;
                float radial_bias = clamp(1.0 - length(rel) * 0.85, 0.0, 1.0) * 0.20;
                float field = clamp((n - 0.16) * 0.78 + vertical_bias + radial_bias, 0.0, 1.0);

                float cutoff = dissolve * 1.16 - 0.04;
                float edge_w = 0.16;

                if (field < cutoff) {
                    COLOR = vec4(0.0);
                } else if (field < cutoff + edge_w && dissolve > 0.01) {
                    float et = (field - cutoff) / edge_w;
                    vec3 glow = mix(core_color.rgb, edge_color.rgb, smoothstep(0.0, 0.70, et));
                    float rim_mix = 1.0 - smoothstep(0.22, 1.0, et);
                    vec3 out_rgb = mix(base.rgb, glow * 1.35, rim_mix);
                    float edge_alpha = smoothstep(0.0, 0.16, et);
                    COLOR = vec4(clamp(out_rgb, vec3(0.0), vec3(1.6)), base.a * edge_alpha);
                } else {
                    // Subtle warm crimson blush wash across remaining silhouette
                    vec3 blush = mix(base.rgb, vec3(1.0, 0.50, 0.64), dissolve * 0.36);
                    COLOR = vec4(blush, base.a);
                }
            }
        }
        """;

    private sealed class FallingPetal
    {
        public required Sprite2D Sprite;
        public Vector2 Pos;
        public Vector2 Vel;
        public float SpawnDelay;
        public float Age;
        public float GroundY;
        public float Gravity;
        public float FlutterAmp;
        public float FlutterFreq;
        public float FlutterPhase;
        public float TumbleSpeed;
        public float TumblePhase;
        public float SpinSpeed;
        public float Rotation;
        public float BaseScale;
        public float LandSquash;
        public float LandRotation;
        public Color Tint;
        public bool Spawned;
        public bool Landed;
        public float LandAge;
    }

    private sealed class EmberMote
    {
        public required Sprite2D Sprite;
        public float BaseX;
        public float BaseY;
        public float Age;
        public float Life;
        public float RiseHeight;
        public float DriftX;
        public float MaxScale;
        public float Phase;
        public Color Tint;
    }

    private sealed class ActiveDeathEffect
    {
        public required NCreature CreatureNode;
        public required Node2D BodyNode;
        public required Node2D FxRoot;
        public required Sprite2D GroundRing;
        public required Sprite2D GroundGlow;
        public required ShaderMaterial DissolveMat;
        public Material? SavedMaterial;
        public bool IsSpineBody;
        public required List<FallingPetal> Petals;
        public required List<EmberMote> Embers;
        public float Elapsed;
        public bool BodyHidden;
        public bool Reversing;
        public float ReverseElapsed;
    }

    private static Shader? _dissolveShader;
    private static readonly List<ActiveDeathEffect> Active = [];
    private static SceneTree? _boundTree;
    private static Action? _tickCallback;
    private static uint _seed = 0x4D584445u;

    private static readonly Color[] PetalPalette =
    [
        new(0.76f, 0.10f, 0.24f, 1f), // velvety dark wine-crimson
        new(0.92f, 0.16f, 0.32f, 1f), // deep crimson rose
        new(0.98f, 0.26f, 0.44f, 1f), // vivid scarlet-rose
        new(1.00f, 0.48f, 0.62f, 1f), // soft rose-blush
        new(1.00f, 0.76f, 0.82f, 1f), // pale sakura-pink
        new(1.00f, 0.94f, 0.95f, 1f), // ivory-white rose petal
    ];

    internal static bool IsActiveOn(NCreature creatureNode)
    {
        for (int i = 0; i < Active.Count; i++)
        {
            if (Active[i].CreatureNode == creatureNode)
                return true;
        }
        return false;
    }

    internal static int CountLandedPetals(NCreature creatureNode)
    {
        for (int i = 0; i < Active.Count; i++)
        {
            if (Active[i].CreatureNode != creatureNode)
                continue;
            int landed = 0;
            foreach (var p in Active[i].Petals)
            {
                if (p.Landed)
                    landed++;
            }
            return landed;
        }
        return 0;
    }

    public static void Play(NCreature creatureNode, bool instantSettled = false)
    {
        if (!GodotObject.IsInstanceValid(creatureNode) || !creatureNode.IsInsideTree())
            return;

        // Clear any previous death VFX on this creature cleanly before starting fresh
        CancelAndRestore(creatureNode, immediate: true);

        var visuals = creatureNode.Visuals;
        var body = visuals?.Body;
        if (visuals is null || body is null || !GodotObject.IsInstanceValid(body))
            return;

        _dissolveShader ??= new Shader { Code = DissolveShaderCode };
        MeixuVfxTextures.EnsureBuilt();

        var fxRoot = new Node2D
        {
            Name = "MeixuDeathRoseVfx",
            ZIndex = 0,
            Position = Vector2.Zero,
        };
        creatureNode.AddChild(fxRoot);

        // Compute SCREEN_UV center & size of Meixu's silhouette for cohesive multi-part dissolve
        Rect2 vpRect = creatureNode.GetViewportRect();
        Vector2 vpSize = vpRect.Size.X > 10f && vpRect.Size.Y > 10f ? vpRect.Size : new Vector2(1920f, 1080f);
        Vector2 centerWorld = visuals.VfxSpawnPosition is { } cp && GodotObject.IsInstanceValid(cp)
            ? cp.GlobalPosition
            : creatureNode.GlobalPosition + new Vector2(0f, -155f);
        Vector2 centerScreen = creatureNode.GetViewport().GetCanvasTransform() * centerWorld;
        Vector2 centerUv = new(
            Math.Clamp(centerScreen.X / vpSize.X, 0.05f, 0.95f),
            Math.Clamp(centerScreen.Y / vpSize.Y, 0.05f, 0.95f));
        Vector2 sizeUv = new(300f / vpSize.X, 390f / vpSize.Y);

        var dissolveMat = new ShaderMaterial { Shader = _dissolveShader };
        dissolveMat.SetShaderParameter("dissolve", instantSettled ? 1.0f : 0.0f);
        dissolveMat.SetShaderParameter("char_uv_center", centerUv);
        dissolveMat.SetShaderParameter("char_uv_size", sizeUv);
        dissolveMat.SetShaderParameter("edge_color", new Color(0.96f, 0.22f, 0.44f, 1f));
        dissolveMat.SetShaderParameter("core_color", new Color(1.00f, 0.88f, 0.64f, 1f));

        bool isSpine = visuals.HasSpineAnimation && visuals.SpineBody is not null;
        Material? savedMat = null;
        if (isSpine)
        {
            savedMat = visuals.SpineBody!.GetNormalMaterial();
            visuals.SpineBody.SetNormalMaterial(dissolveMat);
        }
        else if (body is CanvasItem ci)
        {
            savedMat = ci.Material;
            ci.Material = dissolveMat;
        }

        // Ground perspective rose pentagram ring (briefly blooms on death, then fades out)
        var ringHolder = new Node2D
        {
            Name = "GroundRingSquash",
            Position = new Vector2(0f, -12f),
            Scale = new Vector2(1.26f, 0.34f),
        };
        fxRoot.AddChild(ringHolder);

        var groundRing = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuSelectVfx.GetAdditiveMaterial(),
            Scale = Vector2.One * 0.45f,
            Modulate = new Color(0.98f, 0.32f, 0.50f, 0f),
        };
        ringHolder.AddChild(groundRing);

        // Soft grounding shadow + subtle crimson reflection right where Meixu's feet stood (above HP bar)
        var groundShadow = new Sprite2D
        {
            Texture = MeixuSelectVfx.GetSunlitMoteTexture(),
            Position = new Vector2(0f, -12f),
            Scale = new Vector2(16.0f, 3.0f),
            Modulate = new Color(0.08f, 0.02f, 0.05f, instantSettled ? 0.34f : 0.26f),
        };
        fxRoot.AddChild(groundShadow);

        var groundGlow = new Sprite2D
        {
            Texture = MeixuSelectVfx.GetSunlitMoteTexture(),
            Material = MeixuSelectVfx.GetAdditiveMaterial(),
            Position = new Vector2(0f, -12f),
            Scale = new Vector2(15.5f, 3.4f),
            Modulate = new Color(0.88f, 0.20f, 0.38f, instantSettled ? 0.14f : 0f),
        };
        fxRoot.AddChild(groundGlow);

        // Build 96 delicate individual rose petals + 6 small accent rose blossoms (total 102)
        // scattering organically across the battlefield floor cleanly above the HP bar.
        var petalTex = MeixuSelectVfx.GetRosePetalTexture();
        var blossomTex = MeixuSelectVfx.GetRoseBlossomTexture();
        var petals = new List<FallingPetal>(102);

        const int petalCount = 96;
        const int blossomCount = 6;
        int totalPetals = petalCount + blossomCount;

        for (int i = 0; i < totalPetals; i++)
        {
            bool isBlossom = i >= petalCount;
            // Stratified spawn height across silhouette (feet y=-20 to witch hat y=-325)
            float hNorm = (float)i / totalPetals;
            float spawnY = Mathf.Lerp(-24f, -325f, (hNorm * 0.72f + NextFloat() * 0.28f));
            // Narrower width near hat tip, fuller width across cape/dress
            float halfW = spawnY < -240f ? 66f : (spawnY < -120f ? 96f : 110f);
            float spawnX = Range(-halfW, halfW);

            // Wide, natural perspective landing ellipse centered at feet (y=-14, stays above HP bar!)
            // ~25% of single petals drift further outward as wind-scattered stray petals
            bool strayPetal = !isBlossom && (i % 4 == 0);
            float landAngle = NextFloat() * MathF.Tau;
            float u = NextFloat();
            float landDist = strayPetal ? (0.68f + 0.52f * MathF.Sqrt(u)) : MathF.Sqrt(u);
            float radiusX = isBlossom ? 86f : 185f;
            float radiusY = isBlossom ? 14f : 21f;
            float groundX = MathF.Cos(landAngle) * radiusX * landDist + (strayPetal ? Range(8f, 36f) : 0f);
            float groundY = -14f + MathF.Sin(landAngle) * radiusY * landDist;

            // Sync spawn delay tightly with the faster dissolve wave (0.06s .. 0.68s)
            float heightRatio = Math.Clamp((-spawnY - 20f) / 305f, 0f, 1f);
            float delay = 0.06f + heightRatio * 0.30f + NextFloat() * 0.32f;
            float baseScale = isBlossom
                ? Range(0.22f, 0.34f)
                : (strayPetal ? Range(0.20f, 0.38f) : Range(0.24f, 0.48f));
            Color tint = isBlossom
                ? (NextFloat() < 0.75f ? PetalPalette[1] : PetalPalette[5])
                : PetalPalette[(int)(NextUInt() % (uint)PetalPalette.Length)];

            var sp = new Sprite2D
            {
                Texture = isBlossom ? blossomTex : petalTex,
                TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
                Position = instantSettled ? new Vector2(groundX, groundY) : new Vector2(spawnX, spawnY),
                Rotation = Range(0f, MathF.Tau),
                Scale = instantSettled
                    ? new Vector2(baseScale, baseScale * (isBlossom ? 0.54f : 0.42f))
                    : Vector2.Zero,
                Modulate = instantSettled ? new Color(tint.R, tint.G, tint.B, 0.94f) : new Color(tint.R, tint.G, tint.B, 0f),
            };
            fxRoot.AddChild(sp);

            // Gentle wind drift aiming broadly toward each petal's ground resting zone
            float estFallTime = MathF.Max(0.70f, MathF.Sqrt(MathF.Max(30f, groundY - spawnY) / 205f) * 1.35f);
            float vx = (groundX - spawnX) / estFallTime + Range(-32f, 44f);
            float vy = Range(-72f, -10f);

            petals.Add(new FallingPetal
            {
                Sprite = sp,
                Pos = instantSettled ? new Vector2(groundX, groundY) : new Vector2(spawnX, spawnY),
                Vel = new Vector2(vx, vy),
                SpawnDelay = delay,
                Age = instantSettled ? 2f : 0f,
                GroundY = groundY,
                Gravity = isBlossom ? Range(240f, 300f) : Range(185f, 275f),
                FlutterAmp = isBlossom ? Range(10f, 20f) : Range(30f, 64f),
                FlutterFreq = Range(3.4f, 6.4f),
                FlutterPhase = Range(0f, MathF.Tau),
                TumbleSpeed = isBlossom ? Range(1.4f, 2.6f) : Range(3.8f, 7.2f),
                TumblePhase = Range(0f, MathF.Tau),
                SpinSpeed = Range(-4.2f, 4.2f),
                Rotation = sp.Rotation,
                BaseScale = baseScale,
                LandSquash = isBlossom ? Range(0.48f, 0.58f) : Range(0.36f, 0.48f),
                LandRotation = Range(-0.38f, 0.38f) + (NextFloat() < 0.5f ? 0f : MathF.PI),
                Tint = tint,
                Spawned = instantSettled,
                Landed = instantSettled,
                LandAge = instantSettled ? 1f : 0f,
            });
        }

        // 24 subtle rising golden-rose embers drifting upward from the fallen petal bed
        var moteTex = MeixuVfxTextures.FourPointStar;
        var embers = new List<EmberMote>(24);
        for (int i = 0; i < 24; i++)
        {
            float bx = Range(-125f, 125f);
            float by = Range(-10f, 18f);
            Color eTint = (i & 1) == 0
                ? new Color(1.00f, 0.88f, 0.55f, 1f)
                : new Color(1.00f, 0.56f, 0.72f, 1f);
            var sp = new Sprite2D
            {
                Texture = moteTex,
                Material = MeixuSelectVfx.GetAdditiveMaterial(),
                Position = new Vector2(bx, by),
                Scale = Vector2.Zero,
                Modulate = new Color(eTint.R, eTint.G, eTint.B, 0f),
            };
            fxRoot.AddChild(sp);

            float life = Range(1.8f, 3.4f);
            embers.Add(new EmberMote
            {
                Sprite = sp,
                BaseX = bx,
                BaseY = by,
                Life = life,
                Age = Range(0f, life),
                RiseHeight = Range(75f, 185f),
                DriftX = Range(-24f, 24f),
                MaxScale = Range(0.14f, 0.30f),
                Phase = Range(0f, MathF.Tau),
                Tint = eTint,
            });
        }

        if (instantSettled)
            body.Visible = false;

        var effect = new ActiveDeathEffect
        {
            CreatureNode = creatureNode,
            BodyNode = body,
            FxRoot = fxRoot,
            GroundRing = groundRing,
            GroundGlow = groundGlow,
            DissolveMat = dissolveMat,
            SavedMaterial = savedMat,
            IsSpineBody = isSpine,
            Petals = petals,
            Embers = embers,
            Elapsed = instantSettled ? 3.0f : 0f,
            BodyHidden = instantSettled,
        };
        Active.Add(effect);

        creatureNode.TreeExiting += () => CancelAndRestore(creatureNode, immediate: true);
        EnsureTickBound(creatureNode);
    }

    public static void ReverseForRevive(NCreature creatureNode)
    {
        for (int i = 0; i < Active.Count; i++)
        {
            var fx = Active[i];
            if (fx.CreatureNode != creatureNode)
                continue;

            fx.Reversing = true;
            fx.ReverseElapsed = 0f;
            if (GodotObject.IsInstanceValid(fx.BodyNode))
                fx.BodyNode.Visible = true;
            fx.BodyHidden = false;
            return;
        }
    }

    public static void CancelAndRestore(NCreature creatureNode, bool immediate = true)
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            var fx = Active[i];
            if (fx.CreatureNode != creatureNode)
                continue;
            if (!immediate)
            {
                ReverseForRevive(creatureNode);
                return;
            }
            RestoreBodyAndDispose(fx);
            Active.RemoveAt(i);
        }

        if (Active.Count == 0)
            UnbindTick();
    }

    private static void RestoreBodyAndDispose(ActiveDeathEffect fx)
    {
        if (GodotObject.IsInstanceValid(fx.CreatureNode) && GodotObject.IsInstanceValid(fx.BodyNode))
        {
            fx.BodyNode.Visible = true;
            if (fx.IsSpineBody && fx.CreatureNode.Visuals?.SpineBody is { } sb)
            {
                sb.SetNormalMaterial(fx.SavedMaterial!);
            }
            else if (fx.BodyNode is CanvasItem ci)
            {
                ci.Material = fx.SavedMaterial;
            }
        }

        if (GodotObject.IsInstanceValid(fx.FxRoot))
            fx.FxRoot.QueueFree();
    }

    private static void EnsureTickBound(Node host)
    {
        if (_boundTree is not null && GodotObject.IsInstanceValid(_boundTree) && _tickCallback is not null)
            return;
        if (host.GetTree() is not { } tree)
            return;
        _boundTree = tree;
        _tickCallback = StepAll;
        tree.ProcessFrame += _tickCallback;
    }

    private static void UnbindTick()
    {
        if (_boundTree is not null && _tickCallback is not null && GodotObject.IsInstanceValid(_boundTree))
            _boundTree.ProcessFrame -= _tickCallback;
        _boundTree = null;
        _tickCallback = null;
    }

    private static void StepAll()
    {
        if (Active.Count == 0)
        {
            UnbindTick();
            return;
        }

        float dt = _boundTree is not null && GodotObject.IsInstanceValid(_boundTree)
            ? (float)Math.Clamp(_boundTree.Root.GetProcessDeltaTime(), 0.001, 0.05)
            : 1f / 60f;

        for (int i = Active.Count - 1; i >= 0; i--)
        {
            var fx = Active[i];
            if (!GodotObject.IsInstanceValid(fx.CreatureNode)
                || !GodotObject.IsInstanceValid(fx.FxRoot)
                || !fx.CreatureNode.IsInsideTree())
            {
                RestoreBodyAndDispose(fx);
                Active.RemoveAt(i);
                continue;
            }

            if (fx.Reversing)
            {
                if (StepReverse(fx, dt))
                {
                    RestoreBodyAndDispose(fx);
                    Active.RemoveAt(i);
                }
                continue;
            }

            StepDeath(fx, dt);
        }

        if (Active.Count == 0)
            UnbindTick();
    }

    private static void StepDeath(ActiveDeathEffect fx, float dt)
    {
        fx.Elapsed += dt;
        float t = fx.Elapsed;

        // 1. Dissolve body organically between 0.08s and 1.04s
        const float dissolveStart = 0.08f;
        const float dissolveDur = 0.96f;
        float d = Math.Clamp((t - dissolveStart) / dissolveDur, 0f, 1f);
        float dEase = d * d * (3f - 2f * d);
        if (!fx.BodyHidden)
            UpdateDissolveCenter(fx);
        fx.DissolveMat.SetShaderParameter("dissolve", dEase);

        if (d >= 1f && !fx.BodyHidden && GodotObject.IsInstanceValid(fx.BodyNode))
        {
            fx.BodyNode.Visible = false;
            fx.BodyHidden = true;
        }

        // 2. Ground rose magic ring blooms on death (0.0s .. 1.35s) and fades into a soft crimson bed glow
        if (GodotObject.IsInstanceValid(fx.GroundRing))
        {
            float rt = Math.Clamp(t / 1.35f, 0f, 1f);
            float ringAlpha = rt < 0.25f
                ? (rt / 0.25f) * 0.72f
                : (1f - SmoothStep(0.25f, 1.0f, rt)) * 0.72f;
            fx.GroundRing.Rotation += dt * 1.45f;
            fx.GroundRing.Scale = Vector2.One * Mathf.Lerp(0.45f, 1.32f, 1f - MathF.Pow(1f - rt, 3f));
            fx.GroundRing.Modulate = new Color(0.98f, 0.30f, 0.48f, ringAlpha);
        }

        if (GodotObject.IsInstanceValid(fx.GroundGlow))
        {
            float gIn = SmoothStep(0.25f, 1.15f, t);
            float pulse = 0.88f + 0.12f * MathF.Sin(t * 2.1f);
            fx.GroundGlow.Modulate = new Color(0.88f, 0.20f, 0.38f, 0.18f * gIn * pulse);
        }

        // 3. Step all 92 falling & ground-settling rose petals/blossoms
        foreach (var p in fx.Petals)
        {
            if (!GodotObject.IsInstanceValid(p.Sprite))
                continue;

            if (!p.Spawned)
            {
                if (t < p.SpawnDelay)
                    continue;
                p.Spawned = true;
                p.Age = 0f;
            }

            p.Age += dt;

            if (!p.Landed)
            {
                // Air drag + gentle breeze + sinusoidal flutter + gravity
                float damp = MathF.Exp(-dt * 1.65f);
                p.Vel.X *= damp;
                p.Vel.Y = MathF.Min(p.Vel.Y + p.Gravity * dt, 235f);

                float flutterX = MathF.Sin(p.Age * p.FlutterFreq + p.FlutterPhase) * p.FlutterAmp;
                p.Pos.X += (p.Vel.X + flutterX) * dt;
                p.Pos.Y += p.Vel.Y * dt;
                p.Rotation += p.SpinSpeed * dt;

                // Pop-in scale during first 0.14s, 3D tumbling perspective while airborne
                float pop = SmoothStep(0f, 0.14f, p.Age);
                float tumble = 0.32f + 0.68f * MathF.Abs(MathF.Cos(p.Age * p.TumbleSpeed + p.TumblePhase));
                p.Sprite.Position = p.Pos;
                p.Sprite.Rotation = p.Rotation;
                p.Sprite.Scale = new Vector2(p.BaseScale * pop, p.BaseScale * pop * tumble);
                p.Sprite.Modulate = new Color(p.Tint.R, p.Tint.G, p.Tint.B, pop * 0.96f);

                if (p.Pos.Y >= p.GroundY && p.Vel.Y > 0f)
                {
                    p.Pos.Y = p.GroundY;
                    p.Landed = true;
                    p.LandAge = 0f;
                    p.Sprite.Position = p.Pos;
                }
            }
            else if (p.LandAge < 0.28f)
            {
                // Soft settling cushion onto the battlefield floor (perspective-foreshortened repose)
                p.LandAge += dt;
                float lt = Math.Clamp(p.LandAge / 0.28f, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - lt, 3f);
                float sy = Mathf.Lerp(p.BaseScale * 0.72f, p.BaseScale * p.LandSquash, ease);
                float rot = Mathf.LerpAngle(p.Rotation, p.LandRotation, ease);
                p.Sprite.Position = new Vector2(p.Pos.X, p.GroundY - MathF.Sin(lt * MathF.PI) * 3.5f * (1f - lt));
                p.Sprite.Rotation = rot;
                p.Sprite.Scale = new Vector2(p.BaseScale, sy);
                p.Sprite.Modulate = new Color(p.Tint.R, p.Tint.G, p.Tint.B, 0.94f);
            }
        }

        // 4. Gentle floating stardust embers rising from the fallen petals
        float emberGate = SmoothStep(0.30f, 1.0f, t);
        foreach (var e in fx.Embers)
        {
            if (!GodotObject.IsInstanceValid(e.Sprite))
                continue;
            e.Age += dt;
            if (e.Age >= e.Life)
                e.Age -= e.Life;

            float et = e.Age / e.Life;
            float env = SmoothStep(0f, 0.20f, et) * (1f - SmoothStep(0.65f, 1f, et));
            float tw = 0.60f + 0.40f * MathF.Sin(t * 5.2f + e.Phase);
            e.Sprite.Position = new Vector2(
                e.BaseX + e.DriftX * et + MathF.Sin(t * 2.3f + e.Phase) * 8f,
                e.BaseY - e.RiseHeight * et);
            e.Sprite.Scale = Vector2.One * (e.MaxScale * (0.55f + 0.45f * env));
            e.Sprite.Modulate = new Color(e.Tint.R, e.Tint.G, e.Tint.B, 0.72f * env * tw * emberGate);
        }
    }

    private static bool StepReverse(ActiveDeathEffect fx, float dt)
    {
        fx.ReverseElapsed += dt;
        const float dur = 0.55f;
        float rt = Math.Clamp(fx.ReverseElapsed / dur, 0f, 1f);
        UpdateDissolveCenter(fx);
        fx.DissolveMat.SetShaderParameter("dissolve", 1f - rt);

        foreach (var p in fx.Petals)
        {
            if (!GodotObject.IsInstanceValid(p.Sprite))
                continue;
            p.Pos = p.Pos.Lerp(new Vector2(0f, -150f), dt * 6.5f);
            p.Sprite.Position = p.Pos;
            p.Sprite.Rotation += dt * 7.5f;
            p.Sprite.Modulate = new Color(p.Tint.R, p.Tint.G, p.Tint.B, (1f - rt) * 0.90f);
        }

        foreach (var e in fx.Embers)
        {
            if (GodotObject.IsInstanceValid(e.Sprite))
                e.Sprite.Modulate = new Color(e.Tint.R, e.Tint.G, e.Tint.B, (1f - rt) * 0.6f);
        }

        if (GodotObject.IsInstanceValid(fx.GroundGlow))
            fx.GroundGlow.Modulate = new Color(0.88f, 0.20f, 0.38f, (1f - rt) * 0.18f);

        return rt >= 1f;
    }

    private static void UpdateDissolveCenter(ActiveDeathEffect fx)
    {
        if (!GodotObject.IsInstanceValid(fx.CreatureNode) || !fx.CreatureNode.IsInsideTree())
            return;
        Rect2 vpRect = fx.CreatureNode.GetViewportRect();
        Vector2 vpSize = vpRect.Size.X > 10f && vpRect.Size.Y > 10f ? vpRect.Size : new Vector2(1920f, 1080f);
        var visuals = fx.CreatureNode.Visuals;
        Vector2 centerWorld = visuals?.VfxSpawnPosition is { } cp && GodotObject.IsInstanceValid(cp)
            ? cp.GlobalPosition
            : fx.CreatureNode.GlobalPosition + new Vector2(0f, -155f);
        Vector2 centerScreen = fx.CreatureNode.GetViewport().GetCanvasTransform() * centerWorld;
        Vector2 centerUv = new(
            Math.Clamp(centerScreen.X / vpSize.X, 0.05f, 0.95f),
            Math.Clamp(centerScreen.Y / vpSize.Y, 0.05f, 0.95f));
        fx.DissolveMat.SetShaderParameter("char_uv_center", centerUv);
    }

    private static float SmoothStep(float e0, float e1, float x)
    {
        float u = Math.Clamp((x - e0) / MathF.Max(0.0001f, e1 - e0), 0f, 1f);
        return u * u * (3f - 2f * u);
    }

    private static uint NextUInt()
    {
        uint x = _seed;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _seed = x;
        return x;
    }

    private static float NextFloat() => (NextUInt() & 0x00FFFFFFu) / 16777216f;
    private static float Range(float min, float max) => min + (max - min) * NextFloat();
}
