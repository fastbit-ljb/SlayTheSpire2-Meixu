using System;
using Godot;

namespace Meixu.Visuals;

/// <summary>
/// Procedurally synthesized 2D anime magic textures and inline Godot canvas_item shaders
/// cached once per process for Meixu's VFX. Zero external files, zero custom Godot Node subclasses.
/// </summary>
internal static class MeixuVfxTextures
{
    public static ImageTexture MagicCircle { get; private set; } = null!;
    public static ImageTexture PentagramSeal { get; private set; } = null!;
    public static ImageTexture StarBurst { get; private set; } = null!;
    public static ImageTexture AnimeSlash { get; private set; } = null!;
    public static ImageTexture ShockRing { get; private set; } = null!;
    public static ImageTexture MagicPillar { get; private set; } = null!;
    public static ImageTexture RosePetal { get; private set; } = null!;
    public static ImageTexture FourPointStar { get; private set; } = null!;
    public static ImageTexture PotionDrop { get; private set; } = null!;
    public static ImageTexture ScreenVignette { get; private set; } = null!;
    public static ImageTexture ShieldDome { get; private set; } = null!;
    public static ImageTexture RuneOrb { get; private set; } = null!;
    public static ImageTexture FamiliarPaw { get; private set; } = null!;
    public static ImageTexture MusicNote { get; private set; } = null!;
    public static ImageTexture VenomDrop { get; private set; } = null!;
    public static ImageTexture CrystalWard { get; private set; } = null!;
    public static ImageTexture AegisEmblem { get; private set; } = null!;
    public static ImageTexture QuillGlyph { get; private set; } = null!;
    public static ImageTexture CrescentMoon { get; private set; } = null!;
    public static ImageTexture HourglassSigil { get; private set; } = null!;
    public static ImageTexture ThornCrown { get; private set; } = null!;
    public static ImageTexture LensRing { get; private set; } = null!;
    public static ImageTexture CycloneVortex { get; private set; } = null!;
    public static ImageTexture GrimoirePage { get; private set; } = null!;
    public static ImageTexture RoseBladeTex { get; private set; } = null!;
    public static ImageTexture CrystalShard { get; private set; } = null!;
    public static ImageTexture ThornVineArc { get; private set; } = null!;
    public static ImageTexture ConstellationNode { get; private set; } = null!;
    public static ImageTexture CrossFlare { get; private set; } = null!;
    public static ImageTexture DoubleNote { get; private set; } = null!;
    public static ImageTexture TrebleClef { get; private set; } = null!;
    public static ImageTexture ClockGear { get; private set; } = null!;
    public static ImageTexture RoseLance { get; private set; } = null!;

    public static Curve TaperBeamCurve { get; private set; } = null!;
    public static Curve CoreBeamCurve { get; private set; } = null!;
    public static Curve SweepArcCurve { get; private set; } = null!;
    public static Curve RiftCurve { get; private set; } = null!;

    private static Shader? _arcaneCircleShader;
    private static Shader? _shieldFlowShader;
    private static Shader? _pillarFlowShader;
    private static Shader? _venomWispShader;
    private static Shader? _prismBeamShader;
    private static Shader? _vortexSwirlShader;
    private static Shader? _prismaticSlashShader;
    private static Shader? _speedlineBurstShader;

    private static bool _built;

    // Inline Shader 1: Additive arcane filigree seal with radial shimmer, rotating glint & chromatic edge
    private const string ArcaneCircleShaderCode = """
        shader_type canvas_item;
        render_mode blend_add;

        uniform float sweep_speed = 2.6;
        uniform float pulse_speed = 4.2;
        uniform float pulse_amount = 0.22;
        uniform float sheen_strength = 0.80;
        uniform float phase = 0.0;

        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            if (tex.a <= 0.002) {
                COLOR = vec4(0.0);
            } else {
                vec2 p = (UV - vec2(0.5)) * 2.0;
                float r = length(p);
                float ang = atan(p.y, p.x);
                float t = TIME + phase;

                float sweep = 0.5 + 0.5 * cos(ang * 2.0 - t * sweep_speed + r * 3.4);
                float glint = pow(sweep, 4.0) * sheen_strength;
                float radial_shimmer = 0.5 + 0.5 * sin(r * 22.0 - t * (pulse_speed * 1.4) + ang * 3.0);
                float shimmer = pow(radial_shimmer, 3.0) * 0.26;
                float breathe = 1.0 + sin(t * pulse_speed - r * 5.0) * pulse_amount;
                float rim_spark = smoothstep(0.66, 0.92, r) * (0.5 + 0.5 * sin(ang * 12.0 + t * 5.5)) * 0.34;

                vec3 chroma = vec3(1.0 + glint * 0.14, 0.96 + shimmer * 0.22, 1.0 + rim_spark * 0.35);
                vec3 rgb = COLOR.rgb * tex.rgb * chroma * (breathe + glint + shimmer + rim_spark);
                float a = clamp(tex.a * COLOR.a * (0.84 + 0.28 * glint + 0.16 * rim_spark), 0.0, 1.0);
                COLOR = vec4(rgb, a);
            }
        }
        """;

    // Inline Shader 2: Flowing translucent arcane barrier dome (Fresnel rim + diagonal energy sweep + diamond lattice)
    private const string ShieldFlowShaderCode = """
        shader_type canvas_item;
        render_mode blend_add;

        uniform vec4 accent_color : source_color = vec4(1.0, 0.85, 0.45, 1.0);
        uniform float flow_speed = 2.4;
        uniform float phase = 0.0;

        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            if (tex.a <= 0.002) {
                COLOR = vec4(0.0);
            } else {
                vec2 p = (UV - vec2(0.5)) * 2.0;
                float r = length(p);
                float ang = atan(p.y, p.x);
                float t = TIME + phase;

                float diag = sin((p.x * 3.2 - p.y * 4.4) - t * flow_speed * 2.2);
                float sweep = smoothstep(0.45, 0.98, diag) * 0.58;

                // Subtle rotating diamond arcane lattice inside the barrier
                vec2 rot = vec2(p.x * cos(0.4) - p.y * sin(0.4), p.x * sin(0.4) + p.y * cos(0.4));
                float grid = abs(sin((rot.x + rot.y) * 9.0 + t * 1.6)) * abs(sin((rot.x - rot.y) * 9.0 - t * 1.3));
                float lattice = smoothstep(0.74, 0.96, 1.0 - grid) * 0.26 * (1.0 - smoothstep(0.76, 0.95, r));

                float rim_pulse = smoothstep(0.62, 0.90, r) * (0.65 + 0.35 * sin(ang * 4.0 - t * 4.2));
                vec3 base_rgb = mix(COLOR.rgb, accent_color.rgb, clamp(sweep * 0.65 + rim_pulse * 0.45, 0.0, 1.0));
                vec3 rgb = base_rgb * tex.rgb * (0.90 + sweep + lattice + rim_pulse * 0.55);
                float a = clamp(tex.a * COLOR.a * (0.85 + sweep * 0.40 + lattice * 0.50), 0.0, 1.0);
                COLOR = vec4(rgb, a);
            }
        }
        """;

    // Inline Shader 3: Ascending/descending celestial light pillar or beam with upward streaming energy ribbons
    private const string PillarFlowShaderCode = """
        shader_type canvas_item;
        render_mode blend_add;

        uniform float scroll_speed = 3.8;
        uniform float direction = 1.0;
        uniform float phase = 0.0;

        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            if (tex.a <= 0.002) {
                COLOR = vec4(0.0);
            } else {
                float t = (TIME + phase) * scroll_speed * direction;
                float u = (UV.x - 0.5) * 2.0;
                float stream1 = 0.5 + 0.5 * sin(UV.y * 18.0 + t * 4.0 + sin(u * 6.0) * 1.2);
                float stream2 = 0.5 + 0.5 * sin(UV.y * 28.0 + t * 6.4 - u * 9.0);
                float ribbons = pow(stream1, 2.2) * 0.52 + pow(stream2, 3.0) * 0.38;
                float core = exp(-u * u * 7.5) * 0.45;

                vec3 rgb = COLOR.rgb * tex.rgb * (0.82 + ribbons + core);
                float a = clamp(tex.a * COLOR.a * (0.78 + ribbons * 0.55 + core * 0.30), 0.0, 1.0);
                COLOR = vec4(rgb, a);
            }
        }
        """;

    // Inline Shader 4: Organic writhing toxic mist / blooming venom wisp with breathing fluorescent rim
    private const string VenomWispShaderCode = """
        shader_type canvas_item;
        render_mode blend_add;

        uniform vec4 rim_tint : source_color = vec4(0.50, 0.96, 0.24, 1.0);
        uniform float flow_speed = 2.6;
        uniform float phase = 0.0;

        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            if (tex.a <= 0.002) {
                COLOR = vec4(0.0);
            } else {
                float t = (TIME + phase) * flow_speed;
                vec2 p = (UV - vec2(0.5)) * 2.0;
                float swirl = sin(p.x * 5.0 + sin(p.y * 4.2 - t * 2.1) * 1.4 + t * 1.6);
                float wisps = 0.5 + 0.5 * cos(p.y * 7.5 - t * 2.8 + swirl * 1.1);
                float wisp_mask = pow(wisps, 2.0) * 0.65;
                float pulse = 0.85 + 0.22 * sin(t * 2.6 - length(p) * 3.8);
                float rim = smoothstep(0.42, 0.88, length(p)) * (0.55 + 0.45 * sin(t * 3.2 + atan(p.y, p.x) * 3.0));

                vec3 rgb = mix(COLOR.rgb, rim_tint.rgb, clamp(wisp_mask * 0.55 + rim * 0.48, 0.0, 1.0)) * tex.rgb * (pulse + wisp_mask * 0.72 + rim * 0.40);
                float a = clamp(tex.a * COLOR.a * (0.80 + wisp_mask * 0.42 + rim * 0.22), 0.0, 1.0);
                COLOR = vec4(rgb, a);
            }
        }
        """;

    // Inline Shader 5: Tri-color prismatic rail-cannon beam (hot white-gold core + fast streaming cyan/crimson bands)
    private const string PrismBeamShaderCode = """
        shader_type canvas_item;
        render_mode blend_add;

        uniform vec4 side_color_a : source_color = vec4(0.32, 0.86, 1.0, 1.0);
        uniform vec4 side_color_b : source_color = vec4(0.98, 0.24, 0.46, 1.0);
        uniform float scroll_speed = 6.2;
        uniform float phase = 0.0;

        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            if (tex.a <= 0.002) {
                COLOR = vec4(0.0);
            } else {
                float t = (TIME + phase) * scroll_speed;
                float u = (UV.x - 0.5) * 2.0;
                float core = exp(-u * u * 8.5);
                float speed_band_1 = 0.5 + 0.5 * sin(UV.y * 28.0 - t * 4.5 + abs(u) * 5.0);
                float speed_band_2 = 0.5 + 0.5 * sin(UV.y * 44.0 - t * 7.2 - u * 6.0);
                float streaks = pow(speed_band_1, 2.2) * 0.55 + pow(speed_band_2, 3.0) * 0.42;

                float side_mix = smoothstep(-0.65, 0.65, u);
                vec3 edge_rgb = mix(side_color_a.rgb, side_color_b.rgb, side_mix);
                vec3 band_rgb = mix(edge_rgb, vec3(1.0, 0.96, 0.84), clamp(core * 1.15 + streaks * 0.22, 0.0, 1.0));
                vec3 rgb = band_rgb * tex.rgb * (0.95 + streaks * 0.85 + core * 0.72);
                float a = clamp(tex.a * COLOR.a * (0.82 + streaks * 0.48 + core * 0.35), 0.0, 1.0);
                COLOR = vec4(rgb, a);
            }
        }
        """;

