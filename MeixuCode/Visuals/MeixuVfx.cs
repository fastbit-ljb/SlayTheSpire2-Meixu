using System;
using System.Collections.Generic;
using Godot;
using Meixu.Mechanics;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace Meixu.Visuals;

/// <summary>
/// Two-tier procedural anime mage VFX engine for Meixu (玫叙):
/// - Tier 1 (Standard / Low-cost cards): refined classical magic — crisp small circles, trajectories,
///   runes, petals, shader-flowing barriers, zero screen shake, zero full-screen darkening.
/// - Tier 2 (Climax / Finisher cards: WovenSpell, RoseJudgment, PentagramSeal, CrimsonStarfall, ArcanaBeam):
///   high-contrast Japanese anime 3-phase climax — brief charge dim (0.08~0.12s) -> white-core slash/beam/
///   celestial pillar/pentagram detonation + moderate ScreenShake -> sparkling afterglow decay.
/// All anchors derive dynamically from %Bounds without overlapping HP bars, Block badges, or enemy intents.
/// Zero external assets, zero custom Godot Node subclasses, deterministic visual PRNG, auto-cleanup on exit.
/// </summary>
internal static partial class MeixuVfx
{
    private const int MaxActiveEffects = 36;
    private const int CurveSteps = 22;

    private static readonly Color RoseColor = new(0.95f, 0.22f, 0.42f, 1f);
    private static readonly Color RoseCore = new(1.00f, 0.88f, 0.92f, 1f);
    private static readonly Color GleamColor = new(1.00f, 0.82f, 0.34f, 1f);
    private static readonly Color GleamCore = new(1.00f, 0.97f, 0.86f, 1f);
    private static readonly Color AetherColor = new(0.36f, 0.84f, 1.00f, 1f);
    private static readonly Color AetherCore = new(0.88f, 0.98f, 1.00f, 1f);
    private static readonly Color EmeraldThorn = new(0.24f, 0.78f, 0.46f, 1f);
    private static readonly Color DarkObsidian = new(0.08f, 0.015f, 0.05f, 0.92f);

    private static readonly List<ActiveFx> Active = [];
    private static SceneTree? _boundTree;
    private static Action? _tickCallback;
    private static uint _visualSeed = 0x4D454958u;
    private static int _roseBladeComboIdx;
    private static ulong _lastCastTickMsec;
    private static int _castChainStep;

    private static readonly Vector2[] GroundChainOffsets =
    [
        Vector2.Zero,
        new Vector2(-24f, -6f),
        new Vector2(26f, -8f),
        new Vector2(-16f, 10f),
        new Vector2(20f, 8f),
        new Vector2(0f, -14f),
    ];

    private static readonly float[] GroundChainScales = [1.00f, 1.18f, 0.88f, 1.28f, 0.96f, 1.14f];

    private static readonly Vector2[] AirChainOffsets =
    [
        Vector2.Zero,
        new Vector2(16f, -22f),
        new Vector2(-14f, -30f),
        new Vector2(22f, 12f),
        new Vector2(-18f, 10f),
        new Vector2(8f, -38f),
    ];

    private static readonly float[] AirChainScales = [1.00f, 1.16f, 0.92f, 1.24f, 1.04f, 1.14f];

    private static (Vector2 Offset, float ScaleMult, float ExtraDur) NextCastChainSlot(bool ground)
    {
        ulong now = Time.GetTicksMsec();
        if (_lastCastTickMsec != 0 && now - _lastCastTickMsec <= 2400UL)
            _castChainStep++;
        else
            _castChainStep = 0;
        _lastCastTickMsec = now;

        int slot = _castChainStep % 6;
        if (ground)
            return (GroundChainOffsets[slot], GroundChainScales[slot], _castChainStep > 0 ? 0.26f : 0.14f);
        return (AirChainOffsets[slot], AirChainScales[slot], _castChainStep > 0 ? 0.20f : 0.10f);
    }

    public enum ChannelStyle
    {
        AlchemicalInfusion,
        AlchemyBrew,
        AstralSurge,
        GrimoireResonance,
        StarlightTonic,
        QuillFlourish,
        InvertVerse,
    }

    public enum ShieldStyle
    {
        Defend,
        CrimsonMantle,
        WitchHatWard,
        ThornGarden,
        ReciteVerse,
    }

    public enum WandShotStyle
    {
        Strike,
        RoseInscription,
        ThornStarbolt,
        RoseDart,
        StarlightSlash,
    }

    // ==================== BASE & INSTANCE CLASSES ====================

    private abstract class ActiveFx
    {
        public required Node2D Root;
        public float Delay;
        public float Age;
        public float Duration;
        public bool IsAlive => GodotObject.IsInstanceValid(Root);

        public void FreeNodes()
        {
            if (GodotObject.IsInstanceValid(Root))
                Root.QueueFree();
        }

        public abstract void Step(float dt);
    }

    private sealed class Mote
    {
        public required Sprite2D Sprite;
        public Vector2 Pos;
        public Vector2 Vel;
        public float Gravity;
        public float Drag;
        public float Spin;
        public float BaseScale;
        public Color Tint;
        public bool StreakVelocity;
    }

    private sealed class BeamImpactFx : ActiveFx
    {
        public required Line2D OuterLine;
        public required Line2D CoreLine;
        public Line2D? HelixLine;
        public required Sprite2D CastCircle;
        public Sprite2D? ProjectileHead;
        public bool OrientProjectileToTangent;
        public float ProjectileSpin;
        public required Node2D ImpactRoot;
        public required Sprite2D ImpactSlash1;
        public Sprite2D? ImpactSlash2;
        public required Sprite2D ImpactRing;
        public Sprite2D? ImpactStar;
        public Line2D? ConstellationLines;
        public Sprite2D[]? ConstellationNodes;
        public required List<Mote> Motes;
        public Vector2 EndLocal;
        public Vector2 Ctrl1;
        public Vector2 Ctrl2;
        public Vector2 Normal;
        public float TravelDuration;
        public float WaveAmp;
        public float SlashScaleMax;
        public float CastScaleMax = 0.68f;
        public bool ImpactShown;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float travelT = Math.Clamp(Age / TravelDuration, 0f, 1f);
            float headS = 1f - MathF.Pow(1f - travelT, 2.4f);
            float tailS = MeixuVfxTextures.SmoothStep(0.28f, 0.96f, t);

            float castA = MeixuVfxTextures.SmoothStep(0f, 0.12f, t) * (1f - MeixuVfxTextures.SmoothStep(0.32f, 0.82f, t));
            CastCircle.Rotation += dt * 3.4f;
            CastCircle.Scale = Vector2.One * Mathf.Lerp(CastScaleMax * 0.45f, CastScaleMax, 1f - MathF.Pow(1f - t, 2.5f));
            CastCircle.Modulate = WithAlpha(CastCircle.Modulate, castA * 0.90f);

            float beamA = MeixuVfxTextures.SmoothStep(0f, 0.08f, t) * (1f - MeixuVfxTextures.SmoothStep(0.42f, 1.0f, t));
            if (headS > tailS + 0.01f && beamA > 0.01f)
            {
                var pts = new Vector2[CurveSteps];
                Vector2[]? helixPts = HelixLine is not null ? new Vector2[CurveSteps] : null;
                for (int i = 0; i < CurveSteps; i++)
                {
                    float frac = i / (float)(CurveSteps - 1);
                    float s = Mathf.Lerp(tailS, headS, frac);
                    Vector2 p = EvalCubic(Vector2.Zero, Ctrl1, Ctrl2, EndLocal, s);
                    float env = MathF.Sin(s * MathF.PI);
                    float wave = MathF.Sin(s * 10f - Age * 36f) * WaveAmp * env;
                    pts[i] = p + Normal * wave;
                    if (helixPts is not null)
                        helixPts[i] = pts[i] + Normal * (MathF.Cos(s * 18f - Age * 44f) * 18f * env);
                }

                OuterLine.Points = pts;
                CoreLine.Points = pts;
                OuterLine.DefaultColor = WithAlpha(OuterLine.DefaultColor, beamA * 0.90f);
                CoreLine.DefaultColor = WithAlpha(CoreLine.DefaultColor, beamA);
                if (HelixLine is not null && helixPts is not null)
                {
                    HelixLine.Points = helixPts;
                    HelixLine.DefaultColor = WithAlpha(HelixLine.DefaultColor, beamA * 0.85f);
                }

                if (ProjectileHead is not null && GodotObject.IsInstanceValid(ProjectileHead))
                {
                    Vector2 headPos = pts[^1];
                    ProjectileHead.Position = headPos;
                    ProjectileHead.Visible = travelT < 0.99f;
                    if (OrientProjectileToTangent)
                    {
                        Vector2 tan = headPos - pts[^2];
                        if (tan.LengthSquared() > 0.01f)
                            ProjectileHead.Rotation = MathF.Atan2(tan.Y, tan.X) + MathF.PI * 0.5f;
                    }
                    else
                    {
                        ProjectileHead.Rotation += dt * ProjectileSpin;
                    }
                    ProjectileHead.Modulate = WithAlpha(ProjectileHead.Modulate, MeixuVfxTextures.SmoothStep(0f, 0.08f, t) * (1f - MeixuVfxTextures.SmoothStep(0.84f, 1f, travelT)));
                }
            }
            else
            {
                OuterLine.Points = [];
                CoreLine.Points = [];
                if (HelixLine is not null)
                    HelixLine.Points = [];
                if (ProjectileHead is not null && GodotObject.IsInstanceValid(ProjectileHead))
                    ProjectileHead.Visible = false;
            }

            if (ConstellationNodes is not null && ConstellationLines is not null)
            {
                float cA = MeixuVfxTextures.SmoothStep(0.06f, 0.22f, t) * (1f - MeixuVfxTextures.SmoothStep(0.56f, 0.92f, t));
                float cEase = 1f - MathF.Pow(1f - Math.Clamp(t / 0.52f, 0f, 1f), 3f);
                var tri = new Vector2[ConstellationNodes.Length + 1];
                for (int i = 0; i < ConstellationNodes.Length; i++)
                {
                    var node = ConstellationNodes[i];
                    if (node is null || !GodotObject.IsInstanceValid(node))
                        continue;
                    node.Scale = Vector2.One * Mathf.Lerp(0.18f, 0.58f, cEase);
                    node.Rotation += dt * 2.4f;
                    node.Modulate = WithAlpha(node.Modulate, cA);
                    tri[i] = node.Position;
                }
                if (ConstellationNodes.Length > 0)
                {
                    tri[^1] = tri[0];
                    ConstellationLines.Points = cA > 0.02f ? tri : [];
                    ConstellationLines.DefaultColor = WithAlpha(ConstellationLines.DefaultColor, cA * 0.85f);
                }
            }