    // Inline Shader 6: Polar twisting vortex swirl with wind-blade highlight streaks
    private const string VortexSwirlShaderCode = """
        shader_type canvas_item;
        render_mode blend_add;

        uniform vec4 outer_tint : source_color = vec4(0.36, 0.84, 1.0, 1.0);
        uniform float spin_speed = 4.6;
        uniform float twist = 4.2;
        uniform float phase = 0.0;

        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            if (tex.a <= 0.002) {
                COLOR = vec4(0.0);
            } else {
                vec2 p = (UV - vec2(0.5)) * 2.0;
                float r = length(p);
                float ang = atan(p.y, p.x);
                float t = (TIME + phase) * spin_speed;

                float swirl = 0.5 + 0.5 * sin(ang * 4.0 + r * twist - t * 2.4);
                float wind_blade = pow(swirl, 3.0) * 0.75;
                float ripple = 0.5 + 0.5 * cos(r * 11.0 - t * 1.9 + ang * 2.0);
                float rim_mix = smoothstep(0.28, 0.90, r);

                vec3 rgb = mix(COLOR.rgb, outer_tint.rgb, rim_mix * 0.65) * tex.rgb * (0.86 + wind_blade + ripple * 0.25);
                float a = clamp(tex.a * COLOR.a * (0.82 + wind_blade * 0.48 + ripple * 0.14), 0.0, 1.0);
                COLOR = vec4(rgb, a);
            }
        }
        """;

    // Inline Shader 7: High-contrast anime prismatic chromatic edge glint for slashes & crystal shatters
    private const string PrismaticSlashShaderCode = """
        shader_type canvas_item;
        render_mode blend_add;

        uniform vec4 edge_a : source_color = vec4(0.98, 0.24, 0.48, 1.0);
        uniform vec4 edge_b : source_color = vec4(1.00, 0.92, 0.52, 1.0);
        uniform float speed = 5.0;
        uniform float phase = 0.0;

        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            if (tex.a <= 0.002) {
                COLOR = vec4(0.0);
            } else {
                float t = (TIME + phase) * speed;
                float sweep = smoothstep(0.15, 0.92, 0.5 + 0.5 * sin((UV.x - UV.y) * 9.0 - t * 2.2));
                float hot_core = pow(tex.a, 2.2);
                vec3 edge_rgb = mix(edge_a.rgb, edge_b.rgb, clamp(UV.x * 0.75 + sweep * 0.35, 0.0, 1.0));
                vec3 rgb = mix(edge_rgb, vec3(1.0, 0.98, 0.94), clamp(hot_core * 0.95 + sweep * 0.25, 0.0, 1.0)) * tex.rgb * (1.05 + sweep * 0.55);
                float a = clamp(tex.a * COLOR.a * (0.90 + sweep * 0.24), 0.0, 1.0);
                COLOR = vec4(rgb, a);
            }
        }
        """;

    // Inline Shader 8: Full-screen Japanese anime radial speedline burst focused on climax target
    private const string SpeedlineBurstShaderCode = """
        shader_type canvas_item;
        render_mode blend_add;

        uniform vec2 focus_uv = vec2(0.5, 0.5);
        uniform float ray_density = 46.0;
        uniform float spin_speed = 1.6;
        uniform float inner_clear = 0.22;

        void fragment() {
            vec2 d = UV - focus_uv;
            d.x *= 1.7778;
            float r = length(d);
            float ang = atan(d.y, d.x);

            float rays_a = pow(max(0.0, sin(ang * ray_density + TIME * spin_speed * 6.0)), 8.0);
            float rays_b = pow(max(0.0, sin(ang * (ray_density * 0.62) - TIME * spin_speed * 4.5 + 1.3)), 10.0);
            float rays = max(rays_a, rays_b * 0.85);

            float radial = smoothstep(inner_clear, inner_clear + 0.34, r) * (0.45 + 0.55 * smoothstep(0.35, 1.05, r));
            float flick = 0.78 + 0.22 * sin(TIME * 26.0 + ang * 7.0);
            float a = clamp(rays * radial * flick * COLOR.a, 0.0, 1.0);
            COLOR = vec4(COLOR.rgb * (1.15 + rays * 0.45), a);
        }
        """;

    public static void EnsureBuilt()
    {
        if (_built)
            return;

        MagicCircle = BuildMagicCircleTexture();
        PentagramSeal = BuildPentagramSealTexture();
        StarBurst = BuildStarBurstTexture();
        AnimeSlash = BuildAnimeSlashTexture();
        ShockRing = BuildShockRingTexture();
        MagicPillar = BuildMagicPillarTexture();
        RosePetal = BuildRosePetalTexture();
        FourPointStar = BuildFourPointStarTexture();
        PotionDrop = BuildPotionDropTexture();
        ScreenVignette = BuildVignetteTexture();
        ShieldDome = BuildShieldDomeTexture();
        RuneOrb = BuildRuneOrbTexture();
        FamiliarPaw = BuildFamiliarPawTexture();
        MusicNote = BuildMusicNoteTexture();
        VenomDrop = BuildVenomDropTexture();
        CrystalWard = BuildCrystalWardTexture();
        AegisEmblem = BuildAegisEmblemTexture();
        QuillGlyph = BuildQuillGlyphTexture();
        CrescentMoon = BuildCrescentMoonTexture();
        HourglassSigil = BuildHourglassSigilTexture();
        ThornCrown = BuildThornCrownTexture();
        LensRing = BuildLensRingTexture();
        CycloneVortex = BuildCycloneVortexTexture();
        GrimoirePage = BuildGrimoirePageTexture();
        RoseBladeTex = BuildRoseBladeTexture();
        CrystalShard = BuildCrystalShardTexture();
        ThornVineArc = BuildThornVineArcTexture();
        ConstellationNode = BuildConstellationNodeTexture();
        CrossFlare = BuildCrossFlareTexture();
        DoubleNote = BuildDoubleNoteTexture();
        TrebleClef = BuildTrebleClefTexture();
        ClockGear = BuildClockGearTexture();
        RoseLance = BuildRoseLanceTexture();

        TaperBeamCurve = MakeCurve((0.00f, 0.18f), (0.25f, 0.92f), (0.72f, 1.00f), (0.93f, 0.50f), (1.00f, 0.08f));
        CoreBeamCurve = MakeCurve((0.00f, 0.16f), (0.50f, 1.00f), (0.88f, 0.65f), (1.00f, 0.08f));
        SweepArcCurve = MakeCurve((0.00f, 0.06f), (0.22f, 0.80f), (0.66f, 1.00f), (0.90f, 0.62f), (1.00f, 0.04f));
        RiftCurve = MakeCurve((0.00f, 0.02f), (0.20f, 0.78f), (0.55f, 1.00f), (0.86f, 0.64f), (1.00f, 0.02f));

        _arcaneCircleShader = new Shader { Code = ArcaneCircleShaderCode };
        _shieldFlowShader = new Shader { Code = ShieldFlowShaderCode };
        _pillarFlowShader = new Shader { Code = PillarFlowShaderCode };
        _venomWispShader = new Shader { Code = VenomWispShaderCode };
        _prismBeamShader = new Shader { Code = PrismBeamShaderCode };
        _vortexSwirlShader = new Shader { Code = VortexSwirlShaderCode };
        _prismaticSlashShader = new Shader { Code = PrismaticSlashShaderCode };
        _speedlineBurstShader = new Shader { Code = SpeedlineBurstShaderCode };

        _built = true;
    }

    public static ShaderMaterial CreateArcaneCircleMaterial(float sweepSpeed = 2.6f, float pulseSpeed = 4.2f, float phase = 0f)
    {
        EnsureBuilt();
        var mat = new ShaderMaterial { Shader = _arcaneCircleShader };
        mat.SetShaderParameter("sweep_speed", sweepSpeed);
        mat.SetShaderParameter("pulse_speed", pulseSpeed);
        mat.SetShaderParameter("phase", phase);
        return mat;
    }

    public static ShaderMaterial CreateShieldFlowMaterial(Color accentColor, float flowSpeed = 2.4f, float phase = 0f)
    {
        EnsureBuilt();
        var mat = new ShaderMaterial { Shader = _shieldFlowShader };
        mat.SetShaderParameter("accent_color", accentColor);
        mat.SetShaderParameter("flow_speed", flowSpeed);
        mat.SetShaderParameter("phase", phase);
        return mat;
    }

    public static ShaderMaterial CreatePillarFlowMaterial(float scrollSpeed = 3.8f, float direction = 1.0f, float phase = 0f)
    {
        EnsureBuilt();
        var mat = new ShaderMaterial { Shader = _pillarFlowShader };
        mat.SetShaderParameter("scroll_speed", scrollSpeed);
        mat.SetShaderParameter("direction", direction);
        mat.SetShaderParameter("phase", phase);
        return mat;
    }

    public static ShaderMaterial CreateVenomWispMaterial(Color rimTint, float flowSpeed = 2.6f, float phase = 0f)
    {
        EnsureBuilt();
        var mat = new ShaderMaterial { Shader = _venomWispShader };
        mat.SetShaderParameter("rim_tint", rimTint);
        mat.SetShaderParameter("flow_speed", flowSpeed);
        mat.SetShaderParameter("phase", phase);
        return mat;
    }

    public static ShaderMaterial CreatePrismBeamMaterial(Color sideColorA, Color sideColorB, float scrollSpeed = 6.2f, float phase = 0f)
    {
        EnsureBuilt();
        var mat = new ShaderMaterial { Shader = _prismBeamShader };
        mat.SetShaderParameter("side_color_a", sideColorA);
        mat.SetShaderParameter("side_color_b", sideColorB);
        mat.SetShaderParameter("scroll_speed", scrollSpeed);
        mat.SetShaderParameter("phase", phase);
        return mat;
    }

    public static ShaderMaterial CreateVortexSwirlMaterial(Color outerTint, float spinSpeed = 4.6f, float twist = 4.2f, float phase = 0f)
    {
        EnsureBuilt();
        var mat = new ShaderMaterial { Shader = _vortexSwirlShader };
        mat.SetShaderParameter("outer_tint", outerTint);
        mat.SetShaderParameter("spin_speed", spinSpeed);
        mat.SetShaderParameter("twist", twist);
        mat.SetShaderParameter("phase", phase);
        return mat;
    }

    public static ShaderMaterial CreatePrismaticSlashMaterial(Color edgeA, Color edgeB, float speed = 5.0f, float phase = 0f)
    {
        EnsureBuilt();
        var mat = new ShaderMaterial { Shader = _prismaticSlashShader };
        mat.SetShaderParameter("edge_a", edgeA);
        mat.SetShaderParameter("edge_b", edgeB);
        mat.SetShaderParameter("speed", speed);
        mat.SetShaderParameter("phase", phase);
        return mat;
    }

    public static ShaderMaterial CreateSpeedlineMaterial(Vector2 focusUv, float rayDensity = 46.0f, float spinSpeed = 1.6f, float innerClear = 0.22f)
    {
        EnsureBuilt();
        var mat = new ShaderMaterial { Shader = _speedlineBurstShader };
        mat.SetShaderParameter("focus_uv", focusUv);
        mat.SetShaderParameter("ray_density", rayDensity);
        mat.SetShaderParameter("spin_speed", spinSpeed);
        mat.SetShaderParameter("inner_clear", innerClear);
        return mat;
    }

    private static Curve MakeCurve(params (float X, float Y)[] pts)
    {
        var curve = new Curve();
        foreach (var (x, y) in pts)
            curve.AddPoint(new Vector2(x, y));
        return curve;
    }

    /// <summary>
    /// 256x256 (2x2 SSAA = 512px filigree precision) Rose-Astrolabe Arcane Mandala:
    /// hairline double outer bezel, 36 compass ticks, 6-petal rose geometric curves,
    /// delicate dash-rune arcs, and 4 crescent-moon cardinal vertices.
    /// </summary>
    private static ImageTexture BuildMagicCircleTexture()
    {
        const int size = 256;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];
        ReadOnlySpan<float> sub = [-0.25f, 0.25f];