            if (Age >= TravelDuration * 0.82f)
            {
                if (!ImpactShown)
                {
                    ImpactShown = true;
                    ImpactRoot.Visible = true;
                }

                float impAge = Age - TravelDuration * 0.82f;
                float impLife = MathF.Max(0.14f, Duration - TravelDuration * 0.82f);
                float impT = Math.Clamp(impAge / impLife, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - impT, 3f);
                float fade = 1f - MeixuVfxTextures.SmoothStep(0.32f, 1f, impT);
                float slashA = MeixuVfxTextures.SmoothStep(0f, 0.10f, impT) * (1f - MeixuVfxTextures.SmoothStep(0.30f, 0.90f, impT));

                float s1 = Mathf.Lerp(0.36f, SlashScaleMax, ease);
                ImpactSlash1.Scale = new Vector2(s1 * 1.16f, s1 * 0.84f);
                ImpactSlash1.Modulate = WithAlpha(ImpactSlash1.Modulate, slashA);

                if (ImpactSlash2 is not null && GodotObject.IsInstanceValid(ImpactSlash2))
                {
                    float s2 = Mathf.Lerp(0.30f, SlashScaleMax * 0.90f, ease);
                    ImpactSlash2.Scale = new Vector2(s2 * 1.10f, s2 * 0.78f);
                    ImpactSlash2.Modulate = WithAlpha(ImpactSlash2.Modulate, slashA * 0.90f);
                }

                ImpactRing.Scale = Vector2.One * Mathf.Lerp(0.22f, SlashScaleMax * 1.08f, ease);
                ImpactRing.Modulate = WithAlpha(ImpactRing.Modulate, fade * 0.92f);

                if (ImpactStar is not null && GodotObject.IsInstanceValid(ImpactStar))
                {
                    ImpactStar.Scale = Vector2.One * Mathf.Lerp(0.32f, SlashScaleMax * 0.98f, ease);
                    ImpactStar.Rotation += dt * 2.2f;
                    ImpactStar.Modulate = WithAlpha(ImpactStar.Modulate, slashA);
                }

                StepMotes(Motes, dt, fade);
            }
        }
    }

    private sealed class SweepWaveFx : ActiveFx
    {
        public required Line2D ArcGlow;
        public required Line2D ArcCore;
        public required List<Sprite2D> TargetBursts;
        public required List<Mote> Motes;
        public Vector2 StartPt;
        public Vector2 EndPt;
        public Vector2 ControlPt;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float headS = 1f - MathF.Pow(1f - Math.Clamp(t / 0.54f, 0f, 1f), 2.3f);
            float tailS = MeixuVfxTextures.SmoothStep(0.24f, 0.96f, t);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.08f, t) * (1f - MeixuVfxTextures.SmoothStep(0.46f, 1f, t));

            if (headS > tailS + 0.01f && alpha > 0.01f)
            {
                var pts = new Vector2[CurveSteps];
                for (int i = 0; i < CurveSteps; i++)
                {
                    float s = Mathf.Lerp(tailS, headS, i / (float)(CurveSteps - 1));
                    float u = 1f - s;
                    pts[i] = u * u * StartPt + 2f * u * s * ControlPt + s * s * EndPt;
                }
                ArcGlow.Points = pts;
                ArcCore.Points = pts;
                ArcGlow.DefaultColor = WithAlpha(ArcGlow.DefaultColor, alpha * 0.88f);
                ArcCore.DefaultColor = WithAlpha(ArcCore.DefaultColor, alpha);
            }
            else
            {
                ArcGlow.Points = [];
                ArcCore.Points = [];
            }

            float ease = 1f - MathF.Pow(1f - t, 3f);
            for (int i = 0; i < TargetBursts.Count; i++)
            {
                var b = TargetBursts[i];
                if (!GodotObject.IsInstanceValid(b)) continue;
                float delay = 0.14f + i * 0.045f;
                float bt = Math.Clamp((t - delay) / 0.65f, 0f, 1f);
                if (bt <= 0f)
                {
                    b.Modulate = WithAlpha(b.Modulate, 0f);
                    continue;
                }
                float bEase = 1f - MathF.Pow(1f - bt, 3f);
                float bA = MeixuVfxTextures.SmoothStep(0f, 0.12f, bt) * (1f - MeixuVfxTextures.SmoothStep(0.35f, 1f, bt));
                b.Scale = Vector2.One * Mathf.Lerp(0.32f, 1.18f, bEase);
                b.Modulate = WithAlpha(b.Modulate, bA);
            }

            StepMotes(Motes, dt, 1f - MeixuVfxTextures.SmoothStep(0.35f, 1f, ease));
        }
    }

    private sealed class SelfAuraFx : ActiveFx
    {
        public required Sprite2D CircleA;
        public Sprite2D? CircleB;
        private Node2D? _circleASquash;
        private Node2D? _circleBSquash;
        public Sprite2D? Dome;
        public Sprite2D? Pillar;
        public Sprite2D? Burst;
        public Line2D? HelixA;
        public Line2D? HelixB;
        public List<Sprite2D>? OrbitSprites;
        public float OrbitRadius = 86f;
        public float OrbitSpin = 3.2f;
        public required List<Mote> Motes;
        public float TargetScale;
        public float SpinSpeed;
        public float RiseHeight;
        public bool FlatGround;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 3f);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.14f, t) * (1f - MeixuVfxTextures.SmoothStep(0.50f, 1f, t));

            if (FlatGround)
                _circleASquash ??= EnsurePerspectiveWrapper(CircleA, new Vector2(1.28f, 0.44f), "CircleASquash");
            CircleA.Rotation += dt * SpinSpeed;
            float sc = Mathf.Lerp(TargetScale * 0.42f, TargetScale, ease);
            CircleA.Scale = Vector2.One * sc;
            CircleA.Modulate = WithAlpha(CircleA.Modulate, alpha * 0.92f);

            if (CircleB is not null && GodotObject.IsInstanceValid(CircleB))
            {
                if (FlatGround)
                    _circleBSquash ??= EnsurePerspectiveWrapper(CircleB, new Vector2(1.28f, 0.44f), "CircleBSquash");
                CircleB.Rotation -= dt * SpinSpeed * 0.78f;
                float sc2 = Mathf.Lerp(TargetScale * 0.30f, TargetScale * 1.12f, ease);
                CircleB.Scale = Vector2.One * sc2;
                CircleB.Modulate = WithAlpha(CircleB.Modulate, alpha * 0.82f);
            }

            if (OrbitSprites is not null && OrbitSprites.Count > 0)
            {
                for (int i = 0; i < OrbitSprites.Count; i++)
                {
                    var sp = OrbitSprites[i];
                    if (sp is null || !GodotObject.IsInstanceValid(sp))
                        continue;
                    float ang = i * (MathF.Tau / OrbitSprites.Count) + Age * OrbitSpin;
                    float rad = OrbitRadius * Mathf.Lerp(0.45f, 1.08f, ease);
                    sp.Position = new Vector2(MathF.Cos(ang) * rad, MathF.Sin(ang) * rad * 0.44f - RiseHeight * 0.32f * ease - 48f * (FlatGround ? 1f : 0f));
                    sp.Rotation = MathF.Sin(Age * 4.2f + i) * 0.35f + (OrbitSpin < 0f ? -Age * 1.4f : Age * 1.4f);
                    sp.Scale = Vector2.One * Mathf.Lerp(0.28f, 0.56f, ease);
                    sp.Modulate = WithAlpha(sp.Modulate, alpha * 0.96f);
                }
            }

            if (Dome is not null && GodotObject.IsInstanceValid(Dome))
            {
                float dScale = Mathf.Lerp(TargetScale * 0.55f, TargetScale * 1.06f, ease);
                Dome.Scale = Vector2.One * dScale;
                Dome.Modulate = WithAlpha(Dome.Modulate, alpha * 0.88f);
            }

            if (Pillar is not null && GodotObject.IsInstanceValid(Pillar))
            {
                float pScaleY = Mathf.Lerp(0.45f, 2.05f, ease);
                float pScaleX = Mathf.Lerp(1.05f, 0.74f, t);
                Pillar.Scale = new Vector2(pScaleX * TargetScale, pScaleY * TargetScale);
                Pillar.Modulate = WithAlpha(Pillar.Modulate, alpha * 0.84f);
            }

            if (Burst is not null && GodotObject.IsInstanceValid(Burst))
            {
                Burst.Scale = Vector2.One * Mathf.Lerp(0.28f, TargetScale * 1.08f, ease);
                Burst.Rotation += dt * 1.8f;
                Burst.Modulate = WithAlpha(Burst.Modulate, alpha * 0.88f);
            }

            if (HelixA is not null && HelixB is not null)
            {
                float headS = 1f - MathF.Pow(1f - Math.Clamp(t / 0.68f, 0f, 1f), 2.2f);
                float tailS = MeixuVfxTextures.SmoothStep(0.24f, 0.98f, t);
                if (headS > tailS + 0.01f && alpha > 0.01f)
                {
                    var p1 = new Vector2[18];
                    var p2 = new Vector2[18];
                    for (int i = 0; i < 18; i++)
                    {
                        float u = Mathf.Lerp(tailS, headS, i / 17f);
                        float y = -u * RiseHeight;
                        float rad = Mathf.Lerp(82f, 42f, u) * (0.78f + 0.28f * ease);
                        float a1 = u * 5.6f - Age * 8.6f;
                        float a2 = a1 + MathF.PI;
                        p1[i] = new Vector2(MathF.Cos(a1) * rad, y + MathF.Sin(a1) * 12f);
                        p2[i] = new Vector2(MathF.Cos(a2) * rad, y + MathF.Sin(a2) * 12f);
                    }
                    HelixA.Points = p1;
                    HelixB.Points = p2;
                    HelixA.DefaultColor = WithAlpha(HelixA.DefaultColor, alpha * 0.86f);
                    HelixB.DefaultColor = WithAlpha(HelixB.DefaultColor, alpha * 0.82f);
                }
                else
                {
                    HelixA.Points = [];
                    HelixB.Points = [];
                }
            }

            StepMotes(Motes, dt, alpha);
        }
    }

    private sealed class FetchRibbonFx : ActiveFx
    {
        public required Line2D OuterTrail;
        public required Line2D CoreTrail;
        public required Sprite2D ArrivalRing;
        public required List<Mote> TrailMotes;
        public Vector2 EndLocal;
        public Vector2 Ctrl1;
        public Vector2 Ctrl2;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float headS = 1f - MathF.Pow(1f - Math.Clamp(t / 0.62f, 0f, 1f), 2.2f);
            float tailS = MeixuVfxTextures.SmoothStep(0.28f, 0.98f, t);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.10f, t) * (1f - MeixuVfxTextures.SmoothStep(0.55f, 1f, t));

            if (headS > tailS + 0.01f && alpha > 0.01f)
            {
                var pts = new Vector2[CurveSteps];
                for (int i = 0; i < CurveSteps; i++)
                {
                    float s = Mathf.Lerp(tailS, headS, i / (float)(CurveSteps - 1));
                    pts[i] = EvalCubic(Vector2.Zero, Ctrl1, Ctrl2, EndLocal, s);
                }
                OuterTrail.Points = pts;
                CoreTrail.Points = pts;
                OuterTrail.DefaultColor = WithAlpha(OuterTrail.DefaultColor, alpha * 0.86f);
                CoreTrail.DefaultColor = WithAlpha(CoreTrail.DefaultColor, alpha);
            }
            else
            {
                OuterTrail.Points = [];
                CoreTrail.Points = [];
            }

            for (int i = 0; i < TrailMotes.Count; i++)
            {
                var m = TrailMotes[i];
                if (!GodotObject.IsInstanceValid(m.Sprite)) continue;
                float u = Math.Clamp(headS - i * 0.07f, 0f, 1f);
                Vector2 p = EvalCubic(Vector2.Zero, Ctrl1, Ctrl2, EndLocal, u);
                m.Sprite.Position = p + m.Vel * (t * 0.25f);
                m.Sprite.Rotation += m.Spin * dt;
                m.Sprite.Scale = Vector2.One * m.BaseScale;
                m.Sprite.Modulate = WithAlpha(m.Tint, alpha * (u > 0.03f ? 1f : 0f));
            }

            float arrT = Math.Clamp((t - 0.50f) / 0.50f, 0f, 1f);
            float arrEase = 1f - MathF.Pow(1f - arrT, 3f);
            float arrA = arrT > 0f ? MeixuVfxTextures.SmoothStep(0f, 0.16f, arrT) * (1f - MeixuVfxTextures.SmoothStep(0.35f, 1f, arrT)) : 0f;
            ArrivalRing.Scale = Vector2.One * Mathf.Lerp(0.22f, 0.96f, arrEase);
            ArrivalRing.Modulate = WithAlpha(ArrivalRing.Modulate, arrA * 0.90f);
        }
    }

    private sealed class GrimoireCollapseFx : ActiveFx
    {
        public required Sprite2D[] CollapseOrbs;
        public required Vector2[] StartPositions;
        public required Sprite2D CenterBurst;
        public required Line2D HandTrailGlow;
        public required Line2D HandTrailCore;
        public required Sprite2D HandArrivalRing;
        public required List<Mote> Motes;
        public Vector2 CenterPos;
        public Vector2 HandLocal;
        public Vector2 Ctrl1;
        public Vector2 Ctrl2;
        public float CollapseDuration;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);

            // Phase 1 (0 .. CollapseDuration): 3 rune orbs implode inward into halo center
            float colT = Math.Clamp(Age / CollapseDuration, 0f, 1f);
            float colEase = colT * colT * (3f - 2f * colT);
            float orbAlpha = Age < CollapseDuration ? 1f : MathF.Max(0f, 1f - (Age - CollapseDuration) / 0.06f);
            for (int i = 0; i < CollapseOrbs.Length; i++)
            {
                var orb = CollapseOrbs[i];
                if (!GodotObject.IsInstanceValid(orb)) continue;
                Vector2 start = StartPositions[i];
                Vector2 tangent = new(-(start.Y - CenterPos.Y), start.X - CenterPos.X);
                orb.Position = start.Lerp(CenterPos, colEase) + tangent * (MathF.Sin(colT * MathF.PI) * 0.35f);
                orb.Scale = Vector2.One * Mathf.Lerp(0.46f, 0.18f, colEase);
                orb.Modulate = WithAlpha(orb.Modulate, orbAlpha);
            }

            if (Age < CollapseDuration * 0.85f)
                return;

            // Phase 2: center collapse flash + graceful ribbon streaking into player Hand
            float fAge = Age - CollapseDuration * 0.85f;
            float fLife = MathF.Max(0.20f, Duration - CollapseDuration * 0.85f);
            float ft = Math.Clamp(fAge / fLife, 0f, 1f);
            float fEase = 1f - MathF.Pow(1f - ft, 3f);

            float burstA = MeixuVfxTextures.SmoothStep(0f, 0.10f, ft) * (1f - MeixuVfxTextures.SmoothStep(0.32f, 0.85f, ft));
            CenterBurst.Scale = Vector2.One * Mathf.Lerp(0.22f, 1.25f, fEase);
            CenterBurst.Rotation += dt * 3.0f;
            CenterBurst.Modulate = WithAlpha(CenterBurst.Modulate, burstA);

            float headS = 1f - MathF.Pow(1f - Math.Clamp(ft / 0.56f, 0f, 1f), 2.3f);
            float tailS = MeixuVfxTextures.SmoothStep(0.26f, 0.96f, ft);
            float trailA = MeixuVfxTextures.SmoothStep(0f, 0.08f, ft) * (1f - MeixuVfxTextures.SmoothStep(0.50f, 1f, ft));
            if (headS > tailS + 0.01f && trailA > 0.01f)
            {
                var pts = new Vector2[CurveSteps];
                for (int i = 0; i < CurveSteps; i++)
                {
                    float s = Mathf.Lerp(tailS, headS, i / (float)(CurveSteps - 1));
                    pts[i] = EvalCubic(CenterPos, Ctrl1, Ctrl2, HandLocal, s);
                }
                HandTrailGlow.Points = pts;
                HandTrailCore.Points = pts;
                HandTrailGlow.DefaultColor = WithAlpha(HandTrailGlow.DefaultColor, trailA * 0.90f);
                HandTrailCore.DefaultColor = WithAlpha(HandTrailCore.DefaultColor, trailA);
            }
            else
            {
                HandTrailGlow.Points = [];
                HandTrailCore.Points = [];
            }

            float arrT = Math.Clamp((ft - 0.44f) / 0.56f, 0f, 1f);
            float arrEase = 1f - MathF.Pow(1f - arrT, 3f);
            float arrA = arrT > 0f ? MeixuVfxTextures.SmoothStep(0f, 0.16f, arrT) * (1f - MeixuVfxTextures.SmoothStep(0.35f, 1f, arrT)) : 0f;
            HandArrivalRing.Scale = Vector2.One * Mathf.Lerp(0.25f, 1.12f, arrEase);
            HandArrivalRing.Modulate = WithAlpha(HandArrivalRing.Modulate, arrA * 0.92f);

            StepMotes(Motes, dt, 1f - MeixuVfxTextures.SmoothStep(0.35f, 1f, ft));
        }
    }

    /// <summary>
    /// Tier-2 Anime 3-Phase Climax:
    /// Phase 1 (0 .. ChargeDuration = 0.08~0.12s): brief dramatic dim + charging seal contraction.
    /// Phase 2 (peak): high-contrast white-core rift / beam / celestial pillar / pentagram detonation + ScreenShake.
    /// Phase 3 (decay): glowing shockwaves + petal &amp; starlight afterglow.
    /// </summary>
    private sealed class AnimeClimaxFx : ActiveFx
    {
        public required ColorRect DimOverlay;
        public required Sprite2D Vignette;
        public required ColorRect FlashRect;
        public required Sprite2D PrimarySeal;
        public Sprite2D? SecondarySeal;
        public Sprite2D? Pillar;
        public Line2D? RiftDark;
        public Line2D? RiftGlow;
        public Line2D? RiftCore;
        public Line2D? ExtraBeamDark;
        public Line2D? ExtraBeamGlow;
        public Line2D? ExtraBeamCore;
        public required Sprite2D ImpactStar;
        public required Sprite2D ImpactRing1;
        public required Sprite2D ImpactRing2;
        public required List<Mote> Motes;

        public Vector2 RiftStart;
        public Vector2 RiftEnd;
        public Vector2 BeamStart;
        public Vector2 BeamEnd;
        public float ChargeDuration;
        public float DimPeakAlpha;
        public float SealScaleMax;
        public float FlashPeakAlpha;
        public ShakeStrength ShakeLevel;
        public bool Detonated;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);

            // Phase 1: short crisp charge-up dim (0.08~0.12s) + seal snap-in
            float dimA;
            if (Age < ChargeDuration)
            {
                float ct = Age / MathF.Max(0.01f, ChargeDuration);
                dimA = MeixuVfxTextures.SmoothStep(0f, 1f, ct) * DimPeakAlpha;
                float chargeScale = Mathf.Lerp(SealScaleMax * 1.35f, SealScaleMax * 0.72f, ct * ct);
                PrimarySeal.Scale = Vector2.One * chargeScale;
                PrimarySeal.Rotation += dt * 5.2f;
                PrimarySeal.Modulate = WithAlpha(PrimarySeal.Modulate, MeixuVfxTextures.SmoothStep(0f, 0.45f, ct) * 0.92f);
                DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, dimA);
                Vignette.Modulate = WithAlpha(Vignette.Modulate, ct * 0.78f);
                return;
            }

            if (!Detonated)
            {
                Detonated = true;
                TryScreenShake(ShakeLevel, ShakeDuration.Short);
            }

            float impAge = Age - ChargeDuration;
            float impLife = MathF.Max(0.24f, Duration - ChargeDuration);
            float impT = Math.Clamp(impAge / impLife, 0f, 1f);
            float impEase = 1f - MathF.Pow(1f - impT, 3f);
            float impFade = 1f - MeixuVfxTextures.SmoothStep(0.32f, 1f, impT);

            // Dim lifts smoothly through the peak & afterglow
            dimA = DimPeakAlpha * (1f - MeixuVfxTextures.SmoothStep(0.10f, 0.78f, impT));
            DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, dimA);
            Vignette.Modulate = WithAlpha(Vignette.Modulate, (1f - MeixuVfxTextures.SmoothStep(0.36f, 1f, impT)) * 0.85f);

            // White/colored anime flash peak
            float flashA = MathF.Exp(-MathF.Pow(impT / 0.14f, 2f)) * FlashPeakAlpha;
            FlashRect.Color = new Color(FlashRect.Color.R, FlashRect.Color.G, FlashRect.Color.B, flashA);

            // Primary seal snaps outward on detonation
            float sealA = 1f - MeixuVfxTextures.SmoothStep(0.45f, 1f, impT);
            PrimarySeal.Rotation += dt * 2.4f;
            PrimarySeal.Scale = Vector2.One * Mathf.Lerp(SealScaleMax * 0.76f, SealScaleMax * 1.15f, impEase);
            PrimarySeal.Modulate = WithAlpha(PrimarySeal.Modulate, sealA * 0.96f);

            if (SecondarySeal is not null && GodotObject.IsInstanceValid(SecondarySeal))
            {
                SecondarySeal.Rotation -= dt * 3.1f;
                SecondarySeal.Scale = Vector2.One * Mathf.Lerp(SealScaleMax * 0.42f, SealScaleMax * 0.90f, impEase);
                SecondarySeal.Modulate = WithAlpha(SecondarySeal.Modulate, sealA * 0.88f);
            }

            if (Pillar is not null && GodotObject.IsInstanceValid(Pillar))
            {
                float pA = MeixuVfxTextures.SmoothStep(0f, 0.08f, impT) * (1f - MeixuVfxTextures.SmoothStep(0.36f, 0.94f, impT));
                Pillar.Scale = new Vector2(Mathf.Lerp(1.80f, 0.88f, impT), Mathf.Lerp(1.40f, 4.60f, impEase));
                Pillar.Modulate = WithAlpha(Pillar.Modulate, pA * 0.98f);
            }

            StepSlashTriplet(RiftDark, RiftGlow, RiftCore, RiftStart, RiftEnd, impT, 0.28f);
            StepSlashTriplet(ExtraBeamDark, ExtraBeamGlow, ExtraBeamCore, BeamStart, BeamEnd, impT, 0.34f);

            float starA = MeixuVfxTextures.SmoothStep(0f, 0.07f, impT) * (1f - MeixuVfxTextures.SmoothStep(0.28f, 0.90f, impT));
            ImpactStar.Scale = Vector2.One * Mathf.Lerp(0.40f, 2.65f, impEase);
            ImpactStar.Rotation += dt * 1.8f;
            ImpactStar.Modulate = WithAlpha(ImpactStar.Modulate, starA);

            ImpactRing1.Scale = Vector2.One * Mathf.Lerp(0.28f, 2.75f, impEase);
            ImpactRing1.Modulate = WithAlpha(ImpactRing1.Modulate, impFade * 0.96f);

            float r2T = Math.Clamp((impT - 0.08f) / 0.92f, 0f, 1f);
            float r2Ease = 1f - MathF.Pow(1f - r2T, 3f);
            float r2A = r2T > 0f ? (1f - MeixuVfxTextures.SmoothStep(0.30f, 1f, r2T)) : 0f;
            ImpactRing2.Scale = Vector2.One * Mathf.Lerp(0.24f, 3.35f, r2Ease);
            ImpactRing2.Modulate = WithAlpha(ImpactRing2.Modulate, r2A * 0.90f);

            StepMotes(Motes, dt, impFade);
        }

        private static void StepSlashTriplet(
            Line2D? dark, Line2D? glow, Line2D? core,
            Vector2 start, Vector2 end, float impT, float speedWindow)
        {
            if (dark is null || glow is null || core is null)
                return;

            float headS = 1f - MathF.Pow(1f - Math.Clamp(impT / speedWindow, 0f, 1f), 2.5f);
            float tailS = MeixuVfxTextures.SmoothStep(0.32f, 0.96f, impT);
            float riftA = MeixuVfxTextures.SmoothStep(0f, 0.06f, impT) * (1f - MeixuVfxTextures.SmoothStep(0.44f, 1f, impT));
            if (headS > tailS + 0.01f && riftA > 0.01f)
            {
                var pts = new Vector2[16];
                for (int i = 0; i < 16; i++)
                {
                    float s = Mathf.Lerp(tailS, headS, i / 15f);
                    pts[i] = start.Lerp(end, s);
                }
                dark.Points = pts;
                glow.Points = pts;
                core.Points = pts;
                dark.DefaultColor = WithAlpha(dark.DefaultColor, riftA * 0.90f);
                glow.DefaultColor = WithAlpha(glow.DefaultColor, riftA * 0.98f);
                core.DefaultColor = WithAlpha(core.DefaultColor, riftA);
            }
            else
            {
                dark.Points = [];
                glow.Points = [];
                core.Points = [];
            }
        }
    }

    private sealed class MeteorShowerFx : ActiveFx
    {
        public required ColorRect DimOverlay;
        public required Sprite2D Vignette;
        public required ColorRect FlashRect;
        public required Sprite2D SkySeal;
        private Node2D? _skySealSquash;
        public required List<MeteorBolt> Bolts;
        public required List<Mote> Motes;
        public float ChargeDuration;
        public bool ShakeFired;

        public sealed class MeteorBolt
        {
            public required Line2D DarkLine;
            public required Line2D GlowLine;
            public required Line2D CoreLine;
            public required Sprite2D Pillar;
            public required Sprite2D ImpactStar;
            public required Sprite2D ImpactRing;
            public Vector2 SkyStart;
            public Vector2 TargetPos;
            public float Stagger;
            public bool Hit;
        }

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            if (Age < ChargeDuration)
            {
                float ct = Age / MathF.Max(0.01f, ChargeDuration);
                DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, ct * 0.34f);
                Vignette.Modulate = WithAlpha(Vignette.Modulate, ct * 0.80f);
                _skySealSquash ??= EnsurePerspectiveWrapper(SkySeal, new Vector2(1f, 0.31f), "SkySealSquash");
                SkySeal.Rotation += dt * 4.5f;
                SkySeal.Scale = Vector2.One * Mathf.Lerp(2.4f, 1.85f, ct);
                SkySeal.Modulate = WithAlpha(SkySeal.Modulate, ct * 0.94f);
                return;
            }

            float impAge = Age - ChargeDuration;
            float impLife = MathF.Max(0.28f, Duration - ChargeDuration);
            float impT = Math.Clamp(impAge / impLife, 0f, 1f);

            DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, 0.34f * (1f - MeixuVfxTextures.SmoothStep(0.18f, 0.86f, impT)));
            Vignette.Modulate = WithAlpha(Vignette.Modulate, (1f - MeixuVfxTextures.SmoothStep(0.38f, 1f, impT)) * 0.84f);
            SkySeal.Rotation += dt * 2.2f;
            SkySeal.Modulate = WithAlpha(SkySeal.Modulate, (1f - MeixuVfxTextures.SmoothStep(0.45f, 1f, impT)) * 0.92f);

            float flashA = MathF.Exp(-MathF.Pow((impT - 0.14f) / 0.15f, 2f)) * 0.30f;
            FlashRect.Color = new Color(FlashRect.Color.R, FlashRect.Color.G, FlashRect.Color.B, flashA);

            foreach (var b in Bolts)
            {
                float bAge = impAge - b.Stagger;
                if (bAge < 0f)
                {
                    b.DarkLine.Points = [];
                    b.GlowLine.Points = [];
                    b.CoreLine.Points = [];
                    continue;
                }

                float bt = Math.Clamp(bAge / MathF.Max(0.22f, impLife - b.Stagger), 0f, 1f);
                float fallT = Math.Clamp(bAge / 0.12f, 0f, 1f);
                float headS = 1f - MathF.Pow(1f - fallT, 2.2f);
                float tailS = MeixuVfxTextures.SmoothStep(0.25f, 0.92f, bt);
                float lineA = MeixuVfxTextures.SmoothStep(0f, 0.08f, bt) * (1f - MeixuVfxTextures.SmoothStep(0.42f, 1f, bt));

                if (headS > tailS + 0.01f && lineA > 0.01f)
                {
                    var pts = new Vector2[14];
                    for (int i = 0; i < 14; i++)
                        pts[i] = b.SkyStart.Lerp(b.TargetPos, Mathf.Lerp(tailS, headS, i / 13f));
                    b.DarkLine.Points = pts;
                    b.GlowLine.Points = pts;
                    b.CoreLine.Points = pts;
                    b.DarkLine.DefaultColor = WithAlpha(b.DarkLine.DefaultColor, lineA * 0.86f);
                    b.GlowLine.DefaultColor = WithAlpha(b.GlowLine.DefaultColor, lineA * 0.98f);
                    b.CoreLine.DefaultColor = WithAlpha(b.CoreLine.DefaultColor, lineA);
                }
                else
                {
                    b.DarkLine.Points = [];
                    b.GlowLine.Points = [];
                    b.CoreLine.Points = [];
                }

                if (fallT >= 0.85f)
                {
                    if (!b.Hit)
                    {
                        b.Hit = true;
                        if (!ShakeFired)
                        {
                            ShakeFired = true;
                            TryScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        }
                    }

                    float hT = Math.Clamp((bAge - 0.10f) / MathF.Max(0.20f, impLife - b.Stagger - 0.10f), 0f, 1f);
                    float hEase = 1f - MathF.Pow(1f - hT, 3f);
                    float hFade = 1f - MeixuVfxTextures.SmoothStep(0.32f, 1f, hT);

                    b.Pillar.Scale = new Vector2(Mathf.Lerp(1.35f, 0.65f, hT), Mathf.Lerp(1.0f, 3.6f, hEase));
                    b.Pillar.Modulate = WithAlpha(b.Pillar.Modulate, hFade * 0.92f);

                    b.ImpactStar.Scale = Vector2.One * Mathf.Lerp(0.35f, 2.05f, hEase);
                    b.ImpactStar.Rotation += dt * 2.1f;
                    b.ImpactStar.Modulate = WithAlpha(b.ImpactStar.Modulate, hFade);

                    b.ImpactRing.Scale = Vector2.One * Mathf.Lerp(0.28f, 2.25f, hEase);
                    b.ImpactRing.Modulate = WithAlpha(b.ImpactRing.Modulate, hFade * 0.94f);
                }
            }

            StepMotes(Motes, dt, 1f - MeixuVfxTextures.SmoothStep(0.35f, 1f, impT));
        }
    }

    // ==================== TIER 1: REFINED CLASSICAL MAGIC (NO SHAKE, NO DIM) ====================

    private static readonly float[] RoseBladeAngles = [-0.62f, 0.74f, 0.20f, -1.12f, 0.34f];

    /// <summary>
    /// 蔷薇飞刃 (RoseBlade): ultra-crisp 0.34s Shiv-flurry slash cycling deterministically through 5 angles.
    /// Zero screen shake, zero dim, zero spinning magic circles.
    /// </summary>
    public static void PlayRoseBladeSlash(Player? player, Creature? target)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true) + new Vector2(18f, -14f);
        Vector2 endGlobal = ResolveGlobalAnchor(targetNode!, waist: false);
        int idx = _roseBladeComboIdx++;
        float slashAngle = RoseBladeAngles[Math.Abs(idx) % RoseBladeAngles.Length];

        var (chainOff, chainScale, chainDur) = NextCastChainSlot(ground: false);
        var root = CreateRoot(vfxContainer, "MeixuRoseBladeSlashVfx", startGlobal + chainOff, zIndex: 21);
        Vector2 endLocal = root.ToLocal(endGlobal);
        Vector2 dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Right;
        Vector2 normal = new(-dir.Y, dir.X);
        float side = (idx & 1) == 0 ? -1f : 1f;
        var addMat = CreateAdditiveMat();

        var muzzle = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(4.2f, 5.5f, idx * 0.37f),
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var dagger = new Sprite2D
        {
            Texture = MeixuVfxTextures.RoseBladeTex,
            Material = addMat,
            Scale = Vector2.One * 0.36f,
            Modulate = RoseCore,
        };
        var outerLine = CreateLine(13f, MeixuVfxTextures.TaperBeamCurve, RoseColor, addMat);
        var coreLine = CreateLine(4.5f, MeixuVfxTextures.CoreBeamCurve, RoseCore, addMat);
        root.AddChild(muzzle);
        root.AddChild(outerLine);
        root.AddChild(coreLine);
        root.AddChild(dagger);

        var impactRoot = new Node2D { Position = endLocal, Visible = false };
        root.AddChild(impactRoot);
        var slashMat = MeixuVfxTextures.CreatePrismaticSlashMaterial(RoseColor, GleamColor, speed: 6.5f, phase: idx * 0.37f);
        var slash = new Sprite2D
        {
            Texture = MeixuVfxTextures.AnimeSlash,
            Material = slashMat,
            Rotation = slashAngle,
            Modulate = WithAlpha(RoseCore, 0f),
        };
        var ring = new Sprite2D
        {
            Texture = MeixuVfxTextures.ShockRing,
            Material = addMat,
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var star = new Sprite2D
        {
            Texture = MeixuVfxTextures.StarBurst,
            Material = addMat,
            Modulate = WithAlpha(GleamCore, 0f),
        };
        impactRoot.AddChild(ring);
        impactRoot.AddChild(slash);
        impactRoot.AddChild(star);

        var motes = SpawnBurstMotes(
            impactRoot, addMat, 5, usePetals: true,
            primaryTint: RoseColor, secondaryTint: GleamColor,
            speedMin: 180f, speedMax: 440f);

        RegisterFx(tree, new BeamImpactFx
        {
            Root = root,
            OuterLine = outerLine,
            CoreLine = coreLine,
            CastCircle = muzzle,
            ProjectileHead = dagger,
            OrientProjectileToTangent = true,
            ImpactRoot = impactRoot,
            ImpactSlash1 = slash,
            ImpactRing = ring,
            ImpactStar = star,
            Motes = motes,
            EndLocal = endLocal,
            Ctrl1 = endLocal * 0.32f + normal * (side * 46f),
            Ctrl2 = endLocal * 0.72f + normal * (side * 22f),
            Normal = normal,
            TravelDuration = 0.095f,
            WaveAmp = 4f,
            SlashScaleMax = 1.08f,
            CastScaleMax = 0.56f * chainScale,
            Duration = 0.34f + chainDur,
        });
    }

    /// <summary>打击 / 蔷薇铭刻 / 荆棘星矢 / 蔷薇飞针 / 星芒杖击.</summary>
    public static void PlayWandShot(Player? player, Creature? target, WandShotStyle style)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        Vector2 endGlobal = ResolveGlobalAnchor(targetNode!, waist: false);

        var root = CreateRoot(vfxContainer, $"MeixuWand_{style}", startGlobal, zIndex: 20);
        Vector2 endLocal = root.ToLocal(endGlobal);
        Vector2 dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Right;
        Vector2 normal = new(-dir.Y, dir.X);
        float dist = endLocal.Length();

        Color mainColor;
        Color coreColor;
        Color accentColor;
        float lineW;
        float coreW;
        float archMult;
        float slashScale;
        bool hasHelix;
        bool crossSlash;
        bool usePetals;
        int moteCount;

        switch (style)
        {
            case WandShotStyle.RoseDart: // 0费迅捷飞针：3枚玫瑰飞刃扇形齐发
                mainColor = RoseColor;
                coreColor = RoseCore;
                accentColor = GleamColor;
                lineW = 14f;
                coreW = 5f;
                archMult = -0.35f;
                slashScale = 0.88f;
                hasHelix = false;
                crossSlash = false;
                usePetals = true;
                moteCount = 6;
                break;
            case WandShotStyle.RoseInscription: // 蔷薇铭刻：经典花瓣弧弹道
                mainColor = new Color(0.98f, 0.28f, 0.48f, 1f);
                coreColor = RoseCore;
                accentColor = GleamColor;
                lineW = 20f;
                coreW = 6.5f;
                archMult = -0.78f;
                slashScale = 1.12f;
                hasHelix = true;
                crossSlash = false;
                usePetals = true;
                moteCount = 10;
                break;
            case WandShotStyle.ThornStarbolt: // 荆棘星矢：绯红+星金双螺旋荆棘星矢
                mainColor = RoseColor;
                coreColor = GleamCore;
                accentColor = EmeraldThorn;
                lineW = 24f;
                coreW = 8f;
                archMult = -0.95f;
                slashScale = 1.30f;
                hasHelix = true;
                crossSlash = true;
                usePetals = true;
                moteCount = 13;
                break;
            case WandShotStyle.StarlightSlash: // 星芒杖击：3星连阵 + 虹彩星斩
                mainColor = GleamColor;
                coreColor = GleamCore;
                accentColor = AetherColor;
                lineW = 22f;
                coreW = 7.5f;
                archMult = -0.60f;
                slashScale = 1.24f;
                hasHelix = true;
                crossSlash = true;
                usePetals = false;
                moteCount = 11;
                break;
            default: // Strike 打击：简洁古典魔杖星弹
                mainColor = GleamColor;
                coreColor = GleamCore;
                accentColor = RoseColor;
                lineW = 18f;
                coreW = 6f;
                archMult = -0.68f;
                slashScale = 0.96f;
                hasHelix = false;
                crossSlash = false;
                usePetals = false;
                moteCount = 7;
                break;
        }

        // RoseDart: 3-blade crimson fan dart burst with cascading MagicCircle on center shot
        if (style == WandShotStyle.RoseDart)
        {
            var (dartOff, dartScale, dartDur) = NextCastChainSlot(ground: false);
            for (int f = -1; f <= 1; f++)
            {
                var dartRoot = CreateRoot(vfxContainer, $"MeixuRoseDart_{f}", startGlobal + (f == 0 ? dartOff : Vector2.Zero), zIndex: 20);
                Vector2 dartEnd = dartRoot.ToLocal(endGlobal) + new Vector2(0f, f * 18f);
                Vector2 dDir = dartEnd.LengthSquared() > 1f ? dartEnd.Normalized() : Vector2.Right;
                Vector2 dNorm = new(-dDir.Y, dDir.X);
                var dAdd = CreateAdditiveMat();
                var dMuzzle = new Sprite2D
                {
                    Texture = f == 0 ? MeixuVfxTextures.MagicCircle : MeixuVfxTextures.ConstellationNode,
                    Material = f == 0 ? MeixuVfxTextures.CreateArcaneCircleMaterial(3.4f, 5.0f) : dAdd,
                    Modulate = WithAlpha(f == 0 ? RoseColor : RoseCore, 0f),
                };
                var dBlade = new Sprite2D { Texture = MeixuVfxTextures.RoseBladeTex, Material = dAdd, Scale = Vector2.One * 0.28f, Modulate = f == 0 ? RoseCore : RoseColor };
                var dOuter = CreateLine(f == 0 ? 13f : 9f, MeixuVfxTextures.TaperBeamCurve, RoseColor, dAdd);
                var dCore = CreateLine(f == 0 ? 4.5f : 3f, MeixuVfxTextures.CoreBeamCurve, RoseCore, dAdd);
                dartRoot.AddChild(dMuzzle);
                dartRoot.AddChild(dOuter);
                dartRoot.AddChild(dCore);
                dartRoot.AddChild(dBlade);

                var dImp = new Node2D { Position = dartEnd, Visible = false };
                dartRoot.AddChild(dImp);
                var dSlash = new Sprite2D
                {
                    Texture = MeixuVfxTextures.AnimeSlash,
                    Material = f == 0 ? MeixuVfxTextures.CreatePrismaticSlashMaterial(RoseColor, GleamColor, 6.0f) : dAdd,
                    Rotation = MathF.Atan2(dDir.Y, dDir.X) + f * 0.26f,
                    Modulate = WithAlpha(RoseColor, 0f),
                };
                var dRing = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = dAdd, Modulate = WithAlpha(RoseCore, 0f) };
                dImp.AddChild(dSlash);
                dImp.AddChild(dRing);

                var dMotes = SpawnBurstMotes(dImp, dAdd, f == 0 ? 6 : 3, usePetals: true, RoseColor, GleamColor, 130f, 340f);
                RegisterFx(tree, new BeamImpactFx
                {
                    Root = dartRoot,
                    Delay = Math.Abs(f) * 0.032f,
                    OuterLine = dOuter,
                    CoreLine = dCore,
                    CastCircle = dMuzzle,
                    ProjectileHead = dBlade,
                    OrientProjectileToTangent = true,
                    ImpactRoot = dImp,
                    ImpactSlash1 = dSlash,
                    ImpactRing = dRing,
                    Motes = dMotes,
                    EndLocal = dartEnd,
                    Ctrl1 = dartEnd * 0.30f + dNorm * (f * 64f),
                    Ctrl2 = dartEnd * 0.72f + dNorm * (f * 36f),
                    Normal = dNorm,
                    TravelDuration = 0.11f,
                    WaveAmp = 3f,
                    SlashScaleMax = f == 0 ? 0.94f : 0.66f,
                    CastScaleMax = (f == 0 ? 0.60f * dartScale : 0.40f),
                    Duration = 0.38f + (f == 0 ? dartDur : 0f),
                });
            }
            root.QueueFree();
            return;
        }

        var (wandOff, wandScale, wandDur) = NextCastChainSlot(ground: false);
        root.GlobalPosition = startGlobal + wandOff;
        endLocal = root.ToLocal(endGlobal);
        dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Right;
        normal = new(-dir.Y, dir.X);
        dist = endLocal.Length();
        float arch = archMult * Math.Clamp(dist * 0.22f, 45f, 165f);
        Vector2 ctrl1 = endLocal * 0.28f + normal * arch;
        Vector2 ctrl2 = endLocal * 0.72f + normal * (arch * 0.65f);

        var addMat = CreateAdditiveMat();
        // Restored cascading filigree MagicCircle cast seal
        var castCircle = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.0f, pulseSpeed: 4.8f, phase: NextUnit() * 4f),
            Modulate = WithAlpha(mainColor, 0f),
        };
        root.AddChild(castCircle);

        var outerLine = CreateLine(lineW, MeixuVfxTextures.TaperBeamCurve, mainColor, addMat);
        var coreLine = CreateLine(coreW, MeixuVfxTextures.CoreBeamCurve, coreColor, addMat);
        root.AddChild(outerLine);
        root.AddChild(coreLine);

        Line2D? helixLine = null;
        if (hasHelix)
        {
            helixLine = CreateLine(7f, MeixuVfxTextures.CoreBeamCurve, accentColor, addMat);
            root.AddChild(helixLine);
        }

        Sprite2D? projHead = style switch
        {
            WandShotStyle.RoseInscription => new Sprite2D { Texture = MeixuVfxTextures.RosePetal, Material = addMat, Scale = Vector2.One * 0.46f, Modulate = RoseCore },
            WandShotStyle.ThornStarbolt => new Sprite2D { Texture = MeixuVfxTextures.CrystalShard, Material = addMat, Scale = Vector2.One * 0.42f, Modulate = EmeraldThorn.Lerp(RoseCore, 0.5f) },
            WandShotStyle.StarlightSlash => new Sprite2D { Texture = MeixuVfxTextures.ConstellationNode, Material = addMat, Scale = Vector2.One * 0.52f, Modulate = GleamCore },
            _ => new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Scale = Vector2.One * 0.42f, Modulate = GleamCore },
        };
        root.AddChild(projHead);

        var impactRoot = new Node2D { Position = endLocal, Visible = false };
        root.AddChild(impactRoot);

        float slashAngle = MathF.Atan2(dir.Y, dir.X) - 0.35f;
        var slash1 = new Sprite2D
        {
            Texture = style == WandShotStyle.ThornStarbolt ? MeixuVfxTextures.ThornVineArc : MeixuVfxTextures.AnimeSlash,
            Material = style == WandShotStyle.StarlightSlash
                ? MeixuVfxTextures.CreatePrismaticSlashMaterial(GleamColor, AetherColor, speed: 6.2f)
                : addMat,
            Rotation = slashAngle,
            Modulate = WithAlpha(mainColor, 0f),
        };
        impactRoot.AddChild(slash1);

        Sprite2D? slash2 = null;
        if (crossSlash)
        {
            slash2 = new Sprite2D
            {
                Texture = MeixuVfxTextures.AnimeSlash,
                Material = style == WandShotStyle.StarlightSlash
                    ? MeixuVfxTextures.CreatePrismaticSlashMaterial(AetherColor, GleamCore, speed: 5.5f, phase: 0.4f)
                    : addMat,
                Rotation = slashAngle + 1.18f,
                Modulate = WithAlpha(accentColor, 0f),
            };
            impactRoot.AddChild(slash2);
        }

        Line2D? constLines = null;
        Sprite2D[]? constNodes = null;
        if (style == WandShotStyle.StarlightSlash)
        {
            constLines = new Line2D
            {
                Width = 3.2f,
                Material = addMat,
                DefaultColor = WithAlpha(GleamColor, 0f),
                Antialiased = true,
            };
            root.AddChild(constLines);
            constNodes = new Sprite2D[3];
            for (int c = 0; c < 3; c++)
            {
                float a = -MathF.PI * 0.5f + c * MathF.Tau / 3f;
                var cn = new Sprite2D
                {
                    Texture = MeixuVfxTextures.ConstellationNode,
                    Material = addMat,
                    Position = endLocal + new Vector2(MathF.Cos(a) * 86f, MathF.Sin(a) * 68f),
                    Modulate = WithAlpha(c == 1 ? AetherColor : GleamCore, 0f),
                };
                root.AddChild(cn);
                constNodes[c] = cn;
            }
        }

        var impactRing = new Sprite2D
        {
            Texture = MeixuVfxTextures.ShockRing,
            Material = addMat,
            Modulate = WithAlpha(coreColor, 0f),
        };
        impactRoot.AddChild(impactRing);

        var impactStar = new Sprite2D
        {
            Texture = style == WandShotStyle.StarlightSlash ? MeixuVfxTextures.ConstellationNode : MeixuVfxTextures.StarBurst,
            Material = addMat,
            Modulate = WithAlpha(accentColor, 0f),
        };
        impactRoot.AddChild(impactStar);

        var motes = SpawnBurstMotes(
            impactRoot, addMat, moteCount,
            usePetals: usePetals,
            primaryTint: mainColor,
            secondaryTint: accentColor,
            speedMin: 150f, speedMax: 390f);

        RegisterFx(tree, new BeamImpactFx
        {
            Root = root,
            OuterLine = outerLine,
            CoreLine = coreLine,
            HelixLine = helixLine,
            CastCircle = castCircle,
            ProjectileHead = projHead,
            OrientProjectileToTangent = style == WandShotStyle.ThornStarbolt,
            ProjectileSpin = 8.0f,
            ImpactRoot = impactRoot,
            ImpactSlash1 = slash1,
            ImpactSlash2 = slash2,
            ImpactRing = impactRing,
            ImpactStar = impactStar,
            ConstellationLines = constLines,
            ConstellationNodes = constNodes,
            Motes = motes,
            EndLocal = endLocal,
            Ctrl1 = ctrl1,
            Ctrl2 = ctrl2,
            Normal = normal,
            TravelDuration = 0.15f,
            WaveAmp = 12f,
            SlashScaleMax = slashScale,
            CastScaleMax = 0.72f * wandScale,
            Duration = 0.48f + wandDur,
        });
    }

    /// <summary>花瓣齐射 (PetalVolley): staggered multi-arc launching RoseBlade daggers + fluttering rose petals.</summary>
    public static void PlayPetalVolley(Player? player, Creature? target, int hitCount)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        Vector2 endGlobal = ResolveGlobalAnchor(targetNode!, waist: false);
        int shots = Math.Clamp(hitCount, 1, 5);

        for (int s = 0; s < shots; s++)
        {
            var (pvOff, pvScale, pvDur) = NextCastChainSlot(ground: false);
            var root = CreateRoot(vfxContainer, $"MeixuPetalVolley_{s}", startGlobal + pvOff, zIndex: 20);
            Vector2 endLocal = root.ToLocal(endGlobal) + new Vector2(NextSigned() * 18f, NextSigned() * 18f);
            Vector2 dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Right;
            Vector2 normal = new(-dir.Y, dir.X);
            float side = (s & 1) == 0 ? -1f : 1f;
            float arch = side * (75f + s * 36f);

            var addMat = CreateAdditiveMat();
            var castFlare = new Sprite2D
            {
                Texture = MeixuVfxTextures.MagicCircle,
                Material = MeixuVfxTextures.CreateArcaneCircleMaterial(3.4f, 4.8f, s * 0.55f),
                Modulate = WithAlpha(RoseColor, 0f),
            };
            root.AddChild(castFlare);

            var outerLine = CreateLine(16f, MeixuVfxTextures.TaperBeamCurve, RoseColor, addMat);
            var coreLine = CreateLine(5.5f, MeixuVfxTextures.CoreBeamCurve, RoseCore, addMat);
            var bladeHead = new Sprite2D
            {
                Texture = MeixuVfxTextures.RoseBladeTex,
                Material = addMat,
                Scale = Vector2.One * 0.30f,
                Modulate = RoseCore,
            };
            root.AddChild(outerLine);
            root.AddChild(coreLine);
            root.AddChild(bladeHead);

            var impRoot = new Node2D { Position = endLocal, Visible = false };
            root.AddChild(impRoot);
            var slash = new Sprite2D
            {
                Texture = MeixuVfxTextures.AnimeSlash,
                Material = MeixuVfxTextures.CreatePrismaticSlashMaterial(RoseColor, GleamColor, 5.8f, s * 0.25f),
                Rotation = -0.35f + s * 0.48f,
                Modulate = WithAlpha(RoseColor, 0f),
            };
            var ring = new Sprite2D
            {
                Texture = MeixuVfxTextures.ShockRing,
                Material = addMat,
                Modulate = WithAlpha(RoseCore, 0f),
            };
            impRoot.AddChild(slash);
            impRoot.AddChild(ring);

            var motes = SpawnBurstMotes(
                impRoot, addMat, 7, usePetals: true,
                primaryTint: RoseColor, secondaryTint: GleamColor,
                speedMin: 140f, speedMax: 340f);

            RegisterFx(tree, new BeamImpactFx
            {
                Root = root,
                Delay = s * 0.065f,
                OuterLine = outerLine,
                CoreLine = coreLine,
                CastCircle = castFlare,
                ProjectileHead = bladeHead,
                OrientProjectileToTangent = true,
                ImpactRoot = impRoot,
                ImpactSlash1 = slash,
                ImpactRing = ring,
                Motes = motes,
                EndLocal = endLocal,
                Ctrl1 = endLocal * 0.30f + normal * arch,
                Ctrl2 = endLocal * 0.72f + normal * (arch * 0.65f),
                Normal = normal,
                TravelDuration = 0.13f,
                WaveAmp = 10f,
                SlashScaleMax = 0.94f,
                CastScaleMax = 0.56f * pvScale,
                Duration = 0.42f + pvDur,
            });
        }
    }

    /// <summary>使魔飞扑 (FamiliarPounce): playful agile golden-white familiar pounce arc + 3-claw scratch mark.</summary>
    public static void PlayFamiliarPounce(Player? player, Creature? target)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        Meixu.Character.MeixuSpineVisuals.TryTriggerSpecialAnim(player, Meixu.Character.MeixuSpineVisuals.FamiliarCommandTrigger);
        MeixuVfxTextures.EnsureBuilt();
        // Launches from the familiar's perch near Meixu's upper-right shoulder
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: false) + new Vector2(56f, -44f);
        Vector2 endGlobal = ResolveGlobalAnchor(targetNode!, waist: false);

        var root = CreateRoot(vfxContainer, "MeixuFamiliarPounceVfx", startGlobal, zIndex: 20);
        Vector2 endLocal = root.ToLocal(endGlobal);
        Vector2 dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Right;
        Vector2 normal = new(-dir.Y, dir.X);
        float arch = -Math.Clamp(endLocal.Length() * 0.30f, 95f, 210f);

        var addMat = CreateAdditiveMat();
        var castCircle = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = addMat,
            Modulate = WithAlpha(GleamColor, 0f),
        };
        root.AddChild(castCircle);

        var outerLine = CreateLine(18f, MeixuVfxTextures.SweepArcCurve, GleamColor, addMat);
        var coreLine = CreateLine(6f, MeixuVfxTextures.CoreBeamCurve, new Color(1f, 0.98f, 0.94f, 1f), addMat);
        root.AddChild(outerLine);
        root.AddChild(coreLine);

        var impRoot = new Node2D { Position = endLocal, Visible = false };
        root.AddChild(impRoot);

        var clawMark = new Sprite2D
        {
            Texture = MeixuVfxTextures.FamiliarPaw,
            Material = addMat,
            Rotation = -0.15f,
            Modulate = WithAlpha(GleamColor, 0f),
        };
        var ring = new Sprite2D
        {
            Texture = MeixuVfxTextures.ShockRing,
            Material = addMat,
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var star = new Sprite2D
        {
            Texture = MeixuVfxTextures.StarBurst,
            Material = addMat,
            Modulate = WithAlpha(GleamCore, 0f),
        };
        impRoot.AddChild(clawMark);
        impRoot.AddChild(ring);
        impRoot.AddChild(star);

        var motes = SpawnBurstMotes(
            impRoot, addMat, 10, usePetals: false,
            primaryTint: GleamColor, secondaryTint: RoseColor,
            speedMin: 150f, speedMax: 360f);

        RegisterFx(tree, new BeamImpactFx
        {
            Root = root,
            OuterLine = outerLine,
            CoreLine = coreLine,
            CastCircle = castCircle,
            ImpactRoot = impRoot,
            ImpactSlash1 = clawMark,
            ImpactRing = ring,
            ImpactStar = star,
            Motes = motes,
            EndLocal = endLocal,
            Ctrl1 = endLocal * 0.28f + normal * arch,
            Ctrl2 = endLocal * 0.72f + normal * (arch * 0.85f),
            Normal = normal,
            TravelDuration = 0.16f,
            WaveAmp = 7f,
            SlashScaleMax = 1.28f,
            CastScaleMax = 0.56f,
            Duration = 0.48f,
        });
    }

    /// <summary>扫帚掠袭 (BroomstickSweep): crisp Aether-gold magical broom crescent sweep across all enemies (no shake).</summary>
    public static void PlayBroomstickSweep(Player? player, IEnumerable<Creature> targets)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var combatRoom = NCombatRoom.Instance!;
        var targetGlobals = new List<Vector2>();
        foreach (var e in targets)
        {
            if (!e.IsAlive) continue;
            var node = combatRoom.GetCreatureNode(e);
            if (node is not null && GodotObject.IsInstanceValid(node))
                targetGlobals.Add(ResolveGlobalAnchor(node, waist: false));
        }

        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        Vector2 endGlobal = targetGlobals.Count > 0
            ? targetGlobals[^1] + new Vector2(100f, -18f)
            : startGlobal + new Vector2(920f, -35f);

        var root = CreateRoot(vfxContainer, "MeixuBroomSweepVfx", Vector2.Zero, zIndex: 20);
        Vector2 startLocal = root.ToLocal(startGlobal);
        Vector2 endLocal = root.ToLocal(endGlobal);
        Vector2 mid = (startLocal + endLocal) * 0.5f + new Vector2(0f, -135f);

        var addMat = CreateAdditiveMat();
        var arcGlow = CreateLine(34f, MeixuVfxTextures.SweepArcCurve, AetherColor, addMat);
        var arcCore = CreateLine(10f, MeixuVfxTextures.SweepArcCurve, GleamCore, addMat);
        root.AddChild(arcGlow);
        root.AddChild(arcCore);

        var bursts = new List<Sprite2D>();
        var motes = new List<Mote>();
        foreach (var tg in targetGlobals)
        {
            Vector2 tl = root.ToLocal(tg);
            var slash = new Sprite2D
            {
                Texture = MeixuVfxTextures.AnimeSlash,
                Material = addMat,
                Position = tl,
                Rotation = -0.18f + NextSigned() * 0.25f,
                Modulate = WithAlpha(AetherColor, 0f),
            };
            root.AddChild(slash);
            bursts.Add(slash);

            motes.AddRange(SpawnBurstMotes(
                root, addMat, 6, usePetals: false,
                primaryTint: AetherColor, secondaryTint: GleamColor,
                speedMin: 140f, speedMax: 360f, origin: tl));
        }

        RegisterFx(tree, new SweepWaveFx
        {
            Root = root,
            ArcGlow = arcGlow,
            ArcCore = arcCore,
            TargetBursts = bursts,
            Motes = motes,
            StartPt = startLocal,
            EndPt = endLocal,
            ControlPt = mid,
            Duration = 0.50f,
        });
    }

    /// <summary>防御 / 红衬披肩 / 巫帽庇护 / 棘蔷花障 / 咏唱定式: shader-flowing classical arcane barriers.</summary>
    public static void PlayBarrierWard(Player? player, ShieldStyle style)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        Meixu.Character.MeixuSpineVisuals.TryTriggerSpecialAnim(player, Meixu.Character.MeixuSpineVisuals.DefendTrigger);
        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var (wardOff, wardScale, wardDur) = NextCastChainSlot(ground: false);
        var root = CreateRoot(vfxContainer, $"MeixuBarrier_{style}", centerGlobal + wardOff, zIndex: 18);
        var addMat = CreateAdditiveMat();

        Color mainCol;
        Color accentCol;
        bool useDomeShader;
        bool usePetals;
        bool useHelix = false;
        float scale;
        float dur;
        int moteCount;
        Texture2D primaryTex;
        Texture2D? orbitTex = null;
        int orbitCount = 0;

        switch (style)
        {
            case ShieldStyle.CrimsonMantle:
                mainCol = RoseColor;
                accentCol = GleamColor;
                useDomeShader = true;
                usePetals = true;
                useHelix = true;
                scale = 1.24f;
                dur = 0.54f;
                moteCount = 12;
                primaryTex = MeixuVfxTextures.ShieldDome;
                orbitTex = MeixuVfxTextures.RosePetal;
                orbitCount = 4;
                break;
            case ShieldStyle.WitchHatWard:
                mainCol = GleamColor;
                accentCol = AetherColor;
                useDomeShader = true;
                usePetals = false;
                scale = 1.18f;
                dur = 0.50f;
                moteCount = 11;
                primaryTex = MeixuVfxTextures.CrystalWard;
                orbitTex = MeixuVfxTextures.ConstellationNode;
                orbitCount = 4;
                break;
            case ShieldStyle.ThornGarden:
                mainCol = RoseColor;
                accentCol = EmeraldThorn;
                useDomeShader = true;
                usePetals = true;
                scale = 1.28f;
                dur = 0.56f;
                moteCount = 15;
                primaryTex = MeixuVfxTextures.ThornCrown;
                orbitTex = MeixuVfxTextures.ThornVineArc;
                orbitCount = 3;
                break;
            case ShieldStyle.ReciteVerse:
                mainCol = GleamColor;
                accentCol = RoseColor;
                useDomeShader = false;
                usePetals = false;
                scale = 1.04f;
                dur = 0.48f;
                moteCount = 8;
                primaryTex = MeixuVfxTextures.ShockRing;
                orbitTex = MeixuVfxTextures.GrimoirePage;
                orbitCount = 5;
                break;
            default: // Defend: crisp translucent curved energy-ward + 2 floating crystal shards (no spinning circle)
                mainCol = GleamColor;
                accentCol = AetherColor;
                useDomeShader = false;
                usePetals = false;
                scale = 0.98f;
                dur = 0.42f;
                moteCount = 7;
                primaryTex = MeixuVfxTextures.CrystalWard;
                orbitTex = MeixuVfxTextures.CrystalShard;
                orbitCount = 2;
                break;
        }

        var circleA = new Sprite2D
        {
            Texture = style == ShieldStyle.WitchHatWard ? MeixuVfxTextures.PentagramSeal : MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 2.6f, pulseSpeed: 4.2f, phase: NextUnit() * 6f),
            Modulate = WithAlpha(mainCol, 0f),
        };
        root.AddChild(circleA);

        Sprite2D? dome = null;
        if (useDomeShader)
        {
            dome = new Sprite2D
            {
                Texture = MeixuVfxTextures.ShieldDome,
                Material = MeixuVfxTextures.CreateShieldFlowMaterial(accentCol, flowSpeed: 2.6f, phase: NextUnit() * 6f),
                Modulate = WithAlpha(mainCol, 0f),
            };
            root.AddChild(dome);
        }

        Line2D? helixA = null;
        Line2D? helixB = null;
        if (useHelix)
        {
            helixA = CreateLine(12f, MeixuVfxTextures.TaperBeamCurve, mainCol, addMat);
            helixB = CreateLine(7f, MeixuVfxTextures.CoreBeamCurve, accentCol, addMat);
            root.AddChild(helixA);
            root.AddChild(helixB);
        }

        List<Sprite2D>? orbitSprites = null;
        if (orbitTex is not null && orbitCount > 0)
        {
            orbitSprites = new List<Sprite2D>(orbitCount);
            for (int i = 0; i < orbitCount; i++)
            {
                var sp = new Sprite2D
                {
                    Texture = orbitTex,
                    Material = addMat,
                    Modulate = WithAlpha((i & 1) == 0 ? mainCol : accentCol, 0f),
                };
                root.AddChild(sp);
                orbitSprites.Add(sp);
            }
        }

        var circleB = new Sprite2D
        {
            Texture = MeixuVfxTextures.ShockRing,
            Material = addMat,
            Modulate = WithAlpha(accentCol, 0f),
        };
        root.AddChild(circleB);

        var motes = SpawnRisingMotes(
            root, addMat, moteCount,
            usePetals: usePetals, useDrops: false,
            primaryTint: mainCol, secondaryTint: accentCol);

        RegisterFx(tree, new SelfAuraFx
        {
            Root = root,
            CircleA = circleA,
            CircleB = circleB,
            Dome = dome,
            HelixA = helixA,
            HelixB = helixB,
            OrbitSprites = orbitSprites,
            OrbitRadius = style == ShieldStyle.ThornGarden ? 104f : 86f,
            OrbitSpin = style == ShieldStyle.ThornGarden ? -3.0f : 3.4f,
            Motes = motes,
            TargetScale = scale * wardScale,
            SpinSpeed = style == ShieldStyle.ThornGarden ? -2.4f : 2.1f,
            RiseHeight = 160f,
            Duration = dur + wardDur,
        });
    }

    /// <summary>五芒拾遗 (FamiliarFetch): luminous Aether-gold ribbon streaking from Draw Pile into Hand.</summary>
    public static void PlayFamiliarFetch(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;

        Meixu.Character.MeixuSpineVisuals.TryTriggerSpecialAnim(player, Meixu.Character.MeixuSpineVisuals.FamiliarCommandTrigger);
        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        var ui = NCombatRoom.Instance?.Ui;
        Vector2 startGlobal = ui?.DrawPile is { } draw && GodotObject.IsInstanceValid(draw)
            ? draw.GlobalPosition + draw.Size * 0.5f
            : vfxContainer.GlobalPosition + new Vector2(screenSize.X * 0.06f, screenSize.Y * 0.88f);
        Vector2 endGlobal = ResolveHandGlobalCenter(vfxContainer, screenSize);

        var root = CreateRoot(vfxContainer, "MeixuFamiliarFetchVfx", startGlobal, zIndex: 22);
        Vector2 endLocal = root.ToLocal(endGlobal);
        float archY = -Math.Clamp(screenSize.Y * 0.22f, 150f, 280f);
        Vector2 ctrl1 = endLocal * 0.25f + new Vector2(0f, archY);
        Vector2 ctrl2 = endLocal * 0.76f + new Vector2(0f, archY * 0.82f);

        var addMat = CreateAdditiveMat();
        var outer = CreateLine(24f, MeixuVfxTextures.SweepArcCurve, AetherColor, addMat);
        var core = CreateLine(8f, MeixuVfxTextures.CoreBeamCurve, GleamCore, addMat);
        root.AddChild(outer);
        root.AddChild(core);

        var arrival = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.0f, pulseSpeed: 4.5f),
            Position = endLocal,
            Modulate = WithAlpha(GleamColor, 0f),
        };
        root.AddChild(arrival);

        var motes = new List<Mote>(8);
        for (int i = 0; i < 8; i++)
        {
            Color tint = (i & 1) == 0 ? GleamColor : AetherColor;
            var sp = new Sprite2D
            {
                Texture = MeixuVfxTextures.FourPointStar,
                Material = addMat,
                Modulate = WithAlpha(tint, 0f),
            };
            root.AddChild(sp);
            motes.Add(new Mote
            {
                Sprite = sp,
                Pos = Vector2.Zero,
                Vel = new Vector2(NextSigned() * 44f, NextSigned() * 44f),
                Spin = 5f,
                BaseScale = 0.34f + NextUnit() * 0.20f,
                Tint = tint,
            });
        }

        RegisterFx(tree, new FetchRibbonFx
        {
            Root = root,
            OuterTrail = outer,
            CoreTrail = core,
            ArrivalRing = arrival,
            TrailMotes = motes,
            EndLocal = endLocal,
            Ctrl1 = ctrl1,
            Ctrl2 = ctrl2,
            Duration = 0.48f,
        });
    }

    /// <summary>写入铭纹: perspective-wrapped cascading filigree MagicCircle at feet + rising rune motes.</summary>
    public static void PlayRuneInscribe(Player? player, MeixuRune rune)
    {
        MeixuGrimoireHalo.Refresh(player);
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var (rOff, rScale, rDur) = NextCastChainSlot(ground: true);
        Vector2 feetGlobal = ResolveGlobalFeet(casterNode);
        var root = CreateRoot(vfxContainer, "MeixuRuneInscribeVfx", feetGlobal + rOff, zIndex: 16);
        var addMat = CreateAdditiveMat();

        var (col, core) = RuneColors(rune);
        var groundSeal = new Sprite2D
        {
            Texture = rune == MeixuRune.Gleam ? MeixuVfxTextures.PentagramSeal : MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.2f, pulseSpeed: 4.8f, phase: NextUnit() * 4f),
            Modulate = WithAlpha(col, 0f),
        };
        root.AddChild(groundSeal);

        var motes = SpawnRisingMotes(
            root, addMat, 7,
            usePetals: rune == MeixuRune.Rose,
            useDrops: rune == MeixuRune.Aether,
            primaryTint: col, secondaryTint: core);

        RegisterFx(tree, new SelfAuraFx
        {
            Root = root,
            CircleA = groundSeal,
            Motes = motes,
            TargetScale = 0.88f * rScale,
            SpinSpeed = rune == MeixuRune.Aether ? -3.0f : 3.0f,
            FlatGround = true,
            Duration = 0.42f + rDur,
        });
    }

    /// <summary>
    /// 魔导书满槽咏唱 (Grimoire compile): 3 overhead runes collapse into center flash and fly as a ribbon into Hand!
    /// </summary>
    public static void PlayGrimoireCompileCollapse(Player? player, IReadOnlyList<MeixuRune> snapshotRunes)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        Vector2 centerGlobal = MeixuGrimoireHalo.GetCenterGlobalPosition(player)
            ?? (ResolveGlobalTopClearance(casterNode));
        Vector2[] slotGlobals = MeixuGrimoireHalo.GetSlotGlobalPositions(player)
            ?? [centerGlobal + new Vector2(-46f, 8f), centerGlobal + new Vector2(0f, -8f), centerGlobal + new Vector2(46f, 8f)];
        Vector2 handGlobal = ResolveHandGlobalCenter(vfxContainer, screenSize);

        var root = CreateRoot(vfxContainer, "MeixuGrimoireCollapseVfx", Vector2.Zero, zIndex: 23);
        Vector2 centerLocal = root.ToLocal(centerGlobal);
        Vector2 handLocal = root.ToLocal(handGlobal);
        var addMat = CreateAdditiveMat();

        var orbs = new Sprite2D[MeixuGrimoire.Capacity];
        var starts = new Vector2[MeixuGrimoire.Capacity];
        for (int i = 0; i < MeixuGrimoire.Capacity; i++)
        {
            MeixuRune r = i < snapshotRunes.Count ? snapshotRunes[i] : MeixuRune.Gleam;
            var (rc, _) = RuneColors(r);
            starts[i] = root.ToLocal(slotGlobals[i]);
            var sp = new Sprite2D
            {
                Texture = MeixuVfxTextures.RuneOrb,
                Material = addMat,
                Position = starts[i],
                Modulate = rc,
            };
            root.AddChild(sp);
            orbs[i] = sp;
        }

        MeixuRune finale = snapshotRunes.Count > 0 ? snapshotRunes[^1] : MeixuRune.Gleam;
        var (finCol, finCore) = RuneColors(finale);

        var burst = new Sprite2D
        {
            Texture = MeixuVfxTextures.StarBurst,
            Material = addMat,
            Position = centerLocal,
            Modulate = WithAlpha(finCore, 0f),
        };
        root.AddChild(burst);

        var trailGlow = CreateLine(26f, MeixuVfxTextures.SweepArcCurve, finCol, addMat);
        var trailCore = CreateLine(9f, MeixuVfxTextures.CoreBeamCurve, finCore, addMat);
        root.AddChild(trailGlow);
        root.AddChild(trailCore);

        var arrival = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.4f, pulseSpeed: 5.0f),
            Position = handLocal,
            Modulate = WithAlpha(GleamColor, 0f),
        };
        root.AddChild(arrival);

        var motes = SpawnBurstMotes(
            root, addMat, 12, usePetals: finale == MeixuRune.Rose,
            primaryTint: finCol, secondaryTint: GleamColor,
            speedMin: 110f, speedMax: 290f, origin: centerLocal);

        Vector2 mid = (centerLocal + handLocal) * 0.5f;
        RegisterFx(tree, new GrimoireCollapseFx
        {
            Root = root,
            CollapseOrbs = orbs,
            StartPositions = starts,
            CenterBurst = burst,
            HandTrailGlow = trailGlow,
            HandTrailCore = trailCore,
            HandArrivalRing = arrival,
            Motes = motes,
            CenterPos = centerLocal,
            HandLocal = handLocal,
            Ctrl1 = centerLocal + new Vector2(120f, -90f),
            Ctrl2 = mid + new Vector2(60f, -60f),
            CollapseDuration = 0.16f,
            Duration = 0.62f,
        });
    }

    /// <summary>炼金注能 / 炼金调和 / 星露药剂 / 魔导共鸣 / 羽笔收束 / 倒装咏唱 / 星辰涌动 (all Tier-1 clean).</summary>
    public static void PlayArcaneChannel(Player? player, ChannelStyle style)
    {
        if (style == ChannelStyle.InvertVerse)
            MeixuGrimoireHalo.TriggerInvertVisual(player);

        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var (chOff, chScale, chDur) = NextCastChainSlot(ground: true);
        Vector2 feetGlobal = ResolveGlobalFeet(casterNode);
        var root = CreateRoot(vfxContainer, $"MeixuChannel_{style}", feetGlobal + chOff, zIndex: 18);
        var addMat = CreateAdditiveMat();

        Color mainCol;
        Color subCol;
        bool usePillar = false;
        bool useHelix = false;
        bool useDrops = false;
        bool usePetals = false;
        float scale = 1.06f;
        float dur = 0.50f;
        float spin = 2.8f;

        switch (style)
        {
            case ChannelStyle.AlchemicalInfusion:
                mainCol = AetherColor;
                subCol = GleamColor;
                useDrops = true;
                useHelix = true;
                scale = 1.04f;
                break;
            case ChannelStyle.AlchemyBrew:
                mainCol = AetherColor;
                subCol = RoseColor;
                useDrops = true;
                scale = 1.00f;
                dur = 0.46f;
                break;
            case ChannelStyle.StarlightTonic:
                mainCol = AetherColor;
                subCol = AetherCore;
                useDrops = true;
                usePillar = true;
                scale = 1.10f;
                break;
            case ChannelStyle.GrimoireResonance:
                mainCol = GleamColor;
                subCol = RoseColor;
                useHelix = true;
                usePetals = true;
                scale = 1.16f;
                dur = 0.54f;
                break;
            case ChannelStyle.QuillFlourish:
                mainCol = AetherColor;
                subCol = GleamCore;
                useHelix = true;
                scale = 1.02f;
                dur = 0.46f;
                break;
            case ChannelStyle.InvertVerse:
                mainCol = GleamColor;
                subCol = AetherColor;
                useHelix = true;
                spin = -4.6f; // reverse spin mirroring rune inversion!
                scale = 1.08f;
                dur = 0.48f;
                break;
            default: // AstralSurge: brisk luminous boost without screen dim or shake
                mainCol = GleamColor;
                subCol = AetherColor;
                usePillar = true;
                useHelix = true;
                scale = 1.24f;
                dur = 0.56f;
                break;
        }

        var mainTex = style is ChannelStyle.GrimoireResonance or ChannelStyle.InvertVerse
            ? MeixuVfxTextures.PentagramSeal
            : MeixuVfxTextures.MagicCircle;
        bool useFlatSeal = true;

        var circleA = new Sprite2D
        {
            Texture = mainTex,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: MathF.Abs(spin), pulseSpeed: 4.2f, phase: NextUnit() * 4f),
            Modulate = WithAlpha(mainCol, 0f),
        };
        root.AddChild(circleA);

        List<Sprite2D>? orbitSprites = null;
        if (style == ChannelStyle.QuillFlourish)
        {
            orbitSprites = [];
            for (int i = 0; i < 5; i++)
            {
                var p = new Sprite2D { Texture = MeixuVfxTextures.GrimoirePage, Material = addMat, Modulate = WithAlpha((i & 1) == 0 ? AetherColor : GleamCore, 0f) };
                root.AddChild(p);
                orbitSprites.Add(p);
            }
        }
        else if (style == ChannelStyle.InvertVerse)
        {
            orbitSprites = [];
            for (int i = 0; i < 2; i++)
            {
                var p = new Sprite2D { Texture = i == 0 ? MeixuVfxTextures.CrescentMoon : MeixuVfxTextures.HourglassSigil, Material = addMat, Modulate = WithAlpha(i == 0 ? AetherColor : GleamColor, 0f) };
                root.AddChild(p);
                orbitSprites.Add(p);
            }
        }
        else if (style == ChannelStyle.AstralSurge)
        {
            orbitSprites = [];
            for (int i = 0; i < 5; i++)
            {
                var p = new Sprite2D { Texture = MeixuVfxTextures.ConstellationNode, Material = addMat, Modulate = WithAlpha((i & 1) == 0 ? GleamCore : AetherColor, 0f) };
                root.AddChild(p);
                orbitSprites.Add(p);
            }
        }
        else if (style is ChannelStyle.AlchemicalInfusion or ChannelStyle.AlchemyBrew)
        {
            orbitSprites = [];
            for (int i = 0; i < 4; i++)
            {
                var p = new Sprite2D { Texture = MeixuVfxTextures.PotionDrop, Material = addMat, Modulate = WithAlpha((i & 1) == 0 ? AetherColor : subCol, 0f) };
                root.AddChild(p);
                orbitSprites.Add(p);
            }
        }

        Sprite2D? pillar = null;
        if (usePillar)
        {
            pillar = new Sprite2D
            {
                Texture = MeixuVfxTextures.MagicPillar,
                Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 3.4f, direction: 1.0f),
                Centered = false,
                Offset = new Vector2(-128f, -246f),
                Modulate = WithAlpha(subCol, 0f),
            };
            root.AddChild(pillar);
        }

        var burst = new Sprite2D
        {
            Texture = style == ChannelStyle.AstralSurge ? MeixuVfxTextures.ConstellationNode : MeixuVfxTextures.StarBurst,
            Material = addMat,
            Position = new Vector2(0f, -104f),
            Modulate = WithAlpha(mainCol, 0f),
        };
        root.AddChild(burst);

        Line2D? helixA = null;
        Line2D? helixB = null;
        if (useHelix)
        {
            helixA = CreateLine(15f, MeixuVfxTextures.TaperBeamCurve, mainCol, addMat);
            helixB = CreateLine(11f, MeixuVfxTextures.CoreBeamCurve, subCol, addMat);
            root.AddChild(helixA);
            root.AddChild(helixB);
        }

        var motes = SpawnRisingMotes(
            root, addMat, usePillar ? 14 : 10,
            usePetals: usePetals, useDrops: useDrops,
            primaryTint: mainCol, secondaryTint: subCol);

        RegisterFx(tree, new SelfAuraFx
        {
            Root = root,
            CircleA = circleA,
            Pillar = pillar,
            Burst = burst,
            HelixA = helixA,
            HelixB = helixB,
            OrbitSprites = orbitSprites,
            OrbitRadius = style == ChannelStyle.AstralSurge ? 112f : 82f,
            OrbitSpin = style == ChannelStyle.InvertVerse ? -5.0f : 3.6f,
            Motes = motes,
            TargetScale = scale * chScale,
            SpinSpeed = spin,
            RiseHeight = 230f,
            FlatGround = useFlatSeal,
            Duration = dur + chDur,
        });
    }

    // ==================== TIER 2: JAPANESE ANIME 3-PHASE CLIMAX FINISHERS ====================

    /// <summary>五芒秘印 (PentagramSeal): 0.10s dim charge -> giant shader pentagram + crimson-gold pillar + ScreenShake.</summary>
    public static void PlayPentagramSealFinisher(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuPentagramSealClimax", Vector2.Zero, zIndex: 23);
        Vector2 centerLocal = root.ToLocal(centerGlobal);
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.05f, 0.01f, 0.04f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.36f, 0.04f, 0.16f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(1.00f, 0.80f, 0.36f, 0f));
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);

        var seal1 = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.6f, pulseSpeed: 5.5f),
            Position = centerLocal,
            Modulate = WithAlpha(GleamColor, 0f),
        };
        var seal2 = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: -2.8f, pulseSpeed: 4.2f, phase: 1.3f),
            Position = centerLocal,
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var pillar = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 4.6f, direction: 1.0f),
            Centered = false,
            Offset = new Vector2(-128f, -246f),
            Position = root.ToLocal(ResolveGlobalFeet(casterNode)),
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = centerLocal, Modulate = WithAlpha(GleamCore, 0f) };
        var ring1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = centerLocal, Modulate = WithAlpha(RoseColor, 0f) };
        var ring2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = centerLocal, Modulate = WithAlpha(AetherColor, 0f) };

        root.AddChild(seal2);
        root.AddChild(seal1);
        root.AddChild(pillar);
        root.AddChild(star);
        root.AddChild(ring1);
        root.AddChild(ring2);

        var motes = SpawnBurstMotes(
            root, addMat, 28, usePetals: true,
            primaryTint: RoseColor, secondaryTint: GleamColor,
            speedMin: 240f, speedMax: 780f, origin: centerLocal);

        RegisterFx(tree, new AnimeClimaxFx
        {
            Root = root,
            DimOverlay = dim,
            Vignette = vig,
            FlashRect = flash,
            PrimarySeal = seal1,
            SecondarySeal = seal2,
            Pillar = pillar,
            ImpactStar = star,
            ImpactRing1 = ring1,
            ImpactRing2 = ring2,
            Motes = motes,
            ChargeDuration = 0.10f,
            DimPeakAlpha = 0.50f,
            SealScaleMax = 2.85f,
            FlashPeakAlpha = 0.46f,
            ShakeLevel = ShakeStrength.Strong,
            Duration = 0.96f,
        });

        PlayRareAwakeningOverdrive(
            player,
            GleamColor,
            RoseColor,
            withPetals: true,
            withMusicalStaff: true,
            noteCount: 12,
            playBloomSfx: true);
    }

    /// <summary>蔷薇审判 (RoseJudgment): 0.10s dim charge -> overhead pentagram + high-contrast obsidian-crimson X-rift + rose petals.</summary>
    public static void PlayRoseJudgmentFinisher(Player? player, Creature? target)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out _, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        Vector2 targetGlobal = ResolveGlobalAnchor(targetNode!, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuRoseJudgmentClimax", Vector2.Zero, zIndex: 24);
        Vector2 targetLocal = root.ToLocal(targetGlobal);
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.06f, 0.008f, 0.025f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.40f, 0.02f, 0.10f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(1.00f, 0.24f, 0.44f, 0f));
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);

        // Sky seal strictly above target %Bounds top clearance
        Vector2 sealLocal = root.ToLocal(ResolveGlobalTopClearance(targetNode!)) + new Vector2(0f, -26f);
        var skySeal = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.8f, pulseSpeed: 5.5f),
            Position = sealLocal,
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var pillar = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 5.0f, direction: -1.0f), // descending judgment beam!
            Centered = false,
            Offset = new Vector2(-128f, -246f),
            Position = root.ToLocal(ResolveGlobalFeet(targetNode!)),
            Modulate = WithAlpha(RoseColor, 0f),
        };
        root.AddChild(skySeal);
        root.AddChild(pillar);

        // Primary diagonal crimson-obsidian slash + crisp secondary cross-slash
        var riftDark = CreateLine(104f, MeixuVfxTextures.RiftCurve, DarkObsidian, null);
        var riftGlow = CreateLine(74f, MeixuVfxTextures.RiftCurve, RoseColor, addMat);
        var riftCore = CreateLine(22f, MeixuVfxTextures.RiftCurve, RoseCore, addMat);
        var crossDark = CreateLine(68f, MeixuVfxTextures.RiftCurve, DarkObsidian, null);
        var crossGlow = CreateLine(44f, MeixuVfxTextures.RiftCurve, GleamColor, addMat);
        var crossCore = CreateLine(14f, MeixuVfxTextures.RiftCurve, GleamCore, addMat);
        root.AddChild(riftDark);
        root.AddChild(riftGlow);
        root.AddChild(riftCore);
        root.AddChild(crossDark);
        root.AddChild(crossGlow);
        root.AddChild(crossCore);

        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = targetLocal, Modulate = WithAlpha(GleamColor, 0f) };
        var ring1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = targetLocal, Modulate = WithAlpha(RoseColor, 0f) };
        var ring2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = targetLocal, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(star);
        root.AddChild(ring1);
        root.AddChild(ring2);

        var motes = SpawnBurstMotes(
            root, addMat, 32, usePetals: true,
            primaryTint: RoseColor, secondaryTint: GleamColor,
            speedMin: 260f, speedMax: 880f, origin: targetLocal);

        RegisterFx(tree, new AnimeClimaxFx
        {
            Root = root,
            DimOverlay = dim,
            Vignette = vig,
            FlashRect = flash,
            PrimarySeal = skySeal,
            Pillar = pillar,
            RiftDark = riftDark,
            RiftGlow = riftGlow,
            RiftCore = riftCore,
            ExtraBeamDark = crossDark,
            ExtraBeamGlow = crossGlow,
            ExtraBeamCore = crossCore,
            ImpactStar = star,
            ImpactRing1 = ring1,
            ImpactRing2 = ring2,
            Motes = motes,
            RiftStart = targetLocal + new Vector2(-580f, -350f),
            RiftEnd = targetLocal + new Vector2(540f, 330f),
            BeamStart = targetLocal + new Vector2(440f, -290f),
            BeamEnd = targetLocal + new Vector2(-420f, 270f),
            ChargeDuration = 0.10f,
            DimPeakAlpha = 0.38f,
            SealScaleMax = 1.95f,
            FlashPeakAlpha = 0.36f,
            ShakeLevel = ShakeStrength.Medium,
            Duration = 0.78f,
        });
    }

    /// <summary>秘能贯射 (ArcanaBeam): 0.09s charge -> full-width piercing Aether-rose-white railgun magic beam + starburst explosion.</summary>
    public static void PlayArcanaBeamFinisher(Player? player, Creature? target)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        Vector2 targetGlobal = ResolveGlobalAnchor(targetNode!, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuArcanaBeamClimax", Vector2.Zero, zIndex: 24);
        Vector2 startLocal = root.ToLocal(startGlobal);
        Vector2 targetLocal = root.ToLocal(targetGlobal);
        Vector2 dir = (targetLocal - startLocal).LengthSquared() > 1f ? (targetLocal - startLocal).Normalized() : Vector2.Right;
        Vector2 beamOvershoot = targetLocal + dir * 420f;
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.03f, 0.02f, 0.07f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.14f, 0.06f, 0.34f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(0.54f, 0.88f, 1.00f, 0f));
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);

        var muzzleSeal = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 4.5f, pulseSpeed: 6.0f),
            Position = startLocal + dir * 24f,
            Modulate = WithAlpha(AetherColor, 0f),
        };
        var targetSeal = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: -3.5f, pulseSpeed: 5.0f),
            Position = targetLocal,
            Modulate = WithAlpha(RoseColor, 0f),
        };
        root.AddChild(muzzleSeal);
        root.AddChild(targetSeal);

        // Piercing wide obsidian-backed Aether-rose beam with blinding white core
        var beamDark = CreateLine(110f, MeixuVfxTextures.TaperBeamCurve, DarkObsidian, null);
        var beamGlow = CreateLine(80f, MeixuVfxTextures.TaperBeamCurve, AetherColor, addMat);
        var beamCore = CreateLine(28f, MeixuVfxTextures.CoreBeamCurve, AetherCore, addMat);
        // Secondary crimson spiral rail along the beam
        var roseDark = CreateLine(56f, MeixuVfxTextures.RiftCurve, new Color(0.28f, 0.03f, 0.14f, 0.75f), null);
        var roseGlow = CreateLine(36f, MeixuVfxTextures.RiftCurve, RoseColor, addMat);
        var roseCore = CreateLine(10f, MeixuVfxTextures.RiftCurve, RoseCore, addMat);
        root.AddChild(beamDark);
        root.AddChild(beamGlow);
        root.AddChild(beamCore);
        root.AddChild(roseDark);
        root.AddChild(roseGlow);
        root.AddChild(roseCore);

        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = targetLocal, Modulate = WithAlpha(AetherCore, 0f) };
        var ring1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = targetLocal, Modulate = WithAlpha(AetherColor, 0f) };
        var ring2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = targetLocal, Modulate = WithAlpha(RoseColor, 0f) };
        root.AddChild(star);
        root.AddChild(ring1);
        root.AddChild(ring2);

        var motes = SpawnBurstMotes(
            root, addMat, 28, usePetals: false,
            primaryTint: AetherColor, secondaryTint: RoseColor,
            speedMin: 260f, speedMax: 840f, origin: targetLocal);

        RegisterFx(tree, new AnimeClimaxFx
        {
            Root = root,
            DimOverlay = dim,
            Vignette = vig,
            FlashRect = flash,
            PrimarySeal = muzzleSeal,
            SecondarySeal = targetSeal,
            RiftDark = beamDark,
            RiftGlow = beamGlow,
            RiftCore = beamCore,
            ExtraBeamDark = roseDark,
            ExtraBeamGlow = roseGlow,
            ExtraBeamCore = roseCore,
            ImpactStar = star,
            ImpactRing1 = ring1,
            ImpactRing2 = ring2,
            Motes = motes,
            RiftStart = startLocal,
            RiftEnd = beamOvershoot,
            BeamStart = startLocal,
            BeamEnd = targetLocal + dir * 240f,
            ChargeDuration = 0.09f,
            DimPeakAlpha = 0.34f,
            SealScaleMax = 1.45f,
            FlashPeakAlpha = 0.34f,
            ShakeLevel = ShakeStrength.Medium,
            Duration = 0.74f,
        });
    }

    /// <summary>绯星陨落 (CrimsonStarfall): 0.11s sky dim -> giant overhead sky circle + staggered descending crimson star meteors on ALL enemies.</summary>
    public static void PlayCrimsonStarfallFinisher(Player? player, IEnumerable<Creature> targets)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        var targetNodes = new List<NCreature>();
        foreach (var e in targets)
        {
            if (!e.IsAlive) continue;
            var node = room.GetCreatureNode(e);
            if (node is not null && GodotObject.IsInstanceValid(node))
                targetNodes.Add(node);
        }

        var root = CreateRoot(vfxContainer, "MeixuCrimsonStarfallClimax", Vector2.Zero, zIndex: 24);
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.07f, 0.01f, 0.03f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.45f, 0.03f, 0.12f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(1.00f, 0.28f, 0.42f, 0f));
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);

        Vector2 skyCenter = new(screenSize.X * 0.68f, screenSize.Y * 0.14f);
        var skySeal = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.4f, pulseSpeed: 5.2f),
            Position = skyCenter,
            Modulate = WithAlpha(RoseColor, 0f),
        };
        root.AddChild(skySeal);

        var bolts = new List<MeteorShowerFx.MeteorBolt>();
        var motes = new List<Mote>();
        if (targetNodes.Count == 0)
        {
            // Fallback center-right target point if enemies already flagged dead
            var dummyPos = new Vector2(screenSize.X * 0.72f, screenSize.Y * 0.54f);
            bolts.Add(CreateMeteorBolt(root, addMat, dummyPos + new Vector2(-180f, -540f), dummyPos, dummyPos + new Vector2(0f, 70f), 0f));
            motes.AddRange(SpawnBurstMotes(root, addMat, 22, true, RoseColor, GleamColor, 240f, 760f, dummyPos));
        }
        else
        {
            for (int i = 0; i < targetNodes.Count; i++)
            {
                Vector2 tLocal = root.ToLocal(ResolveGlobalAnchor(targetNodes[i], waist: false));
                Vector2 feetLocal = root.ToLocal(ResolveGlobalFeet(targetNodes[i]));
                Vector2 skyStart = tLocal + new Vector2(-210f + NextSigned() * 60f, -560f);
                bolts.Add(CreateMeteorBolt(root, addMat, skyStart, tLocal, feetLocal, i * 0.055f));
                motes.AddRange(SpawnBurstMotes(root, addMat, 14, true, RoseColor, GleamColor, 220f, 700f, tLocal));
            }
        }

        RegisterFx(tree, new MeteorShowerFx
        {
            Root = root,
            DimOverlay = dim,
            Vignette = vig,
            FlashRect = flash,
            SkySeal = skySeal,
            Bolts = bolts,
            Motes = motes,
            ChargeDuration = 0.11f,
            Duration = 0.96f,
        });

        PlayRareSkyCataclysmOverlay(
            player,
            targetNodes.Count > 0 ? targetNodes[0].Entity : null,
            targets,
            RoseColor,
            GleamColor,
            slashCount: 3,
            withPetals: true,
            withShards: true,
            noteCount: 8,
            heavyShake: true,
            playBloomSfx: true);
    }

    private static MeteorShowerFx.MeteorBolt CreateMeteorBolt(
        Node2D root, CanvasItemMaterial addMat, Vector2 skyStart, Vector2 targetPos, Vector2 feetPos, float stagger)
    {
        var dark = CreateLine(78f, MeixuVfxTextures.TaperBeamCurve, DarkObsidian, null);
        var glow = CreateLine(54f, MeixuVfxTextures.TaperBeamCurve, RoseColor, addMat);
        var core = CreateLine(18f, MeixuVfxTextures.CoreBeamCurve, GleamCore, addMat);
        var pillar = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 5.2f, direction: -1.0f),
            Centered = false,
            Offset = new Vector2(-128f, -246f),
            Position = feetPos,
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = targetPos, Modulate = WithAlpha(GleamColor, 0f) };
        var ring = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = targetPos, Modulate = WithAlpha(RoseColor, 0f) };
        root.AddChild(pillar);
        root.AddChild(dark);
        root.AddChild(glow);
        root.AddChild(core);
        root.AddChild(star);
        root.AddChild(ring);

        return new MeteorShowerFx.MeteorBolt
        {
            DarkLine = dark,
            GlowLine = glow,
            CoreLine = core,
            Pillar = pillar,
            ImpactStar = star,
            ImpactRing = ring,
            SkyStart = skyStart,
            TargetPos = targetPos,
            Stagger = stagger,
        };
    }

    /// <summary>
    /// 编织法术 (WovenSpell): signature 3-phase climax scaled dynamically by compiled Rune order.
    /// Escalates extra-hard when Alternating Cadence (r0 != r1 &amp;&amp; r1 != r2) is triggered!
    /// </summary>
    public static void PlayWovenSpellRelease(Player? player, Creature? target, IReadOnlyList<MeixuRune> snapshotRunes)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        Vector2 targetGlobal = ResolveGlobalAnchor(targetNode!, waist: false);

        MeixuRune finale = snapshotRunes.Count > 0 ? snapshotRunes[^1] : MeixuRune.Rose;
        MeixuRune lead = snapshotRunes.Count > 0 ? snapshotRunes[0] : MeixuRune.Gleam;
        bool isAlternating = snapshotRunes.Count == MeixuGrimoire.Capacity
            && snapshotRunes[0] != snapshotRunes[1]
            && snapshotRunes[1] != snapshotRunes[2];

        var (finaleCol, finaleCore) = RuneColors(finale);
        var (leadCol, _) = RuneColors(lead);

        // 1. Curved woven magic beam from Meixu to target (starts right after 0.08s charge dim)
        var beamRoot = CreateRoot(vfxContainer, "MeixuWovenBeamVfx", startGlobal, zIndex: 23);
        Vector2 endLocal = beamRoot.ToLocal(targetGlobal);
        Vector2 dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Right;
        Vector2 normal = new(-dir.Y, dir.X);
        var addMat = CreateAdditiveMat();

        var castCircle = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.8f, pulseSpeed: 5.5f),
            Modulate = WithAlpha(finaleCol, 0f),
        };
        beamRoot.AddChild(castCircle);

        var outerLine = CreateLine(isAlternating ? 42f : 34f, MeixuVfxTextures.TaperBeamCurve, finaleCol, addMat);
        var coreLine = CreateLine(isAlternating ? 14f : 11f, MeixuVfxTextures.CoreBeamCurve, finaleCore, addMat);
        var helixLine = CreateLine(14f, MeixuVfxTextures.TaperBeamCurve, leadCol, addMat);
        beamRoot.AddChild(outerLine);
        beamRoot.AddChild(coreLine);
        beamRoot.AddChild(helixLine);

        var impRoot = new Node2D { Position = endLocal, Visible = false };
        beamRoot.AddChild(impRoot);
        var slash1 = new Sprite2D { Texture = MeixuVfxTextures.AnimeSlash, Material = addMat, Rotation = -0.42f, Modulate = WithAlpha(finaleCol, 0f) };
        var slash2 = new Sprite2D { Texture = MeixuVfxTextures.AnimeSlash, Material = addMat, Rotation = 0.72f, Modulate = WithAlpha(leadCol, 0f) };
        var impRing = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(finaleCore, 0f) };
        var impStar = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        impRoot.AddChild(slash1);
        impRoot.AddChild(slash2);
        impRoot.AddChild(impRing);
        impRoot.AddChild(impStar);

        var beamMotes = SpawnBurstMotes(
            impRoot, addMat, isAlternating ? 28 : 20,
            usePetals: finale == MeixuRune.Rose || lead == MeixuRune.Rose,
            primaryTint: finaleCol, secondaryTint: leadCol,
            speedMin: 220f, speedMax: isAlternating ? 820f : 680f);

        RegisterFx(tree, new BeamImpactFx
        {
            Root = beamRoot,
            Delay = 0.06f,
            OuterLine = outerLine,
            CoreLine = coreLine,
            HelixLine = helixLine,
            CastCircle = castCircle,
            ImpactRoot = impRoot,
            ImpactSlash1 = slash1,
            ImpactSlash2 = slash2,
            ImpactRing = impRing,
            ImpactStar = impStar,
            Motes = beamMotes,
            EndLocal = endLocal,
            Ctrl1 = endLocal * 0.25f + normal * -160f,
            Ctrl2 = endLocal * 0.75f + normal * 120f,
            Normal = normal,
            TravelDuration = 0.15f,
            WaveAmp = isAlternating ? 24f : 18f,
            SlashScaleMax = isAlternating ? 2.25f : 1.90f,
            CastScaleMax = 0.96f,
            Duration = 0.68f,
        });

        // 2. 3-phase anime climax detonation centered on target (extra cross-rift + pillar on Alternating Cadence!)
        var finRoot = CreateRoot(vfxContainer, "MeixuWovenClimax", Vector2.Zero, zIndex: 24);
        Vector2 targetLocal = finRoot.ToLocal(targetGlobal);
        var dim = CreateDimOverlay(screenSize, new Color(0.05f, 0.01f, 0.04f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(finaleCol.R * 0.40f, finaleCol.G * 0.18f, finaleCol.B * 0.32f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, WithAlpha(finaleCol, 0f));
        var seal1 = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.8f, pulseSpeed: 5.4f),
            Position = targetLocal,
            Modulate = WithAlpha(finaleCol, 0f),
        };
        var seal2 = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: -3.2f, pulseSpeed: 4.6f),
            Position = targetLocal,
            Modulate = WithAlpha(leadCol, 0f),
        };

        finRoot.AddChild(dim);
        finRoot.AddChild(vig);
        finRoot.AddChild(flash);
        finRoot.AddChild(seal2);
        finRoot.AddChild(seal1);

        Sprite2D? pillar = null;
        Line2D? riftDark = null;
        Line2D? riftGlow = null;
        Line2D? riftCore = null;
        if (isAlternating)
        {
            pillar = new Sprite2D
            {
                Texture = MeixuVfxTextures.MagicPillar,
                Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 5.4f, direction: -1.0f),
                Centered = false,
                Offset = new Vector2(-128f, -246f),
                Position = finRoot.ToLocal(ResolveGlobalFeet(targetNode!)),
                Modulate = WithAlpha(finaleCol, 0f),
            };
            riftDark = CreateLine(96f, MeixuVfxTextures.RiftCurve, DarkObsidian, null);
            riftGlow = CreateLine(68f, MeixuVfxTextures.RiftCurve, finaleCol, addMat);
            riftCore = CreateLine(22f, MeixuVfxTextures.RiftCurve, finaleCore, addMat);
            finRoot.AddChild(pillar);
            finRoot.AddChild(riftDark);
            finRoot.AddChild(riftGlow);
            finRoot.AddChild(riftCore);
        }

        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = targetLocal, Modulate = WithAlpha(finaleCore, 0f) };
        var ring1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = targetLocal, Modulate = WithAlpha(finaleCol, 0f) };
        var ring2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = targetLocal, Modulate = WithAlpha(leadCol, 0f) };
        finRoot.AddChild(star);
        finRoot.AddChild(ring1);
        finRoot.AddChild(ring2);

        RegisterFx(tree, new AnimeClimaxFx
        {
            Root = finRoot,
            DimOverlay = dim,
            Vignette = vig,
            FlashRect = flash,
            PrimarySeal = seal1,
            SecondarySeal = seal2,
            Pillar = pillar,
            RiftDark = riftDark,
            RiftGlow = riftGlow,
            RiftCore = riftCore,
            ImpactStar = star,
            ImpactRing1 = ring1,
            ImpactRing2 = ring2,
            Motes = [],
            RiftStart = targetLocal + new Vector2(-540f, 280f),
            RiftEnd = targetLocal + new Vector2(540f, -280f),
            ChargeDuration = isAlternating ? 0.11f : 0.08f,
            DimPeakAlpha = isAlternating ? 0.38f : 0.28f,
            SealScaleMax = isAlternating ? 2.20f : 1.85f,
            FlashPeakAlpha = isAlternating ? 0.36f : 0.26f,
            ShakeLevel = isAlternating ? ShakeStrength.Medium : ShakeStrength.Weak,
            Duration = isAlternating ? 0.80f : 0.70f,
        });
    }

    public static void CleanupCombat()
    {
        for (int i = Active.Count - 1; i >= 0; i--)
            Active[i].FreeNodes();
        Active.Clear();
        _roseBladeComboIdx = 0;
        _lastCastTickMsec = 0;
        _castChainStep = 0;
        UnbindTick();
        MeixuGrimoireHalo.CleanupCombat();
        MeixuGrimoireBadge.CleanupCombat();
    }

    private static Node2D EnsurePerspectiveWrapper(Sprite2D sprite, Vector2 squashScale, string wrapperName)
    {
        if (sprite.GetParent() is Node2D existing && existing.Name == wrapperName)
        {
            existing.Scale = squashScale;
            return existing;
        }
        var parent = sprite.GetParent();
        if (parent is null || !GodotObject.IsInstanceValid(parent))
            return new Node2D { Name = wrapperName, Scale = squashScale };
        int idx = sprite.GetIndex();
        var wrapper = new Node2D
        {
            Name = wrapperName,
            Position = sprite.Position,
            Scale = squashScale,
        };
        parent.AddChild(wrapper);
        parent.MoveChild(wrapper, idx);
        parent.RemoveChild(sprite);
        sprite.Position = Vector2.Zero;
        wrapper.AddChild(sprite);
        return wrapper;
    }

    // ==================== LIFECYCLE & ANCHOR HELPERS ====================

    private static void RegisterFx(SceneTree tree, ActiveFx fx)
    {
        while (Active.Count >= MaxActiveEffects)
        {
            Active[0].FreeNodes();
            Active.RemoveAt(0);
        }
        if (fx.Delay > 0f)
            fx.Root.Visible = false;
        Active.Add(fx);
        EnsureTickBound(tree);
    }

    private static void EnsureTickBound(SceneTree tree)
    {
        if (_boundTree == tree && _tickCallback is not null && GodotObject.IsInstanceValid(tree))
            return;

        UnbindTick();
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
        // Safety guard: auto-cleanup whenever combat room disappears or player exits back to main menu
        var room = NCombatRoom.Instance;
        if (_boundTree is null || !GodotObject.IsInstanceValid(_boundTree)
            || room is null || !GodotObject.IsInstanceValid(room))
        {
            CleanupCombat();
            return;
        }

        float dt = (float)Math.Clamp(_boundTree.Root.GetProcessDeltaTime(), 0.001, 0.05);
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            var fx = Active[i];
            if (!fx.IsAlive)
            {
                fx.FreeNodes();
                Active.RemoveAt(i);
                continue;
            }

            if (fx.Delay > 0f)
            {
                fx.Delay -= dt;
                if (fx.Delay > 0f)
                    continue;
                fx.Root.Visible = true;
            }

            fx.Age += dt;
            if (fx.Age >= fx.Duration)
            {
                fx.FreeNodes();
                Active.RemoveAt(i);
                continue;
            }

            fx.Step(dt);
        }

        if (Active.Count == 0)
            UnbindTick();
    }

    private static bool TryGetVfxHost(
        Creature? caster,
        Creature? target,
        out Control vfxContainer,
        out SceneTree tree,
        out NCreature casterNode,
        out NCreature? targetNode)
    {
        vfxContainer = null!;
        tree = null!;
        casterNode = null!;
        targetNode = null;

        if (caster is null || Engine.GetMainLoop() is not SceneTree sceneTree)
            return false;

        var room = NCombatRoom.Instance;
        var container = room?.CombatVfxContainer;
        if (room is null || container is null
            || !GodotObject.IsInstanceValid(room)
            || !GodotObject.IsInstanceValid(container))
        {
            return false;
        }

        var cNode = room.GetCreatureNode(caster);
        if (cNode is null || !GodotObject.IsInstanceValid(cNode))
            return false;

        if (target is not null)
        {
            var tNode = room.GetCreatureNode(target);
            if (tNode is null || !GodotObject.IsInstanceValid(tNode))
                return false;
            targetNode = tNode;
        }

        vfxContainer = container;
        tree = sceneTree;
        casterNode = cNode;
        return true;
    }

    private static Node2D CreateRoot(Control vfxContainer, string name, Vector2 globalPos, int zIndex)
    {
        _ = zIndex;
        var root = new Node2D { Name = name, ZIndex = 0 };
        vfxContainer.AddChild(root);
        if (globalPos != Vector2.Zero)
            root.GlobalPosition = globalPos;
        return root;
    }

    private static CanvasItemMaterial CreateAdditiveMat() => new()
    {
        BlendMode = CanvasItemMaterial.BlendModeEnum.Add,
    };

    private static Line2D CreateLine(float width, Curve widthCurve, Color color, CanvasItemMaterial? material) => new()
    {
        Width = width,
        WidthCurve = widthCurve,
        DefaultColor = color,
        BeginCapMode = Line2D.LineCapMode.Round,
        EndCapMode = Line2D.LineCapMode.Round,
        JointMode = Line2D.LineJointMode.Round,
        Antialiased = true,
        Material = material,
    };

    private static ColorRect CreateDimOverlay(Vector2 screenSize, Color tint) => new()
    {
        Position = Vector2.Zero,
        Size = screenSize,
        MouseFilter = Control.MouseFilterEnum.Ignore,
        Color = tint,
    };

    private static Sprite2D CreateScreenVignette(Vector2 screenSize, Color tint) => new()
    {
        Texture = MeixuVfxTextures.ScreenVignette,
        Position = screenSize * 0.5f,
        Scale = new Vector2(screenSize.X / 256f * 1.06f, screenSize.Y / 256f * 1.06f),
        Modulate = tint,
    };

    private static ColorRect CreateScreenFlash(Vector2 screenSize, CanvasItemMaterial addMat, Color color) => new()
    {
        Position = Vector2.Zero,
        Size = screenSize,
        MouseFilter = Control.MouseFilterEnum.Ignore,
        Material = addMat,
        Color = color,
    };

    private static List<Mote> SpawnBurstMotes(
        Node2D parent,
        CanvasItemMaterial addMat,
        int count,
        bool usePetals,
        Color primaryTint,
        Color secondaryTint,
        float speedMin,
        float speedMax,
        Vector2 origin = default)
    {
        var list = new List<Mote>(count);
        for (int i = 0; i < count; i++)
        {
            bool petal = usePetals && (i % 2 == 0);
            float angle = (MathF.Tau * i / Math.Max(1, count)) + NextSigned() * 0.36f;
            Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle));
            float speed = Mathf.Lerp(speedMin, speedMax, NextUnit());
            Color tint = petal ? new Color(1f, 0.92f, 0.95f, 1f) : ((i % 3 == 0) ? secondaryTint : primaryTint);

            var sp = new Sprite2D
            {
                Texture = petal ? MeixuVfxTextures.RosePetal : MeixuVfxTextures.FourPointStar,
                Material = petal ? null : addMat,
                Position = origin,
                Modulate = WithAlpha(tint, 0f),
            };
            parent.AddChild(sp);

            list.Add(new Mote
            {
                Sprite = sp,
                Pos = origin + dir * 16f,
                Vel = dir * speed,
                Gravity = petal ? 175f : 55f,
                Drag = petal ? 3.2f : 4.2f,
                Spin = ((i & 1) == 0 ? 1f : -1f) * (5f + NextUnit() * 7f),
                BaseScale = petal ? (0.44f + NextUnit() * 0.34f) : (0.36f + NextUnit() * 0.36f),
                Tint = tint,
                StreakVelocity = !petal && (i % 3 == 1),
            });
        }
        return list;
    }

    private static List<Mote> SpawnRisingMotes(
        Node2D parent,
        CanvasItemMaterial addMat,
        int count,
        bool usePetals,
        bool useDrops,
        Color primaryTint,
        Color secondaryTint)
    {
        var list = new List<Mote>(count);
        for (int i = 0; i < count; i++)
        {
            bool petal = usePetals && (i % 2 == 0);
            bool drop = !petal && useDrops && (i % 2 == 0);
            float startX = NextSigned() * 88f;
            float startY = -14f - NextUnit() * 68f;
            Color tint = petal ? new Color(1f, 0.92f, 0.95f, 1f) : ((i % 3 == 0) ? secondaryTint : primaryTint);

            var sp = new Sprite2D
            {
                Texture = petal
                    ? MeixuVfxTextures.RosePetal
                    : drop ? MeixuVfxTextures.PotionDrop : MeixuVfxTextures.FourPointStar,
                Material = petal ? null : addMat,
                Position = new Vector2(startX, startY),
                Modulate = WithAlpha(tint, 0f),
            };
            parent.AddChild(sp);

            list.Add(new Mote
            {
                Sprite = sp,
                Pos = new Vector2(startX, startY),
                Vel = new Vector2(startX * 0.50f, -(170f + NextUnit() * 240f)),
                Gravity = 0f,
                Drag = 2.0f,
                Spin = ((i & 1) == 0 ? 1f : -1f) * (3.5f + NextUnit() * 5.0f),
                BaseScale = 0.34f + NextUnit() * 0.32f,
                Tint = tint,
            });
        }
        return list;
    }

    private static void StepMotes(List<Mote> motes, float dt, float alpha)
    {
        foreach (var m in motes)
        {
            if (!GodotObject.IsInstanceValid(m.Sprite))
                continue;
            m.Vel *= MathF.Exp(-dt * m.Drag);
            m.Vel.Y += m.Gravity * dt;
            m.Pos += m.Vel * dt;
            m.Sprite.Position = m.Pos;
            if (m.StreakVelocity)
            {
                m.Sprite.Rotation = MathF.Atan2(m.Vel.Y, m.Vel.X) + MathF.PI * 0.5f;
                m.Sprite.Scale = new Vector2(m.BaseScale * 0.60f, m.BaseScale * 1.60f);
            }
            else
            {
                m.Sprite.Rotation += m.Spin * dt;
                m.Sprite.Scale = Vector2.One * (m.BaseScale * (0.72f + 0.34f * alpha));
            }
            m.Sprite.Modulate = WithAlpha(m.Tint, alpha);
        }
    }

    private static (Color Main, Color Core) RuneColors(MeixuRune rune) => rune switch
    {
        MeixuRune.Rose => (RoseColor, RoseCore),
        MeixuRune.Gleam => (GleamColor, GleamCore),
        MeixuRune.Aether => (AetherColor, AetherCore),
        _ => (GleamColor, GleamCore),
    };

    private static Vector2 ResolveGlobalAnchor(NCreature node, bool waist)
    {
        var visuals = node.Visuals;
        if (visuals is not null && GodotObject.IsInstanceValid(visuals)
            && visuals.Bounds is not null && GodotObject.IsInstanceValid(visuals.Bounds)
            && visuals.Bounds.Size.Y > 8f)
        {
            var b = visuals.Bounds;
            float cx = b.Position.X + b.Size.X * 0.5f;
            float y = b.Position.Y + b.Size.Y * (waist ? 0.54f : 0.46f);
            return visuals.ToGlobal(new Vector2(cx + (waist ? 24f : 0f), y));
        }
        return node.VfxSpawnPosition;
    }

    private static Vector2 ResolveGlobalFeet(NCreature node)
    {
        var visuals = node.Visuals;
        if (visuals is not null && GodotObject.IsInstanceValid(visuals)
            && visuals.Bounds is not null && GodotObject.IsInstanceValid(visuals.Bounds)
            && visuals.Bounds.Size.Y > 8f)
        {
            var b = visuals.Bounds;
            // Stay 12px above %Bounds bottom so ground circles never touch the HP bar below
            return visuals.ToGlobal(new Vector2(b.Position.X + b.Size.X * 0.5f, b.Position.Y + b.Size.Y - 12f));
        }
        return node.VfxSpawnPosition + new Vector2(0f, 64f);
    }

    private static Vector2 ResolveGlobalTopClearance(NCreature node)
    {
        var visuals = node.Visuals;
        if (visuals is not null && GodotObject.IsInstanceValid(visuals)
            && visuals.Bounds is not null && GodotObject.IsInstanceValid(visuals.Bounds)
            && visuals.Bounds.Size.Y > 8f)
        {
            var b = visuals.Bounds;
            return visuals.ToGlobal(new Vector2(b.Position.X + b.Size.X * 0.5f, b.Position.Y - 34f));
        }
        return node.VfxSpawnPosition + new Vector2(0f, -150f);
    }

    private static Vector2 ResolveHandGlobalCenter(Control vfxContainer, Vector2 screenSize)
    {
        var hand = NCombatRoom.Instance?.Ui?.Hand;
        if (hand is not null && GodotObject.IsInstanceValid(hand))
            return hand.GlobalPosition + new Vector2(hand.Size.X * 0.5f, hand.Size.Y * 0.42f);
        return vfxContainer.GlobalPosition + new Vector2(screenSize.X * 0.50f, screenSize.Y * 0.85f);
    }

    private static Vector2 ResolveScreenSize(Control vfxContainer, SceneTree tree)
    {
        if (vfxContainer.Size.X >= 320f && vfxContainer.Size.Y >= 200f)
            return vfxContainer.Size;
        var vr = tree.Root.GetVisibleRect().Size;
        return vr.X >= 320f ? vr : new Vector2(1920f, 1080f);
    }

    private static Vector2 EvalCubic(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float u = 1f - t;
        return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Math.Clamp(a, 0f, 1f));

    private static void TryScreenShake(ShakeStrength strength, ShakeDuration duration)
    {
        try
        {
            NGame.Instance?.ScreenShake(strength, duration, 90f);
        }
        catch
        {
            // Ignore outside live viewport
        }
    }

    private static float NextUnit()
    {
        _visualSeed ^= _visualSeed << 13;
        _visualSeed ^= _visualSeed >> 17;
        _visualSeed ^= _visualSeed << 5;
        return (_visualSeed & 0x00FFFFFFu) / 16777216f;
    }

    private static float NextSigned() => NextUnit() * 2f - 1f;
}