        for (int y = 0; y < size; y++)
        {
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float aSum = 0f;
                for (int sy = 0; sy < 2; sy++)
                {
                    float ny = (y + sub[sy] - half) / half;
                    for (int sx = 0; sx < 2; sx++)
                    {
                        float nx = (x + sub[sx] - half) / half;
                        float r = MathF.Sqrt(nx * nx + ny * ny);
                        if (r > 0.99f || r < 0.006f)
                            continue;

                        float theta = MathF.Atan2(ny, nx);
                        float outerBezel = Gauss(r - 0.90f, 0.014f) + Gauss(r - 0.90f, 0.042f) * 0.30f
                            + Gauss(r - 0.84f, 0.010f) * 0.88f;
                        float tickWave = MathF.Pow(MathF.Max(0f, MathF.Cos(theta * 18f)), 18f);
                        float majorTick = MathF.Pow(MathF.Max(0f, MathF.Cos(theta * 6f)), 24f);
                        float ticks = Gauss(r - 0.878f, 0.017f) * (tickWave * 0.58f + majorTick * 0.45f);
                        float midRing = Gauss(r - 0.72f, 0.0115f) * 0.88f;
                        float innerRing = Gauss(r - 0.38f, 0.0105f) * 0.78f;
                        float runeBand = Gauss(r - 0.785f, 0.020f)
                            * MathF.Pow(MathF.Max(0f, MathF.Sin(theta * 12f + MathF.Sin(theta * 3f) * 0.35f)), 6f) * 0.72f;
                        float roseR1 = 0.52f + 0.16f * MathF.Cos(theta * 6f);
                        float roseR2 = 0.49f - 0.13f * MathF.Cos(theta * 6f);
                        float roseFiligree = (Gauss(r - roseR1, 0.0115f) + Gauss(r - roseR2, 0.010f) * 0.76f) * 0.92f;
                        float cardGlow = 0f;
                        for (int c = 0; c < 4; c++)
                        {
                            float ca = c * (MathF.PI * 0.5f);
                            float cx = MathF.Cos(ca) * 0.86f;
                            float cy = MathF.Sin(ca) * 0.86f;
                            float dOut = MathF.Sqrt((nx - cx) * (nx - cx) + (ny - cy) * (ny - cy));
                            float ix = MathF.Cos(ca) * 0.82f;
                            float iy = MathF.Sin(ca) * 0.82f;
                            float dIn = MathF.Sqrt((nx - ix) * (nx - ix) + (ny - iy) * (ny - iy));
                            float crescent = (1f - SmoothStep(0.048f, 0.068f, dOut)) * SmoothStep(0.036f, 0.054f, dIn);
                            float tipStar = MathF.Exp(-dOut * dOut * 380f) * 0.65f;
                            cardGlow += MathF.Max(crescent * 0.95f, tipStar);
                        }
                        float centerGlow = MathF.Exp(-r * r * 26f) * 0.38f;
                        float s = outerBezel + ticks + midRing + innerRing + runeBand + roseFiligree + cardGlow + centerGlow;
                        s *= 1f - SmoothStep(0.955f, 0.99f, r);
                        aSum += MathF.Min(1f, s);
                    }
                }

                float alpha = aSum * 0.25f;
                if (alpha <= 0.004f)
                    continue;

                float bright = MathF.Min(1f, 0.80f + 0.20f * MathF.Pow(alpha, 1.4f));
                int idx = row + x * 4;
                bytes[idx] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 1] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 2] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>
    /// 256x256 (2x2 SSAA = 512px filigree precision) Celestial Rose-Pentagram Crest:
    /// double-beveled pentagram chords, diamond starlight vertices, inner pentagon filigree,
    /// and delicate thorn-ring accent.
    /// </summary>
    private static ImageTexture BuildPentagramSealTexture()
    {
        const int size = 256;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];
        ReadOnlySpan<float> sub = [-0.25f, 0.25f];

        var verts = new Vector2[5];
        var innerVerts = new Vector2[5];
        for (int i = 0; i < 5; i++)
        {
            float a = -MathF.PI * 0.5f + i * MathF.Tau / 5f;
            verts[i] = new Vector2(MathF.Cos(a) * 0.78f, MathF.Sin(a) * 0.78f);
            float ia = a + MathF.PI / 5f;
            innerVerts[i] = new Vector2(MathF.Cos(ia) * 0.30f, MathF.Sin(ia) * 0.30f);
        }

        (int A, int B)[] chords = [(0, 2), (2, 4), (4, 1), (1, 3), (3, 0)];
        (int A, int B)[] pentEdges = [(0, 1), (1, 2), (2, 3), (3, 4), (4, 0)];

        for (int y = 0; y < size; y++)
        {
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float aSum = 0f;
                for (int sy = 0; sy < 2; sy++)
                {
                    float ny = (y + sub[sy] - half) / half;
                    for (int sx = 0; sx < 2; sx++)
                    {
                        float nx = (x + sub[sx] - half) / half;
                        float r = MathF.Sqrt(nx * nx + ny * ny);
                        if (r > 0.99f)
                            continue;

                        var p = new Vector2(nx, ny);
                        float theta = MathF.Atan2(ny, nx);
                        float ringOuter = Gauss(r - 0.90f, 0.0145f) + Gauss(r - 0.90f, 0.044f) * 0.32f;
                        float ringInner = Gauss(r - 0.78f, 0.011f) * 0.92f;
                        float thornWave = 0.83f + 0.045f * MathF.Pow(MathF.Abs(MathF.Sin(theta * 10f)), 0.6f);
                        float thornRing = Gauss(r - thornWave, 0.0065f) * 0.68f;
                        float ticks = Gauss(r - 0.84f, 0.018f) * MathF.Pow(MathF.Max(0f, MathF.Cos(theta * 15f)), 14f) * 0.62f;

                        float minDist = 10f;
                        foreach (var (aIdx, bIdx) in chords)
                        {
                            float d = DistToSegment(p, verts[aIdx], verts[bIdx]);
                            if (d < minDist)
                                minDist = d;
                        }
                        float starStroke = Gauss(minDist, 0.0145f) + Gauss(minDist - 0.028f, 0.0085f) * 0.65f
                            + Gauss(minDist, 0.042f) * 0.30f;

                        float minPent = 10f;
                        foreach (var (aIdx, bIdx) in pentEdges)
                        {
                            float d = DistToSegment(p, innerVerts[aIdx], innerVerts[bIdx]);
                            if (d < minPent)
                                minPent = d;
                        }
                        float innerPent = Gauss(minPent, 0.010f) * 0.80f;

                        float vertGlow = 0f;
                        for (int i = 0; i < 5; i++)
                        {
                            Vector2 dv = p - verts[i];
                            float diamond = MathF.Abs(dv.X) + MathF.Abs(dv.Y);
                            vertGlow += Gauss(diamond - 0.055f, 0.008f) * 0.82f + MathF.Exp(-diamond * diamond * 420f) * 0.92f;
                        }

                        float core = MathF.Exp(-r * r * 24f) * 0.42f;
                        float s = ringOuter + ringInner + thornRing + ticks + starStroke + innerPent + vertGlow + core;
                        s *= 1f - SmoothStep(0.955f, 0.99f, r);
                        aSum += MathF.Min(1f, s);
                    }
                }

                float alpha = aSum * 0.25f;
                if (alpha <= 0.004f)
                    continue;

                float bright = MathF.Min(1f, 0.82f + 0.18f * MathF.Pow(alpha, 1.4f));
                int idx = row + x * 4;
                bytes[idx] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 1] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 2] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>256x256 dramatic anime 8-ray starburst flash.</summary>
    private static ImageTexture BuildStarBurstTexture()
    {
        const int size = 256;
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
                if (r > 0.99f)
                    continue;

                float mainCross =
                    MathF.Exp(-MathF.Abs(ny) * 14f) * (1f - SmoothStep(0.06f, 0.96f, MathF.Abs(nx))) +
                    MathF.Exp(-MathF.Abs(nx) * 14f) * (1f - SmoothStep(0.06f, 0.96f, MathF.Abs(ny)));

                float dx = (nx + ny) * 0.70710678f;
                float dy = (ny - nx) * 0.70710678f;
                float diagCross =
                    (MathF.Exp(-MathF.Abs(dy) * 18f) * (1f - SmoothStep(0.05f, 0.68f, MathF.Abs(dx))) +
                     MathF.Exp(-MathF.Abs(dx) * 18f) * (1f - SmoothStep(0.05f, 0.68f, MathF.Abs(dy)))) * 0.72f;

                float core = MathF.Exp(-r * r * 14f);
                float alpha = MathF.Min(1f, mainCross * 0.92f + diagCross + core);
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

    /// <summary>256x256 razor-sharp curved anime crescent slash with bright white core.</summary>
    private static ImageTexture BuildAnimeSlashTexture()
    {
        const int size = 256;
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
                if (r > 0.99f)
                    continue;

                float yCurve = ny - 0.22f * (nx * nx - 0.30f);
                float taper = 1f - SmoothStep(0.08f, 0.96f, MathF.Abs(nx));
                float slashMain = MathF.Exp(-MathF.Pow(yCurve / MathF.Max(0.014f, 0.068f * taper), 2f)) * taper;
                float slashCore = MathF.Exp(-MathF.Pow(yCurve / MathF.Max(0.008f, 0.024f * taper), 2f)) * taper;

                float rx = nx * 0.62f + ny * 0.785f;
                float ry = -nx * 0.785f + ny * 0.62f;
                float taper2 = 1f - SmoothStep(0.06f, 0.62f, MathF.Abs(rx));
                float slashCross = MathF.Exp(-MathF.Pow(ry / MathF.Max(0.012f, 0.036f * taper2), 2f)) * taper2 * 0.78f;

                float flash = MathF.Exp(-r * r * 16f) * 0.85f;
                float alpha = MathF.Min(1f, slashMain + slashCross + flash);
                if (alpha <= 0.004f)
                    continue;

                float white = MathF.Min(1f, 0.72f + 0.28f * MathF.Max(slashCore, flash));
                int idx = row + x * 4;
                bytes[idx] = (byte)(white * 255f + 0.5f);
                bytes[idx + 1] = (byte)(white * 255f + 0.5f);
                bytes[idx + 2] = (byte)(white * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>256x256 expanding shockwave ring with crisp bright rim and inner trail.</summary>
    private static ImageTexture BuildShockRingTexture()
    {
        const int size = 256;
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
                if (r > 0.98f || r < 0.14f)
                    continue;

                float theta = MathF.Atan2(ny, nx);
                float waveR = 0.79f + 0.022f * MathF.Sin(theta * 8f) + 0.014f * MathF.Cos(theta * 12f);
                float dist = r - waveR;
                float crest = MathF.Exp(-(dist * dist) / (2f * 0.022f * 0.022f));
                float innerTrail = dist < 0f
                    ? MathF.Exp(dist * 7.5f) * 0.58f * (0.65f + 0.35f * MathF.Sin(theta * 16f + r * 12f))
                    : 0f;
                float outerCut = 1f - SmoothStep(waveR + 0.04f, MathF.Min(0.98f, waveR + 0.10f), r);
                float alpha = MathF.Min(1f, (crest + innerTrail) * outerCut);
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

    /// <summary>256x256 vertical helical starlight pillar (paired with PillarFlowShader).</summary>
    private static ImageTexture BuildMagicPillarTexture()
    {
        const int size = 256;
        var bytes = new byte[size * size * 4];

        for (int y = 0; y < size; y++)
        {
            float v = 1f - y / (float)(size - 1);
            int row = y * size * 4;
            float baseHalfW = 0.22f + 0.20f * MathF.Pow(v, 0.72f) + 0.10f * MathF.Exp(-v * 6f);
            float vertEnv = SmoothStep(0f, 0.08f, v) * (1f - SmoothStep(0.62f, 1.0f, v));

            for (int x = 0; x < size; x++)
            {
                float u = (x / (float)(size - 1)) * 2f - 1f;
                float absU = MathF.Abs(u);
                if (absU > baseHalfW * 1.45f)
                    continue;

                float normU = absU / MathF.Max(0.05f, baseHalfW);
                float mask = MathF.Exp(-normU * normU * 2.0f);
                float helix1 = 0.5f + 0.5f * MathF.Sin(u * 11f + v * 16f);
                float helix2 = 0.5f + 0.5f * MathF.Sin(-u * 13f + v * 20f);
                float streaks = MathF.Pow(helix1, 2.4f) * 0.72f + MathF.Pow(helix2, 3.0f) * 0.55f;
                float core = MathF.Exp(-normU * normU * 7.5f) * 0.65f;

                float alpha = MathF.Min(1f, (mask * (0.24f + streaks) + core) * vertEnv);
                if (alpha <= 0.004f)
                    continue;

                float bright = MathF.Min(1f, 0.74f + 0.26f * MathF.Max(core, streaks));
                int idx = row + x * 4;
                bytes[idx] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 1] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 2] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>256x256 Fresnel-rimmed arcane shield dome texture (paired with ShieldFlowShader).</summary>
    private static ImageTexture BuildShieldDomeTexture()
    {
        const int size = 256;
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

                float outerCut = 1f - SmoothStep(0.86f, 0.95f, r);
                float fresnel = MathF.Pow(MathF.Min(1f, r / 0.88f), 2.8f);
                float rimSharp = Gauss(r - 0.86f, 0.022f) * 0.90f;
                float fill = (0.14f + 0.54f * fresnel) * outerCut;

                // Glossy anime crescent highlight upper-left
                float hx = (nx + 0.34f) * 1.6f;
                float hy = (ny + 0.34f) * 2.1f;
                float spec = MathF.Exp(-(hx * hx + hy * hy) * 5.2f) * 0.65f * outerCut;

                float alpha = MathF.Min(1f, fill + rimSharp * outerCut + spec);
                if (alpha <= 0.004f)
                    continue;

                float lum = MathF.Min(1f, 0.72f + 0.28f * MathF.Max(rimSharp, spec));
                int idx = row + x * 4;
                bytes[idx] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 1] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 2] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>64x64 faceted diamond-gem rune orb for the persistent 3-slot Grimoire halo.</summary>
    private static ImageTexture BuildRuneOrbTexture()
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
                float diamond = MathF.Abs(nx) * 1.18f + MathF.Abs(ny) * 0.92f;
                if (r > 0.98f)
                    continue;

                float gem = 1f - SmoothStep(0.56f, 0.68f, diamond);
                float rim = Gauss(diamond - 0.62f, 0.055f) * 0.88f;
                float halo = MathF.Exp(-r * r * 4.5f) * 0.52f;
                float core = MathF.Exp(-diamond * diamond * 9.0f) * 0.95f;

                float alpha = MathF.Min(1f, gem * 0.88f + rim + halo);
                if (alpha <= 0.005f)
                    continue;

                float white = MathF.Min(1f, 0.70f + 0.30f * MathF.Max(core, rim));
                int idx = row + x * 4;
                bytes[idx] = (byte)(white * 255f + 0.5f);
                bytes[idx + 1] = (byte)(white * 255f + 0.5f);
                bytes[idx + 2] = (byte)(white * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>128x128 playful three-claw starlight scratch/pounce mark for Familiar Pounce (使魔飞扑).</summary>
    private static ImageTexture BuildFamiliarPawTexture()
    {
        const int size = 128;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        float[] offsets = [-0.30f, 0.0f, 0.30f];
        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                // Rotated diagonal scratch coords
                float u = (nx + ny) * 0.70710678f;
                float v = (ny - nx) * 0.70710678f;

                float val = 0f;
                foreach (float off in offsets)
                {
                    float curveV = (v - off) - 0.14f * (u * u - 0.25f);
                    float taper = 1f - SmoothStep(0.08f, 0.88f, MathF.Abs(u));
                    float claw = MathF.Exp(-MathF.Pow(curveV / MathF.Max(0.015f, 0.055f * taper), 2f)) * taper;
                    val = MathF.Max(val, claw);
                }

                if (val <= 0.005f)
                    continue;

                int idx = row + x * 4;
                bytes[idx] = 255;
                bytes[idx + 1] = 255;
                bytes[idx + 2] = 255;
                bytes[idx + 3] = (byte)(MathF.Min(1f, val) * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>64x64 crimson-rose heart-notched petal sprite.</summary>
    private static ImageTexture BuildRosePetalTexture()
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
                float t = (ny + 0.84f) / 1.68f;
                if (t <= 0f || t >= 1f)
                    continue;

                float halfW = MathF.Sin(MathF.Pow(t, 0.75f) * MathF.PI) * 0.58f;
                float notch = ny < -0.52f ? MathF.Exp(-curveX * curveX * 42f) * 0.20f : 0f;
                float effT = t - notch;
                if (effT <= 0.02f || halfW <= 0.01f)
                    continue;

                float dist = MathF.Abs(curveX) / halfW;
                if (dist > 1.04f)
                    continue;

                float alpha = (1f - SmoothStep(0.80f, 1.02f, dist)) * SmoothStep(0.02f, 0.14f, effT);
                if (alpha <= 0.01f)
                    continue;

                float rim = SmoothStep(0.55f, 0.95f, dist);
                float highlight = MathF.Exp(-((nx + 0.18f) * (nx + 0.18f) + (ny + 0.22f) * (ny + 0.22f)) * 5f);
                float cr = Math.Clamp(0.92f + 0.08f * highlight - 0.14f * rim, 0f, 1f);
                float cg = Math.Clamp(0.24f + 0.34f * highlight - 0.12f * rim, 0f, 1f);
                float cb = Math.Clamp(0.40f + 0.28f * highlight - 0.14f * rim, 0f, 1f);

                int idx = row + x * 4;
                bytes[idx] = (byte)(cr * 255f + 0.5f);
                bytes[idx + 1] = (byte)(cg * 255f + 0.5f);
                bytes[idx + 2] = (byte)(cb * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>64x64 crisp four-pointed anime star mote.</summary>
    private static ImageTexture BuildFourPointStarTexture()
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
                float ax = MathF.Abs(nx);
                float ay = MathF.Abs(ny);
                float d = MathF.Pow(ax + 1e-4f, 0.58f) + MathF.Pow(ay + 1e-4f, 0.58f);
                if (d > 1.05f)
                    continue;

                float body = 1f - SmoothStep(0.72f, 0.98f, d);
                float glow = MathF.Exp(-d * d * 2.4f) * 0.65f;
                float alpha = MathF.Min(1f, body + glow);
                if (alpha <= 0.006f)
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

    /// <summary>64x64 luminous potion/aether droplet.</summary>
    private static ImageTexture BuildPotionDropTexture()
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
                if (r > 0.98f)
                    continue;

                float body = 1f - SmoothStep(0.42f, 0.95f, r);
                float core = MathF.Exp(-r * r * 5.2f);
                float alpha = MathF.Min(1f, body * 0.78f + core * 0.65f);
                if (alpha <= 0.006f)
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

    /// <summary>128x128 tilted eighth music note with trailing flag sparkle.</summary>
    private static ImageTexture BuildMusicNoteTexture()
    {
        const int size = 128;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        Vector2 headCenter = new(-0.18f, 0.36f);
        Vector2 stemBot = new(0.06f, 0.32f);
        Vector2 stemTop = new(0.06f, -0.60f);
        Vector2 flagMid = new(0.46f, -0.34f);
        Vector2 flagTip = new(0.32f, 0.04f);

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                Vector2 p = new(nx, ny);

                // Tilted oval note head
                Vector2 d = p - headCenter;
                float rx = d.X * 0.90f - d.Y * 0.44f;
                float ry = d.X * 0.44f + d.Y * 0.90f;
                float headDist = MathF.Sqrt((rx / 0.28f) * (rx / 0.28f) + (ry / 0.20f) * (ry / 0.20f));
                float head = (1f - SmoothStep(0.86f, 1.08f, headDist)) + Gauss(headDist - 0.95f, 0.16f) * 0.35f;

                float stemD = DistToSegment(p, stemBot, stemTop);
                float stem = 1f - SmoothStep(0.055f, 0.095f, stemD);

                float flag1 = 1f - SmoothStep(0.055f, 0.10f, DistToSegment(p, stemTop, flagMid));
                float flag2 = 1f - SmoothStep(0.042f, 0.088f, DistToSegment(p, flagMid, flagTip));

                // Small 4-point sparkle beside the flag tip
                Vector2 sd = p - new Vector2(0.56f, -0.52f);
                float spDist = MathF.Sqrt(sd.X * sd.X + sd.Y * sd.Y);
                float spark = MathF.Exp(-spDist * spDist * 180f)
                    + Gauss(sd.X, 0.018f) * MathF.Exp(-MathF.Abs(sd.Y) * 14f) * 0.7f
                    + Gauss(sd.Y, 0.018f) * MathF.Exp(-MathF.Abs(sd.X) * 14f) * 0.7f;

                float glow = MathF.Exp(-MathF.Pow(MathF.Min(MathF.Min(stemD, headDist * 0.24f), DistToSegment(p, stemTop, flagMid)), 2f) * 26f) * 0.28f;
                float alpha = MathF.Min(1f, MathF.Max(MathF.Max(head, stem), MathF.Max(flag1, flag2)) + spark * 0.85f + glow);
                if (alpha <= 0.006f)
                    continue;

                float core = MathF.Min(1f, 0.80f + 0.20f * head + 0.25f * spark);
                int idx = row + x * 4;
                bytes[idx] = (byte)(core * 255f + 0.5f);
                bytes[idx + 1] = (byte)(MathF.Min(1f, core * 0.96f + 0.04f) * 255f + 0.5f);
                bytes[idx + 2] = 255;
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>96x96 glossy toxic venom droplet with upper-left specular highlight.</summary>
    private static ImageTexture BuildVenomDropTexture()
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
                // Teardrop profile: tapered tip at top (ny=-0.78), rounded bulb near bottom (ny=0.22)
                float taper = SmoothStep(-0.84f, 0.28f, ny);
                float width = 0.06f + 0.44f * MathF.Pow(taper, 0.82f);
                float baseY = MathF.Max(0f, (ny - 0.22f) / 0.54f);
                float rx = nx / MathF.Max(0.05f, width * MathF.Sqrt(MathF.Max(0.001f, 1f - baseY * baseY)));
                float body = (ny >= -0.82f && ny <= 0.76f) ? (1f - SmoothStep(0.84f, 1.04f, MathF.Abs(rx))) : 0f;
                float rim = (ny >= -0.82f && ny <= 0.76f) ? Gauss(MathF.Abs(rx) - 0.84f, 0.14f) * 0.45f : 0f;

                float hiD = MathF.Sqrt((nx + 0.14f) * (nx + 0.14f) + (ny - 0.08f) * (ny - 0.08f));
                float spec = MathF.Exp(-hiD * hiD * 38f) * 0.75f;

                float alpha = MathF.Min(1f, body + rim * 0.45f);
                if (alpha <= 0.006f)
                    continue;

                float lum = MathF.Min(1f, 0.78f + spec * 0.35f + rim * 0.20f);
                int idx = row + x * 4;
                bytes[idx] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 1] = 255;
                bytes[idx + 2] = (byte)(MathF.Min(1f, 0.65f + spec * 0.35f) * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>256x256 faceted octagonal crystal ward dome matching arcana_ward.png.</summary>
    private static ImageTexture BuildCrystalWardTexture()
    {
        const int size = 256;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        Vector2[] oct = new Vector2[8];
        for (int i = 0; i < 8; i++)
        {
            float a = i * (MathF.Tau / 8f) + MathF.PI / 8f;
            oct[i] = new Vector2(MathF.Cos(a) * 0.88f, MathF.Sin(a) * 0.88f);
        }

        Vector2[] inner = new Vector2[8];
        for (int i = 0; i < 8; i++)
            inner[i] = oct[i] * 0.56f;

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                Vector2 p = new(nx, ny);
                float r = p.Length();
                if (r > 0.99f)
                    continue;

                float edgeMin = 99f;
                float innerMin = 99f;
                float spokeMin = 99f;
                for (int i = 0; i < 8; i++)
                {
                    int j = (i + 1) & 7;
                    edgeMin = MathF.Min(edgeMin, DistToSegment(p, oct[i], oct[j]));
                    innerMin = MathF.Min(innerMin, DistToSegment(p, inner[i], inner[j]));
                    spokeMin = MathF.Min(spokeMin, DistToSegment(p, oct[i], inner[i]));
                }

                float octR = MathF.Max(MathF.Abs(nx), MathF.Abs(ny));
                float diagR = (MathF.Abs(nx) + MathF.Abs(ny)) * 0.70710678f;
                float polyR = MathF.Max(octR, diagR);

                float fill = (1f - SmoothStep(0.76f, 0.84f, polyR)) * 0.16f;
                float outerEdge = Gauss(edgeMin, 0.017f) + Gauss(edgeMin, 0.048f) * 0.34f;
                float innerFacet = Gauss(innerMin, 0.011f) * 0.72f;
                float spokes = Gauss(spokeMin, 0.010f) * 0.62f;
                float glint = Gauss(nx + ny * 0.7f + 0.25f, 0.10f) * fill * 2.2f;

                float alpha = MathF.Min(1f, fill + outerEdge + innerFacet + spokes + glint);
                alpha *= 1f - SmoothStep(0.92f, 0.99f, r);
                if (alpha <= 0.005f)
                    continue;

                float bright = MathF.Min(1f, 0.78f + 0.22f * outerEdge + 0.18f * glint);
                int idx = row + x * 4;
                bytes[idx] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 1] = (byte)(MathF.Min(1f, bright * 1.02f) * 255f + 0.5f);
                bytes[idx + 2] = 255;
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>256x256 heater/kite aegis shield emblem with thick rim and central rose silhouette.</summary>
    private static ImageTexture BuildAegisEmblemTexture()
    {
        const int size = 256;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        Vector2[] pts =
        [
            new(0f, -0.84f),
            new(0.68f, -0.64f),
            new(0.66f, 0.06f),
            new(0.36f, 0.54f),
            new(0f, 0.88f),
            new(-0.36f, 0.54f),
            new(-0.66f, 0.06f),
            new(-0.68f, -0.64f),
        ];

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                Vector2 p = new(nx, ny);

                float edgeMin = 99f;
                bool inside = false;
                for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
                {
                    edgeMin = MathF.Min(edgeMin, DistToSegment(p, pts[i], pts[j]));
                    if ((pts[i].Y > ny) != (pts[j].Y > ny)
                        && nx < (pts[j].X - pts[i].X) * (ny - pts[i].Y) / (pts[j].Y - pts[i].Y + 1e-6f) + pts[i].X)
                    {
                        inside = !inside;
                    }
                }

                float rim = Gauss(edgeMin, 0.036f) + Gauss(edgeMin, 0.075f) * 0.28f;
                float innerRim = inside ? Gauss(edgeMin - 0.11f, 0.015f) * 0.82f : 0f;
                float fill = inside ? (0.20f + 0.12f * (1f - MathF.Min(1f, MathF.Sqrt(nx * nx + ny * ny)))) : 0f;

                // Stylized layered rose crest in shield center
                float rr = MathF.Sqrt(nx * nx + (ny + 0.06f) * (ny + 0.06f));
                float rTheta = MathF.Atan2(ny + 0.06f, nx);
                float roseOuter = inside ? Gauss(rr - (0.26f + 0.045f * MathF.Cos(rTheta * 5f)), 0.022f) * 0.92f : 0f;
                float roseInner = inside ? Gauss(rr - (0.14f + 0.028f * MathF.Cos(rTheta * 3f + 0.9f)), 0.020f) * 0.86f : 0f;
                float roseCore = inside ? MathF.Exp(-rr * rr * 95f) * 0.78f : 0f;

                float alpha = MathF.Min(1f, fill + rim + innerRim + roseOuter + roseInner + roseCore);
                if (alpha <= 0.005f)
                    continue;

                float crest = MathF.Min(1f, roseOuter + roseInner + roseCore);
                float lum = MathF.Min(1f, 0.78f + 0.22f * MathF.Max(rim, crest));
                int idx = row + x * 4;
                bytes[idx] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 1] = (byte)(MathF.Min(1f, lum * (1f - crest * 0.18f)) * 255f + 0.5f);
                bytes[idx + 2] = (byte)(MathF.Min(1f, lum * (1f - crest * 0.12f)) * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>128x128 calligraphic rose glyph with twin thorn arcs matching prologue_scribe.png.</summary>
    private static ImageTexture BuildQuillGlyphTexture()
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
                float r = MathF.Sqrt(nx * nx + ny * ny);
                if (r > 0.96f)
                    continue;

                float theta = MathF.Atan2(ny, nx);
                // Layered spiral rose petals
                float p1 = Gauss(r - (0.44f + 0.08f * MathF.Cos(theta * 5f)), 0.026f);
                float p2 = Gauss(r - (0.28f + 0.05f * MathF.Cos(theta * 4f + 0.8f)), 0.024f);
                float p3 = Gauss(r - 0.14f, 0.024f) + MathF.Exp(-r * r * 68f) * 0.72f;

                // Flourish twin crescent arcs framing the rose
                float leftArc = Gauss(r - 0.72f, 0.020f) * SmoothStep(-0.1f, 0.6f, -nx);
                float rightArc = Gauss(r - 0.72f, 0.020f) * SmoothStep(-0.1f, 0.6f, nx);
                float thornTips = Gauss(r - 0.80f, 0.032f) * MathF.Pow(MathF.Max(0f, MathF.Cos(theta * 4f)), 10f) * 0.88f;

                float alpha = MathF.Min(1f, p1 + p2 * 0.92f + p3 + (leftArc + rightArc) * 0.78f + thornTips);
                alpha *= 1f - SmoothStep(0.88f, 0.96f, r);
                if (alpha <= 0.006f)
                    continue;

                float bright = MathF.Min(1f, 0.80f + 0.20f * alpha);
                int idx = row + x * 4;
                bytes[idx] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 1] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 2] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>128x128 luminous crescent moon with inner-arc twinkle star matching moonlit_cadence.png.</summary>
    private static ImageTexture BuildCrescentMoonTexture()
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
                float rOuter = MathF.Sqrt((nx + 0.08f) * (nx + 0.08f) + ny * ny);
                float rCut = MathF.Sqrt((nx - 0.24f) * (nx - 0.24f) + (ny + 0.06f) * (ny + 0.06f));

                float body = (1f - SmoothStep(0.70f, 0.78f, rOuter)) * SmoothStep(0.50f, 0.58f, rCut);
                float rim = Gauss(rOuter - 0.73f, 0.032f) * SmoothStep(0.50f, 0.62f, rCut) * 0.65f
                    + Gauss(rCut - 0.55f, 0.028f) * (1f - SmoothStep(0.70f, 0.79f, rOuter)) * 0.60f;

                Vector2 sd = new(nx - 0.34f, ny + 0.22f);
                float sr = sd.Length();
                float star = MathF.Exp(-sr * sr * 90f)
                    + Gauss(sd.X, 0.020f) * MathF.Exp(-MathF.Abs(sd.Y) * 11f) * 0.85f
                    + Gauss(sd.Y, 0.020f) * MathF.Exp(-MathF.Abs(sd.X) * 11f) * 0.85f;

                float alpha = MathF.Min(1f, body + rim * 0.70f + star * 0.90f);
                if (alpha <= 0.006f)
                    continue;

                float lum = MathF.Min(1f, 0.82f + 0.18f * MathF.Max(rim, star));
                int idx = row + x * 4;
                bytes[idx] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 1] = (byte)(MathF.Min(1f, lum * 0.98f) * 255f + 0.5f);
                bytes[idx + 2] = (byte)(MathF.Min(1f, lum * 0.92f + star * 0.08f) * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>128x128 arcane hourglass sigil with crossed gyroscope rings matching arcana_conduit.png.</summary>
    private static ImageTexture BuildHourglassSigilTexture()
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
                Vector2 p = new(nx, ny);

                // Top & bottom caps
                float capTop = (MathF.Abs(nx) <= 0.52f) ? Gauss(ny + 0.72f, 0.045f) : 0f;
                float capBot = (MathF.Abs(nx) <= 0.52f) ? Gauss(ny - 0.72f, 0.045f) : 0f;

                // Dual triangular glass bulbs meeting at (0,0)
                float leftUpper = Gauss(DistToSegment(p, new(-0.42f, -0.68f), new(0f, 0f)), 0.025f);
                float rightUpper = Gauss(DistToSegment(p, new(0.42f, -0.68f), new(0f, 0f)), 0.025f);
                float leftLower = Gauss(DistToSegment(p, new(-0.42f, 0.68f), new(0f, 0f)), 0.025f);
                float rightLower = Gauss(DistToSegment(p, new(0.42f, 0.68f), new(0f, 0f)), 0.025f);
                float fillUpper = (ny >= -0.64f && ny <= -0.02f && MathF.Abs(nx) <= MathF.Abs(ny) * 0.60f) ? 0.24f : 0f;
                float fillLower = (ny >= 0.08f && ny <= 0.66f && MathF.Abs(nx) <= MathF.Abs(ny) * 0.58f) ? 0.34f : 0f;

                // Crossed tilted gyroscope rings
                float g1x = nx * 0.82f + ny * 0.57f;
                float g1y = (-nx * 0.57f + ny * 0.82f) * 2.2f;
                float g2x = nx * 0.82f - ny * 0.57f;
                float g2y = (nx * 0.57f + ny * 0.82f) * 2.2f;
                float gyro1 = Gauss(MathF.Sqrt(g1x * g1x + g1y * g1y) - 0.74f, 0.026f) * 0.88f;
                float gyro2 = Gauss(MathF.Sqrt(g2x * g2x + g2y * g2y) - 0.74f, 0.026f) * 0.88f;
                float neckGlow = MathF.Exp(-(nx * nx + ny * ny) * 48f) * 0.78f;

                float alpha = MathF.Min(1f, capTop + capBot + leftUpper + rightUpper + leftLower + rightLower + fillUpper + fillLower + gyro1 + gyro2 + neckGlow);
                if (alpha <= 0.006f)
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

    /// <summary>256x256 barbed crimson rose thorn crown ring matching thorn_aura.png.</summary>
    private static ImageTexture BuildThornCrownTexture()
    {
        const int size = 256;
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
                if (r > 0.99f || r < 0.36f)
                    continue;

                float theta = MathF.Atan2(ny, nx);
                // Intertwined double vine loops
                float r1 = 0.68f + 0.055f * MathF.Sin(theta * 5f);
                float r2 = 0.68f - 0.055f * MathF.Sin(theta * 5f + 0.9f);
                float vine = Gauss(r - r1, 0.030f) + Gauss(r - r2, 0.026f) * 0.85f;

                // 10 outward pointed thorns around crown perimeter
                float spikeWave = MathF.Pow(MathF.Max(0f, MathF.Cos(theta * 5f)), 8f);
                float thorn = (r >= 0.68f && r <= 0.94f)
                    ? (1f - SmoothStep(0.0f, 0.14f, MathF.Abs(r - (0.68f + spikeWave * 0.24f)))) * spikeWave * 1.15f
                    : 0f;
                float outerSpike = Gauss(r - 0.72f - spikeWave * 0.20f, 0.022f) * spikeWave * 0.95f;

                // 4 rose blossoms placed at cardinal angles
                float roses = 0f;
                for (int k = 0; k < 4; k++)
                {
                    float a = k * (MathF.PI * 0.5f);
                    float dx = nx - MathF.Cos(a) * 0.68f;
                    float dy = ny - MathF.Sin(a) * 0.68f;
                    float rr = MathF.Sqrt(dx * dx + dy * dy);
                    if (rr < 0.16f)
                        roses = MathF.Max(roses, 1f - SmoothStep(0.08f, 0.14f, rr) + MathF.Exp(-rr * rr * 220f) * 0.4f);
                }

                float alpha = MathF.Min(1f, vine + thorn * 0.90f + outerSpike + roses);
                alpha *= 1f - SmoothStep(0.92f, 0.99f, r);
                if (alpha <= 0.006f)
                    continue;

                float lum = MathF.Min(1f, 0.78f + 0.22f * MathF.Max(roses, outerSpike));
                int idx = row + x * 4;
                bytes[idx] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 1] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 2] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>256x256 ornate magnifying lens ring with diagonal crystal glint matching aether_lens.png.</summary>
    private static ImageTexture BuildLensRingTexture()
    {
        const int size = 256;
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
                if (r > 0.99f)
                    continue;

                float theta = MathF.Atan2(ny, nx);
                float bezelOuter = Gauss(r - 0.78f, 0.042f) + Gauss(r - 0.78f, 0.088f) * 0.28f;
                float bezelInner = Gauss(r - 0.66f, 0.018f) * 0.85f;
                float filigree = Gauss(r - 0.72f, 0.025f) * MathF.Pow(MathF.Max(0f, MathF.Cos(theta * 12f)), 4f) * 0.78f;
                float reticle = (Gauss(nx, 0.012f) + Gauss(ny, 0.012f)) * (1f - SmoothStep(0.58f, 0.65f, r)) * 0.35f;
                float glint = (1f - SmoothStep(0.56f, 0.66f, r)) * Gauss(nx * 0.75f + ny * 0.66f + 0.22f, 0.085f) * 0.55f;
                float glassFill = (1f - SmoothStep(0.58f, 0.66f, r)) * 0.14f;

                float alpha = MathF.Min(1f, bezelOuter + bezelInner + filigree + reticle + glint + glassFill);
                alpha *= 1f - SmoothStep(0.92f, 0.99f, r);
                if (alpha <= 0.005f)
                    continue;

                float lum = MathF.Min(1f, 0.80f + 0.20f * MathF.Max(bezelOuter, glint));
                int idx = row + x * 4;
                bytes[idx] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 1] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 2] = 255;
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>256x256 multi-arm polar spiral vortex matching petal_cyclone.png and tempest VFX.</summary>
    private static ImageTexture BuildCycloneVortexTexture()
    {
        const int size = 256;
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
                if (r > 0.99f || r < 0.04f)
                    continue;

                float theta = MathF.Atan2(ny, nx);
                float spiral1 = MathF.Pow(0.5f + 0.5f * MathF.Sin(theta * 4f + r * 9.5f), 3.0f);
                float spiral2 = MathF.Pow(0.5f + 0.5f * MathF.Cos(theta * 3f + r * 12.0f), 3.6f) * 0.72f;
                float env = SmoothStep(0.06f, 0.28f, r) * (1f - SmoothStep(0.68f, 0.98f, r));
                float alpha = MathF.Min(1f, (spiral1 + spiral2) * env * 1.15f + Gauss(r - 0.30f, 0.06f) * 0.22f);
                if (alpha <= 0.005f)
                    continue;

                float lum = MathF.Min(1f, 0.76f + 0.24f * spiral1);
                int idx = row + x * 4;
                bytes[idx] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 1] = (byte)(lum * 255f + 0.5f);
                bytes[idx + 2] = 255;
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>256x256 full-screen radial edge vignette.</summary>
    private static ImageTexture BuildVignetteTexture()
    {
        const int size = 256;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float r = MathF.Sqrt(nx * nx * 0.85f + ny * ny * 1.10f);
                float alpha = SmoothStep(0.42f, 1.12f, r) * 0.90f;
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

    /// <summary>128x128 tilted luminous grimoire spell-page with golden border and glowing glyph lines.</summary>
    private static ImageTexture BuildGrimoirePageTexture()
    {
        const int size = 128;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];
        const float cosA = 0.9659f;
        const float sinA = 0.2588f;

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float rx = nx * cosA + ny * sinA;
                float ry = -nx * sinA + ny * cosA;
                float dx = MathF.Abs(rx) - 0.44f;
                float dy = MathF.Abs(ry) - 0.58f;
                float box = MathF.Max(dx, dy);
                if (box > 0.14f)
                    continue;

                float body = (1f - SmoothStep(-0.02f, 0.02f, box)) * 0.72f;
                float border = Gauss(box + 0.045f, 0.018f) * 0.95f;
                float innerBorder = Gauss(box + 0.11f, 0.010f) * 0.55f;

                float lines = 0f;
                if (MathF.Abs(rx) < 0.28f && ry > -0.36f && ry < 0.36f)
                {
                    float rowWave = MathF.Pow(MathF.Max(0f, MathF.Sin((ry + 0.36f) * 28f)), 10f);
                    float dash = 0.55f + 0.45f * MathF.Cos(rx * 18f + ry * 12f);
                    lines = rowWave * dash * 0.70f;
                }

                float glow = (1f - SmoothStep(0.0f, 0.14f, MathF.Max(0f, box))) * 0.24f;
                float alpha = MathF.Min(1f, MathF.Max(body, MathF.Max(border, innerBorder)) + lines + glow);
                if (alpha <= 0.004f)
                    continue;

                float bright = MathF.Min(1f, 0.84f + 0.16f * MathF.Max(border, lines));
                int idx = row + x * 4;
                bytes[idx] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 1] = (byte)(MathF.Min(1f, bright * 0.96f) * 255f + 0.5f);
                bytes[idx + 2] = (byte)(MathF.Min(1f, 0.84f + 0.16f * lines) * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>128x256 razor-sharp crystalline rose-petal dagger/blade with white-hot spine & rose-guard hilt.</summary>
    private static ImageTexture BuildRoseBladeTexture()
    {
        const int w = 128;
        const int h = 256;
        const float halfW = (w - 1) * 0.5f;
        const float halfH = (h - 1) * 0.5f;
        var bytes = new byte[w * h * 4];

        for (int y = 0; y < h; y++)
        {
            float ny = (y - halfH) / halfH;
            int row = y * w * 4;
            for (int x = 0; x < w; x++)
            {
                float nx = (x - halfW) / halfW;
                float ax = MathF.Abs(nx);

                float bladeMask = 0f;
                float spine = 0f;
                float bevel = 0f;
                if (ny >= -0.94f && ny <= 0.36f)
                {
                    float u = (ny + 0.94f) / 1.30f;
                    float bladeW = MathF.Sin(MathF.Pow(u, 0.72f) * MathF.PI * 0.82f) * 0.34f;
                    bladeW = MathF.Max(bladeW, 0.0f);
                    bladeMask = 1f - SmoothStep(bladeW - 0.025f, bladeW + 0.03f, ax);
                    spine = Gauss(nx, 0.038f) * (1f - SmoothStep(0.28f, 0.36f, ny)) * 1.1f;
                    bevel = Gauss(ax - bladeW * 0.82f, 0.030f) * 0.75f;
                }

                float gx = nx;
                float gy = (ny - 0.38f) * 2.2f;
                float gr = MathF.Sqrt(gx * gx + gy * gy);
                float gAng = MathF.Atan2(gy, gx);
                float guardR = 0.28f + 0.14f * MathF.Abs(MathF.Cos(gAng));
                float guard = (1f - SmoothStep(guardR - 0.04f, guardR + 0.04f, gr)) * 0.92f;

                float hilt = 0f;
                if (ny >= 0.40f && ny <= 0.80f)
                    hilt = (1f - SmoothStep(0.055f, 0.085f, ax)) * 0.82f;
                float pommel = MathF.Exp(-((nx * nx) + (ny - 0.84f) * (ny - 0.84f)) * 95f) * 0.95f;

                float aura = MathF.Exp(-ax * ax * 16f) * (1f - SmoothStep(-0.96f, -0.78f, MathF.Abs(ny))) * 0.28f;
                float alpha = MathF.Min(1f, MathF.Max(bladeMask, MathF.Max(guard, MathF.Max(hilt, pommel))) + spine * 0.40f + aura);
                if (alpha <= 0.004f)
                    continue;

                float coreWhite = MathF.Min(1f, spine + pommel * 0.7f);
                float rCol = 1.0f;
                float gCol = MathF.Min(1f, 0.34f + 0.66f * coreWhite + 0.22f * bevel);
                float bCol = MathF.Min(1f, 0.48f + 0.52f * coreWhite + 0.18f * bevel);
                int idx = row + x * 4;
                bytes[idx] = (byte)(rCol * 255f + 0.5f);
                bytes[idx + 1] = (byte)(gCol * 255f + 0.5f);
                bytes[idx + 2] = (byte)(bCol * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>128x128 faceted hexagonal prismatic crystal shard with sharp specular edge.</summary>
    private static ImageTexture BuildCrystalShardTexture()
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
                float ax = MathF.Abs(nx) * 1.45f;
                float ay = MathF.Abs(ny);
                float hex = MathF.Max(ax, ax * 0.5f + ay * 0.72f);
                if (hex > 0.90f)
                    continue;

                float body = (1f - SmoothStep(0.68f, 0.74f, hex)) * 0.78f;
                float rim = Gauss(hex - 0.70f, 0.032f) * 1.0f;
                float facet = Gauss(nx - ny * 0.25f, 0.045f) * (1f - SmoothStep(0.65f, 0.72f, hex)) * 0.75f;
                float spec = MathF.Exp(-((nx + 0.14f) * (nx + 0.14f) + (ny + 0.28f) * (ny + 0.28f)) * 18f) * 0.85f;
                float glow = MathF.Exp(-hex * hex * 3.8f) * 0.28f;

                float alpha = MathF.Min(1f, MathF.Max(body, rim) + spec * 0.45f + glow);
                if (alpha <= 0.004f)
                    continue;

                float bright = MathF.Min(1f, 0.78f + 0.22f * MathF.Max(rim, MathF.Max(facet, spec)));
                int idx = row + x * 4;
                bytes[idx] = (byte)(bright * 255f + 0.5f);
                bytes[idx + 1] = (byte)(MathF.Min(1f, bright * 1.02f) * 255f + 0.5f);
                bytes[idx + 2] = 255;
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>256x128 curved thorny briar vine arc with sharp thorns and miniature rosebuds.</summary>
    private static ImageTexture BuildThornVineArcTexture()
    {
        const int w = 256;
        const int h = 128;
        const float halfW = (w - 1) * 0.5f;
        const float halfH = (h - 1) * 0.5f;
        var bytes = new byte[w * h * 4];

        for (int y = 0; y < h; y++)
        {
            float ny = (y - halfH) / halfH;
            int row = y * w * 4;
            for (int x = 0; x < w; x++)
            {
                float nx = (x - halfW) / halfW;
                if (MathF.Abs(nx) > 0.96f)
                    continue;

                float env = 1f - SmoothStep(0.76f, 0.96f, MathF.Abs(nx));
                float vineY = -0.28f * (1f - nx * nx) + MathF.Sin(nx * 5.2f) * 0.14f;
                float dVine = MathF.Abs(ny - vineY);
                float stem = Gauss(dVine, 0.042f) * env;
                float stemGlow = Gauss(dVine, 0.095f) * 0.28f * env;

                float thorn = 0f;
                for (int t = 0; t < 7; t++)
                {
                    float tx = -0.72f + t * 0.24f;
                    float ty = -0.28f * (1f - tx * tx) + MathF.Sin(tx * 5.2f) * 0.14f;
                    float side = (t & 1) == 0 ? -1f : 1f;
                    var a = new Vector2(tx, ty);
                    var b = new Vector2(tx + side * 0.06f, ty + side * 0.28f);
                    float d = DistToSegment(new Vector2(nx, ny), a, b);
                    float along = Math.Clamp(((nx - a.X) * (b.X - a.X) + (ny - a.Y) * (b.Y - a.Y)) / 0.082f, 0f, 1f);
                    thorn = MathF.Max(thorn, Gauss(d, MathF.Max(0.012f, 0.036f * (1f - along * 0.85f))) * env);
                }

                float bud = 0f;
                foreach (float bx in new[] { -0.42f, 0.0f, 0.44f })
                {
                    float by = -0.28f * (1f - bx * bx) + MathF.Sin(bx * 5.2f) * 0.14f;
                    float dBud = MathF.Sqrt((nx - bx) * (nx - bx) + (ny - by) * (ny - by));
                    bud = MathF.Max(bud, MathF.Exp(-dBud * dBud * 165f) * 0.96f);
                }

                float alpha = MathF.Min(1f, stem + stemGlow + thorn * 0.95f + bud);
                if (alpha <= 0.004f)
                    continue;

                float isBud = MathF.Min(1f, bud * 1.15f);
                float rCol = MathF.Min(1f, 0.56f + 0.44f * isBud + 0.28f * thorn);
                float gCol = MathF.Min(1f, 0.96f - 0.54f * isBud);
                float bCol = MathF.Min(1f, 0.62f + 0.16f * isBud);
                int idx = row + x * 4;
                bytes[idx] = (byte)(rCol * 255f + 0.5f);
                bytes[idx + 1] = (byte)(gCol * 255f + 0.5f);
                bytes[idx + 2] = (byte)(bCol * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>128x128 fine celestial 8-ray compass star with hairline cross-flare.</summary>
    private static ImageTexture BuildConstellationNodeTexture()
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
                float r = MathF.Sqrt(nx * nx + ny * ny);
                if (r > 0.98f)
                    continue;

                float ax = MathF.Abs(nx);
                float ay = MathF.Abs(ny);
                float diag1 = MathF.Abs(nx + ny) * 0.70710678f;
                float diag2 = MathF.Abs(nx - ny) * 0.70710678f;

                float mainCross = (Gauss(ax, 0.018f) * (1f - SmoothStep(0.55f, 0.96f, ay))
                    + Gauss(ay, 0.018f) * (1f - SmoothStep(0.55f, 0.96f, ax))) * 1.0f;
                float diagCross = (Gauss(diag1, 0.016f) + Gauss(diag2, 0.016f))
                    * (1f - SmoothStep(0.32f, 0.62f, r)) * 0.78f;
                float halo = Gauss(r - 0.16f, 0.012f) * 0.72f;
                float core = MathF.Exp(-r * r * 58f) * 1.1f;
                float alpha = MathF.Min(1f, mainCross + diagCross + halo + core);
                alpha *= 1f - SmoothStep(0.92f, 0.98f, r);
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

    /// <summary>256x256 high-contrast anamorphic horizontal lens flare + 8-point starburst center.</summary>
    private static ImageTexture BuildCrossFlareTexture()
    {
        const int size = 256;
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
                float ax = MathF.Abs(nx);
                float ay = MathF.Abs(ny);
                float d1 = MathF.Abs(nx + ny) * 0.70710678f;
                float d2 = MathF.Abs(nx - ny) * 0.70710678f;

                float anamorphic = Gauss(ay, 0.022f) * MathF.Exp(-ax * ax * 1.4f) * 1.15f
                    + Gauss(ay, 0.068f) * MathF.Exp(-ax * ax * 2.2f) * 0.42f;
                float vertical = Gauss(ax, 0.020f) * MathF.Exp(-ay * ay * 3.8f) * 0.85f;
                float diag = (Gauss(d1, 0.018f) + Gauss(d2, 0.018f)) * MathF.Exp(-r * r * 5.2f) * 0.72f;
                float core = MathF.Exp(-r * r * 28f) * 1.25f + MathF.Exp(-r * r * 7.5f) * 0.36f;

                float alpha = MathF.Min(1f, anamorphic + vertical + diag + core);
                alpha *= (1f - SmoothStep(0.92f, 1.0f, ax)) * (1f - SmoothStep(0.92f, 1.0f, ay));
                if (alpha <= 0.004f)
                    continue;

                float hot = MathF.Min(1f, core + anamorphic * 0.45f);
                int idx = row + x * 4;
                bytes[idx] = 255;
                bytes[idx + 1] = (byte)(MathF.Min(1f, 0.90f + 0.10f * hot) * 255f + 0.5f);
                bytes[idx + 2] = (byte)(MathF.Min(1f, 0.94f + 0.06f * hot) * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>128x128 glowing twin beamed eighth notes (♫) with soft outer halo and bright core.</summary>
    private static ImageTexture BuildDoubleNoteTexture()
    {
        const int size = 128;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        Vector2 h1 = new(-0.36f, 0.42f);
        Vector2 h2 = new(0.32f, 0.28f);
        Vector2 s1Top = new(-0.20f, -0.44f);
        Vector2 s2Top = new(0.48f, -0.58f);

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                Vector2 p = new(nx, ny);

                // Tilted oval note heads
                Vector2 q1 = p - h1;
                float r1 = MathF.Sqrt(MathF.Pow(q1.X * 0.92f + q1.Y * 0.38f, 2f) / 0.048f + MathF.Pow(-q1.X * 0.38f + q1.Y * 0.92f, 2f) / 0.028f);
                Vector2 q2 = p - h2;
                float r2 = MathF.Sqrt(MathF.Pow(q2.X * 0.92f + q2.Y * 0.38f, 2f) / 0.048f + MathF.Pow(-q2.X * 0.38f + q2.Y * 0.92f, 2f) / 0.028f);
                float heads = MathF.Max(1f - SmoothStep(0.82f, 1.08f, r1), 1f - SmoothStep(0.82f, 1.08f, r2));

                float dStem1 = DistToSegment(p, new Vector2(-0.20f, 0.38f), s1Top);
                float dStem2 = DistToSegment(p, new Vector2(0.48f, 0.24f), s2Top);
                float dBeam1 = DistToSegment(p, s1Top, s2Top);
                float dBeam2 = DistToSegment(p, s1Top + new Vector2(0f, 0.16f), s2Top + new Vector2(0f, 0.16f));

                float stems = MathF.Max(1f - SmoothStep(0.036f, 0.068f, dStem1), 1f - SmoothStep(0.036f, 0.068f, dStem2));
                float beams = MathF.Max(1f - SmoothStep(0.048f, 0.082f, dBeam1), 1f - SmoothStep(0.040f, 0.072f, dBeam2));
                float body = MathF.Min(1f, MathF.Max(heads, MathF.Max(stems, beams)));
                float glow = MathF.Min(1f,
                    Gauss(dStem1, 0.11f) * 0.28f + Gauss(dStem2, 0.11f) * 0.28f
                    + Gauss(dBeam1, 0.12f) * 0.34f
                    + MathF.Exp(-r1 * r1 * 1.4f) * 0.30f + MathF.Exp(-r2 * r2 * 1.4f) * 0.30f);

                float alpha = MathF.Min(1f, body + glow * 0.72f);
                if (alpha <= 0.004f)
                    continue;

                float core = MathF.Min(1f, body * 1.15f);
                int idx = row + x * 4;
                bytes[idx] = 255;
                bytes[idx + 1] = (byte)(MathF.Min(1f, 0.90f + 0.10f * core) * 255f + 0.5f);
                bytes[idx + 2] = (byte)(MathF.Min(1f, 0.86f + 0.14f * core) * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>128x128 luminous treble clef (𝄞) crafted from clean parametric curves.</summary>
    private static ImageTexture BuildTrebleClefTexture()
    {
        const int size = 128;
        const float half = (size - 1) * 0.5f;
        var bytes = new byte[size * size * 4];

        Vector2[] spine =
        [
            new(-0.08f, -0.78f),
            new(0.14f, -0.68f),
            new(0.22f, -0.44f),
            new(0.08f, -0.18f),
            new(-0.18f, 0.04f),
            new(-0.30f, 0.28f),
            new(-0.16f, 0.48f),
            new(0.14f, 0.46f),
            new(0.32f, 0.26f),
            new(0.24f, 0.02f),
            new(0.02f, -0.02f),
            new(-0.10f, 0.14f),
            new(-0.02f, 0.28f),
        ];

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                Vector2 p = new(nx, ny);

                float d = DistToSegment(p, new Vector2(0.04f, -0.82f), new Vector2(-0.04f, 0.72f));
                for (int i = 0; i < spine.Length - 1; i++)
                    d = MathF.Min(d, DistToSegment(p, spine[i], spine[i + 1]));
                // Bottom curl dot
                float dHook = DistToSegment(p, new Vector2(-0.04f, 0.72f), new Vector2(-0.22f, 0.80f));
                d = MathF.Min(d, dHook);
                float dDot = (p - new Vector2(-0.25f, 0.76f)).Length();

                float body = MathF.Max(1f - SmoothStep(0.048f, 0.082f, d), 1f - SmoothStep(0.08f, 0.12f, dDot));
                float glow = Gauss(d, 0.12f) * 0.42f + Gauss(dDot, 0.15f) * 0.30f;
                float alpha = MathF.Min(1f, body + glow);
                if (alpha <= 0.004f)
                    continue;

                float core = MathF.Min(1f, body * 1.15f);
                int idx = row + x * 4;
                bytes[idx] = 255;
                bytes[idx + 1] = (byte)(MathF.Min(1f, 0.88f + 0.12f * core) * 255f + 0.5f);
                bytes[idx + 2] = (byte)(MathF.Min(1f, 0.76f + 0.24f * core) * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>192x192 ornate 12-tooth antique gold mechanical arcane gear (for Grimoire Overclock).</summary>
    private static ImageTexture BuildClockGearTexture()
    {
        const int size = 192;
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
                if (r > 0.99f)
                    continue;

                float ang = MathF.Atan2(ny, nx);
                float teethWave = MathF.Cos(ang * 12f);
                float outerR = 0.78f + SmoothStep(-0.18f, 0.25f, teethWave) * 0.17f;

                float ringOuter = (1f - SmoothStep(outerR - 0.025f, outerR + 0.015f, r)) * SmoothStep(0.54f, 0.58f, r);
                float rimBezel = Gauss(r - 0.74f, 0.016f) * 0.95f + Gauss(r - 0.58f, 0.016f) * 0.85f;
                float hub = (1f - SmoothStep(0.24f, 0.28f, r)) * SmoothStep(0.11f, 0.14f, r);
                float spokeWave = MathF.Abs(MathF.Sin(ang * 3f));
                float spokes = (1f - SmoothStep(0.12f, 0.17f, spokeWave)) * SmoothStep(0.22f, 0.26f, r) * (1f - SmoothStep(0.56f, 0.60f, r));

                float body = MathF.Min(1f, MathF.Max(ringOuter, MathF.Max(hub, spokes)));
                float shine = MathF.Min(1f, rimBezel + (0.5f + 0.5f * MathF.Sin(ang * 2f - 0.8f)) * 0.35f * body);
                float alpha = MathF.Min(1f, body + rimBezel * 0.65f);
                if (alpha <= 0.004f)
                    continue;

                float rCol = MathF.Min(1f, 0.96f + 0.04f * shine);
                float gCol = MathF.Min(1f, 0.74f + 0.24f * shine);
                float bCol = MathF.Min(1f, 0.28f + 0.52f * shine);
                int idx = row + x * 4;
                bytes[idx] = (byte)(rCol * 255f + 0.5f);
                bytes[idx + 1] = (byte)(gCol * 255f + 0.5f);
                bytes[idx + 2] = (byte)(bCol * 255f + 0.5f);
                bytes[idx + 3] = (byte)(alpha * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(size, size, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>128x256 crimson-thorn gold-tipped execution lance (for Rose Execution).</summary>
    private static ImageTexture BuildRoseLanceTexture()
    {
        const int w = 128;
        const int h = 256;
        var bytes = new byte[w * h * 4];

        for (int y = 0; y < h; y++)
        {
            float ny = (y / (float)(h - 1)) * 2f - 1f; // -1 top (pommel) -> +1 bottom (tip)
            int row = y * w * 4;
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (float)(w - 1)) * 2f - 1f;
                float ax = MathF.Abs(nx);

                // Slender thorn shaft from -0.92..+0.42
                float shaftHalfW = ny < 0.42f ? 0.068f : 0f;
                float shaft = ny > -0.92f && ny < 0.46f ? 1f - SmoothStep(shaftHalfW * 0.72f, shaftHalfW + 0.032f, ax) : 0f;

                // Gold cross-star guard at ny ~= 0.42
                float guardY = MathF.Abs(ny - 0.42f);
                float guardW = MathF.Max(0f, 0.52f * (1f - guardY / 0.14f));
                float guard = guardY < 0.14f ? 1f - SmoothStep(guardW * 0.78f, guardW + 0.03f, ax) : 0f;

                // Sharp lance tip from +0.42..+0.96
                float tipFrac = Math.Clamp((ny - 0.42f) / 0.54f, 0f, 1f);
                float tipHalfW = (1f - tipFrac) * 0.24f;
                float tip = ny >= 0.42f && ny <= 0.96f ? 1f - SmoothStep(tipHalfW * 0.75f, tipHalfW + 0.035f, ax) : 0f;

                // Two small rose emblems along shaft
                float dRose1 = (new Vector2(nx + 0.08f, (ny + 0.45f) * 2f)).Length();
                float dRose2 = (new Vector2(nx - 0.08f, (ny + 0.02f) * 2f)).Length();
                float roses = MathF.Max(1f - SmoothStep(0.16f, 0.21f, dRose1), 1f - SmoothStep(0.18f, 0.23f, dRose2));

                // Side thorns
                float thorn = 0f;
                if (ny > -0.78f && ny < 0.30f)
                {
                    float tw = (ny + 0.78f) * 7.5f;
                    float local = tw - MathF.Floor(tw);
                    float side = ((int)MathF.Floor(tw) & 1) == 0 ? 1f : -1f;
                    if (nx * side > 0.04f && nx * side < 0.22f && local > 0.32f && local < 0.62f)
                        thorn = MathF.Max(0f, 1f - MathF.Abs(local - 0.47f) / 0.15f);
                }

                float body = MathF.Min(1f, MathF.Max(MathF.Max(shaft, tip), MathF.Max(guard, MathF.Max(roses, thorn))));
                if (body <= 0.004f)
                    continue;

                float isGold = MathF.Min(1f, MathF.Max(guard, tip));
                float isRose = MathF.Min(1f, roses + shaft * 0.8f);
                float whiteCore = MathF.Exp(-ax * ax * 90f) * (ny >= -0.85f && ny <= 0.92f ? 0.55f : 0f);

                float rCol = MathF.Min(1f, 0.96f * isGold + 0.95f * isRose * (1f - isGold) + whiteCore);
                float gCol = MathF.Min(1f, 0.82f * isGold + 0.18f * isRose * (1f - isGold) + whiteCore);
                float bCol = MathF.Min(1f, 0.32f * isGold + 0.32f * isRose * (1f - isGold) + whiteCore);
                int idx = row + x * 4;
                bytes[idx] = (byte)(rCol * 255f + 0.5f);
                bytes[idx + 1] = (byte)(gCol * 255f + 0.5f);
                bytes[idx + 2] = (byte)(bCol * 255f + 0.5f);
                bytes[idx + 3] = (byte)(body * 255f + 0.5f);
            }
        }

        using var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    private static float Gauss(float d, float sigma) =>
        MathF.Exp(-(d * d) / (2f * sigma * sigma));

    private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq <= 1e-6f)
            return (p - a).Length();
        float t = Math.Clamp((p - a).Dot(ab) / lenSq, 0f, 1f);
        return (p - (a + ab * t)).Length();
    }

    public static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
