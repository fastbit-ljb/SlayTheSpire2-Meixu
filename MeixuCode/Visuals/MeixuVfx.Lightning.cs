using System;
using System.Collections.Generic;
using Godot;
using Meixu.Audio;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace Meixu.Visuals;

/// <summary>
/// Deterministic multi-hop jagged lightning arc VFX engine for Meixu (玫叙).
/// Supports:
/// - Tier-1 Chain Lightning hops (enemy-to-enemy arching jagged bolts or solo vertical drop)
/// - Tier-1 Storm Conduit activation (ground perspective circle + triangulated crystal arcs)
/// - Tier-2 Astral Thunderbolt climax (3-phase indigo dim -> sky pentagram -> pillar &amp; forked bolt)
/// - Reusable BuildJaggedArc / BuildForkArc helpers shared with AetherTempest
/// Zero external textures, zero custom Godot Node subclasses, deterministic visual seed only.
/// </summary>
internal static partial class MeixuVfx
{
    private static readonly Color LightningCyan = new(0.24f, 0.76f, 1.00f, 1f);
    private static readonly Color LightningViolet = new(0.62f, 0.44f, 1.00f, 1f);
    private static readonly Color LightningCore = new(0.95f, 0.99f, 1.00f, 1f);

    private static uint HashVisual(uint x)
    {
        x ^= x >> 16;
        x *= 0x7FEB352Du;
        x ^= x >> 15;
        x *= 0x846CA68Bu;
        x ^= x >> 16;
        return x;
    }

    private static float DeterministicSigned(uint seed) =>
        ((HashVisual(seed) & 0x00FFFFFFu) / 8388608f) - 1f;

    private static Vector2[] BuildJaggedArc(
        Vector2 a,
        Vector2 b,
        int segments,
        float jitter,
        float arcLift,
        uint stepSeed)
    {
        segments = Math.Max(3, segments);
        Vector2 delta = b - a;
        float len = delta.Length();
        Vector2 perp = len > 0.001f ? new Vector2(-delta.Y / len, delta.X / len) : Vector2.Up;
        if (perp.Y > 0f && MathF.Abs(delta.X) > MathF.Abs(delta.Y) * 0.4f)
            perp = -perp;

        var pts = new Vector2[segments + 1];
        pts[0] = a;
        pts[segments] = b;
        for (int i = 1; i < segments; i++)
        {
            float t = i / (float)segments;
            float env = MathF.Sin(t * MathF.PI);
            float lateral = DeterministicSigned(stepSeed + (uint)(i * 7919)) * jitter * env;
            float lift = arcLift * env;
            pts[i] = a.Lerp(b, t) + perp * (lateral + lift);
        }
        return pts;
    }

    private static Vector2[] BuildForkArc(
        Vector2[] mainPts,
        int branchIdx,
        float branchLen,
        uint stepSeed)
    {
        if (mainPts.Length < 4)
            return [];
        int idx = Math.Clamp(branchIdx, 1, mainPts.Length - 2);
        Vector2 start = mainPts[idx];
        Vector2 tangent = mainPts[idx + 1] - mainPts[idx - 1];
        float baseAng = tangent.LengthSquared() > 0.01f ? MathF.Atan2(tangent.Y, tangent.X) : 0f;
        float side = (HashVisual(stepSeed + 31u) & 1u) == 0u ? 1f : -1f;
        float forkAng = baseAng + side * (0.48f + MathF.Abs(DeterministicSigned(stepSeed + 97u)) * 0.46f);
        Vector2 end = start + new Vector2(MathF.Cos(forkAng), MathF.Sin(forkAng)) * branchLen;
        return BuildJaggedArc(start, end, 4, jitter: branchLen * 0.22f, arcLift: 0f, stepSeed + 211u);
    }

    private sealed class ChainLightningHopFx : ActiveFx
    {
        public required Line2D OuterGlow;
        public required Line2D MidBolt;
        public required Line2D CoreBolt;
        public required Line2D Fork1;
        public required Line2D Fork2;
        public Sprite2D? CastCircle;
        public required Sprite2D HitStar;
        public required Sprite2D HitRingA;
        public required Sprite2D HitRingB;
        public required List<Mote> Motes;
        public Vector2 StartLocal;
        public Vector2 EndLocal;
        public float Jitter;
        public float ArcLift;
        public float CastScaleMax = 0.72f;
        public float HitScaleMax = 1.05f;
        public uint BaseSeed;
        private int _lastStep = -1;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 3f);
            float boltA = MeixuVfxTextures.SmoothStep(0f, 0.05f, t) * (1f - MeixuVfxTextures.SmoothStep(0.38f, 0.96f, t));
            float hitFade = 1f - MeixuVfxTextures.SmoothStep(0.28f, 1f, t);

            int flickerStep = (int)(Age / 0.032f);
            if (flickerStep != _lastStep)
            {
                _lastStep = flickerStep;
                uint stepSeed = BaseSeed + (uint)(flickerStep * 3571);
                var mainPts = BuildJaggedArc(StartLocal, EndLocal, 10, Jitter, ArcLift, stepSeed);
                OuterGlow.Points = mainPts;
                MidBolt.Points = mainPts;
                CoreBolt.Points = mainPts;
                Fork1.Points = BuildForkArc(mainPts, 3, MathF.Max(36f, Jitter * 2.1f), stepSeed + 503u);
                Fork2.Points = BuildForkArc(mainPts, 6, MathF.Max(32f, Jitter * 1.9f), stepSeed + 887u);
            }

            OuterGlow.DefaultColor = WithAlpha(OuterGlow.DefaultColor, boltA * 0.52f);
            MidBolt.DefaultColor = WithAlpha(MidBolt.DefaultColor, boltA * 0.92f);
            CoreBolt.DefaultColor = WithAlpha(CoreBolt.DefaultColor, boltA);
            Fork1.DefaultColor = WithAlpha(Fork1.DefaultColor, boltA * 0.78f);
            Fork2.DefaultColor = WithAlpha(Fork2.DefaultColor, boltA * 0.70f);

            if (CastCircle is not null && GodotObject.IsInstanceValid(CastCircle))
            {
                float castA = MeixuVfxTextures.SmoothStep(0f, 0.10f, t) * (1f - MeixuVfxTextures.SmoothStep(0.35f, 0.88f, t));
                CastCircle.Rotation += dt * 3.8f;
                CastCircle.Scale = Vector2.One * Mathf.Lerp(CastScaleMax * 0.42f, CastScaleMax, ease);
                CastCircle.Modulate = WithAlpha(CastCircle.Modulate, castA * 0.90f);
            }

            float starA = MeixuVfxTextures.SmoothStep(0f, 0.08f, t) * (1f - MeixuVfxTextures.SmoothStep(0.24f, 0.82f, t));
            HitStar.Rotation += dt * 5.2f;
            HitStar.Scale = Vector2.One * Mathf.Lerp(0.32f, HitScaleMax, ease);
            HitStar.Modulate = WithAlpha(HitStar.Modulate, starA);

            HitRingA.Scale = Vector2.One * Mathf.Lerp(0.20f, HitScaleMax * 0.95f, ease);
            HitRingA.Modulate = WithAlpha(HitRingA.Modulate, hitFade * 0.88f);
            HitRingB.Scale = Vector2.One * Mathf.Lerp(0.14f, HitScaleMax * 1.28f, ease);
            HitRingB.Modulate = WithAlpha(HitRingB.Modulate, hitFade * 0.62f);

            StepMotes(Motes, dt, hitFade);
        }
    }

    private sealed class StormConduitCastFx : ActiveFx
    {
        public required Sprite2D GroundCircle;
        private Node2D? _groundSquash;
        public required Sprite2D[] Nodes;
        public required Line2D[] Arcs;
        public required List<Mote> Motes;
        public uint BaseSeed;
        private int _lastStep = -1;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 3f);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.14f, t) * (1f - MeixuVfxTextures.SmoothStep(0.54f, 1f, t));

            _groundSquash ??= EnsurePerspectiveWrapper(GroundCircle, new Vector2(1.25f, 0.42f), "StormConduitGroundSquash");
            GroundCircle.Rotation += dt * 3.0f;
            GroundCircle.Scale = Vector2.One * Mathf.Lerp(0.42f, 1.18f, ease);
            GroundCircle.Modulate = WithAlpha(GroundCircle.Modulate, alpha * 0.92f);

            Vector2[] nodePos = new Vector2[Nodes.Length];
            for (int i = 0; i < Nodes.Length; i++)
            {
                float a = i * (MathF.Tau / Nodes.Length) + Age * 2.9f - MathF.PI * 0.5f;
                float r = Mathf.Lerp(32f, 94f, ease);
                nodePos[i] = new Vector2(MathF.Cos(a) * r, -96f + MathF.Sin(a) * r * 0.46f);
                Nodes[i].Position = nodePos[i];
                Nodes[i].Rotation += dt * 3.4f;
                Nodes[i].Scale = Vector2.One * Mathf.Lerp(0.28f, 0.72f, ease);
                Nodes[i].Modulate = WithAlpha(Nodes[i].Modulate, alpha);
            }

            int flickerStep = (int)(Age / 0.032f);
            if (flickerStep != _lastStep)
            {
                _lastStep = flickerStep;
                uint stepSeed = BaseSeed + (uint)(flickerStep * 2713);
                for (int i = 0; i < Arcs.Length; i++)
                {
                    int j = (i + 1) % nodePos.Length;
                    Arcs[i].Points = BuildJaggedArc(nodePos[i], nodePos[j], 7, 16f, 10f, stepSeed + (uint)(i * 197));
                }
            }
            for (int i = 0; i < Arcs.Length; i++)
                Arcs[i].DefaultColor = WithAlpha(Arcs[i].DefaultColor, alpha * 0.94f);

            StepMotes(Motes, dt, alpha);
        }
    }

    private sealed class AstralThunderboltClimaxFx : ActiveFx
    {
        public required ColorRect DimOverlay;
        public required Sprite2D Vignette;
        public required ColorRect Speedlines;
        public required ColorRect FlashRect;
        public required Sprite2D SkySeal;
        public required Sprite2D SkyOuter;
        private Node2D? _skySealSquash;
        private Node2D? _skyOuterSquash;
        public required Sprite2D Pillar;
        public required Sprite2D Flare;
        public required Line2D BoltOuter;
        public required Line2D BoltMid;
        public required Line2D BoltCore;
        public required Line2D[] Forks;
        public required Sprite2D HitRingA;
        public required Sprite2D HitRingB;
        public required Sprite2D HitStar;
        public required List<Mote> Motes;
        public Vector2 SkyLocal;
        public Vector2 HitLocal;
        public float ChargeDuration;
        public uint BaseSeed;
        public bool Fired;
        private int _lastStep = -1;

        public override void Step(float dt)
        {
            _skySealSquash ??= EnsurePerspectiveWrapper(SkySeal, new Vector2(1.18f, 0.36f), "ThunderSkySealSquash");
            _skyOuterSquash ??= EnsurePerspectiveWrapper(SkyOuter, new Vector2(1.18f, 0.36f), "ThunderSkyOuterSquash");

            if (Age < ChargeDuration)
            {
                float ct = Age / MathF.Max(0.01f, ChargeDuration);
                DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, ct * 0.52f);
                Vignette.Modulate = WithAlpha(Vignette.Modulate, ct * 0.88f);
                Speedlines.Color = WithAlpha(Speedlines.Color, ct * 0.78f);
                SkySeal.Rotation += dt * 6.5f;
                SkySeal.Scale = Vector2.One * Mathf.Lerp(0.55f, 2.20f, ct);
                SkySeal.Modulate = WithAlpha(SkySeal.Modulate, ct * 0.96f);
                SkyOuter.Rotation -= dt * 5.2f;
                SkyOuter.Scale = Vector2.One * Mathf.Lerp(0.75f, 2.68f, ct);
                SkyOuter.Modulate = WithAlpha(SkyOuter.Modulate, ct * 0.82f);
                return;
            }

            if (!Fired)
            {
                Fired = true;
                TryScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                MeixuAudio.PlayThunderClap(0.92f);
            }

            float impT = Math.Clamp((Age - ChargeDuration) / MathF.Max(0.28f, Duration - ChargeDuration), 0f, 1f);
            float ease = 1f - MathF.Pow(1f - impT, 3f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.42f, 1f, impT);
            float boltA = 1f - MeixuVfxTextures.SmoothStep(0.32f, 0.88f, impT);

            DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, 0.52f * (1f - MeixuVfxTextures.SmoothStep(0.22f, 0.86f, impT)));
            Vignette.Modulate = WithAlpha(Vignette.Modulate, (1f - MeixuVfxTextures.SmoothStep(0.36f, 1f, impT)) * 0.86f);
            Speedlines.Color = WithAlpha(Speedlines.Color, (1f - MeixuVfxTextures.SmoothStep(0.20f, 0.78f, impT)) * 0.90f);
            FlashRect.Color = new Color(FlashRect.Color.R, FlashRect.Color.G, FlashRect.Color.B, MathF.Exp(-MathF.Pow(impT / 0.14f, 2f)) * 0.54f);

            SkySeal.Rotation += dt * 5.0f;
            SkySeal.Scale = Vector2.One * Mathf.Lerp(2.20f, 2.85f, ease);
            SkySeal.Modulate = WithAlpha(SkySeal.Modulate, fade * 0.95f);

            SkyOuter.Rotation -= dt * 3.6f;
            SkyOuter.Scale = Vector2.One * Mathf.Lerp(2.68f, 3.30f, ease);
            SkyOuter.Modulate = WithAlpha(SkyOuter.Modulate, fade * 0.84f);

            Pillar.Scale = new Vector2(Mathf.Lerp(0.95f, 1.72f, MathF.Exp(-MathF.Pow(impT / 0.30f, 2f))), 3.7f);
            Pillar.Modulate = WithAlpha(Pillar.Modulate, fade * 0.90f);

            float flareA = MathF.Exp(-MathF.Pow(impT / 0.22f, 2f));
            Flare.Scale = new Vector2(Mathf.Lerp(1.8f, 6.2f, ease), Mathf.Lerp(1.0f, 2.6f, ease));
            Flare.Modulate = WithAlpha(Flare.Modulate, flareA);

            int flickerStep = (int)((Age - ChargeDuration) / 0.032f);
            if (flickerStep != _lastStep)
            {
                _lastStep = flickerStep;
                uint stepSeed = BaseSeed + (uint)(flickerStep * 4999);
                var mainPts = BuildJaggedArc(SkyLocal, HitLocal, 12, 34f, 0f, stepSeed);
                BoltOuter.Points = mainPts;
                BoltMid.Points = mainPts;
                BoltCore.Points = mainPts;
                for (int f = 0; f < Forks.Length; f++)
                {
                    int anchor = Math.Clamp(3 + f * 3, 2, mainPts.Length - 2);
                    Forks[f].Points = BuildForkArc(mainPts, anchor, 120f + f * 26f, stepSeed + (uint)(f * 613));
                }
            }

            BoltOuter.DefaultColor = WithAlpha(BoltOuter.DefaultColor, boltA * 0.62f);
            BoltMid.DefaultColor = WithAlpha(BoltMid.DefaultColor, boltA * 0.95f);
            BoltCore.DefaultColor = WithAlpha(BoltCore.DefaultColor, boltA);
            for (int f = 0; f < Forks.Length; f++)
                Forks[f].DefaultColor = WithAlpha(Forks[f].DefaultColor, boltA * 0.82f);

            HitStar.Rotation += dt * 4.2f;
            HitStar.Scale = Vector2.One * Mathf.Lerp(0.45f, 2.25f, ease);
            HitStar.Modulate = WithAlpha(HitStar.Modulate, boltA);

            HitRingA.Scale = Vector2.One * Mathf.Lerp(0.24f, 1.90f, ease);
            HitRingA.Modulate = WithAlpha(HitRingA.Modulate, fade * 0.92f);
            HitRingB.Scale = Vector2.One * Mathf.Lerp(0.18f, 2.65f, ease);
            HitRingB.Modulate = WithAlpha(HitRingB.Modulate, fade * 0.68f);

            StepMotes(Motes, dt, fade);
        }
    }

    // ==================== PUBLIC LIGHTNING VFX ENTRY POINTS ====================

    /// <summary>
    /// Tier-1 single hop of a multi-hop jagged lightning arc.
    /// When from == null or from == to, drops a vertical jagged bolt onto the target (single-target fallback).
    /// </summary>
    public static void PlayChainLightningHop(
        Creature? from,
        Creature? to,
        int hopIndex = 0,
        bool isInitialCast = false,
        bool highVoltage = false)
    {
        if (to is null || !TryGetVfxHost(to, null, out var vfxContainer, out var tree, out var toNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 endGlobal = ResolveGlobalAnchor(toNode, waist: false);
        bool isVerticalDrop = from is null || from == to;
        NCreature? fromNode = null;
        if (!isVerticalDrop)
        {
            var candidate = room.GetCreatureNode(from!);
            if (candidate is not null && GodotObject.IsInstanceValid(candidate))
                fromNode = candidate;
            else
                isVerticalDrop = true;
        }

        Vector2 startGlobal = isVerticalDrop
            ? endGlobal + new Vector2(NextSigned() * 45f, -340f)
            : ResolveGlobalAnchor(fromNode!, waist: isInitialCast);

        var root = CreateRoot(vfxContainer, "MeixuChainLightningHop", Vector2.Zero, zIndex: highVoltage ? 23 : 20);
        Vector2 startLocal = root.ToLocal(startGlobal);
        Vector2 endLocal = root.ToLocal(endGlobal);
        var addMat = CreateAdditiveMat();

        float wMult = highVoltage ? 1.38f : 1.0f;
        var outerGlow = CreateLine(22f * wMult, MeixuVfxTextures.CoreBeamCurve, LightningCyan, addMat);
        var midBolt = CreateLine(10f * wMult, MeixuVfxTextures.CoreBeamCurve, (hopIndex & 1) == 0 ? LightningCyan : LightningViolet, addMat);
        var coreBolt = CreateLine(4.2f * wMult, MeixuVfxTextures.CoreBeamCurve, LightningCore, addMat);
        var fork1 = CreateLine(3.2f * wMult, MeixuVfxTextures.CoreBeamCurve, LightningViolet, addMat);
        var fork2 = CreateLine(2.6f * wMult, MeixuVfxTextures.CoreBeamCurve, LightningCyan, addMat);

        root.AddChild(outerGlow);
        root.AddChild(midBolt);
        root.AddChild(coreBolt);
        root.AddChild(fork1);
        root.AddChild(fork2);

        Sprite2D? castCircle = null;
        float castScaleMax = 0.72f;
        if (isInitialCast && !isVerticalDrop)
        {
            var (chainOff, chainScale, _) = NextCastChainSlot(ground: false);
            castScaleMax = 0.72f * chainScale;
            castCircle = new Sprite2D
            {
                Texture = MeixuVfxTextures.MagicCircle,
                Material = MeixuVfxTextures.CreateArcaneCircleMaterial(4.2f, 5.8f, hopIndex * 0.41f),
                Position = startLocal + chainOff,
                Modulate = WithAlpha(LightningCyan, 0f),
            };
            root.AddChild(castCircle);
        }

        var hitStar = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = endLocal, Modulate = WithAlpha(LightningCore, 0f) };
        var hitRingA = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = endLocal, Modulate = WithAlpha(LightningCyan, 0f) };
        var hitRingB = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = endLocal, Modulate = WithAlpha(LightningViolet, 0f) };
        root.AddChild(hitRingB);
        root.AddChild(hitRingA);
        root.AddChild(hitStar);

        var motes = SpawnBurstMotes(root, addMat, 10, usePetals: false, LightningCyan, LightningViolet, 180f, 520f, endLocal);
        float dist = startLocal.DistanceTo(endLocal);
        uint seed = HashVisual((uint)(Time.GetTicksMsec() ^ (ulong)(hopIndex * 1009 + 17)) ^ _visualSeed);
        _ = NextUnit();

        MeixuAudio.PlayLightningArc(hopIndex == 0 ? 0.74f : 0.56f);

        RegisterFx(tree, new ChainLightningHopFx
        {
            Root = root,
            OuterGlow = outerGlow,
            MidBolt = midBolt,
            CoreBolt = coreBolt,
            Fork1 = fork1,
            Fork2 = fork2,
            CastCircle = castCircle,
            HitStar = hitStar,
            HitRingA = hitRingA,
            HitRingB = hitRingB,
            Motes = motes,
            StartLocal = startLocal,
            EndLocal = endLocal,
            Jitter = Math.Clamp(dist * 0.14f, 18f, 44f),
            ArcLift = isVerticalDrop ? 0f : -Math.Clamp(dist * 0.12f, 14f, 46f),
            CastScaleMax = castScaleMax,
            HitScaleMax = highVoltage ? 1.32f : 1.02f,
            BaseSeed = seed,
            Duration = highVoltage ? 0.42f : 0.34f,
        });
    }

    /// <summary>Tier-1 Storm Conduit activation: ground perspective magic circle + triangulated crystal arcs.</summary>
    public static void PlayStormConduitCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 feetGlobal = ResolveGlobalFeet(casterNode);
        var root = CreateRoot(vfxContainer, "MeixuStormConduitCast", feetGlobal, zIndex: 19);
        var addMat = CreateAdditiveMat();

        var ground = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(3.8f, 5.2f, 0.35f),
            Modulate = WithAlpha(LightningCyan, 0f),
        };
        root.AddChild(ground);

        var nodes = new Sprite2D[3];
        var arcs = new Line2D[3];
        for (int i = 0; i < 3; i++)
        {
            arcs[i] = CreateLine(4.6f, MeixuVfxTextures.CoreBeamCurve, i == 0 ? LightningCyan : LightningViolet, addMat);
            root.AddChild(arcs[i]);
            nodes[i] = new Sprite2D
            {
                Texture = MeixuVfxTextures.ConstellationNode,
                Material = addMat,
                Modulate = WithAlpha(i == 0 ? GleamCore : LightningCore, 0f),
            };
            root.AddChild(nodes[i]);
        }

        var motes = SpawnRisingMotes(root, addMat, 14, usePetals: false, useDrops: false, LightningCyan, LightningViolet);
        uint seed = HashVisual((uint)Time.GetTicksMsec() ^ _visualSeed);
        _ = NextUnit();

        MeixuAudio.PlayLightningArc(0.70f);

        RegisterFx(tree, new StormConduitCastFx
        {
            Root = root,
            GroundCircle = ground,
            Nodes = nodes,
            Arcs = arcs,
            Motes = motes,
            BaseSeed = seed,
            Duration = 0.72f,
        });
    }

    /// <summary>Tier-2 Astral Thunderbolt climax: indigo charge dim -> sky pentagram -> pillar &amp; forked main bolt.</summary>
    public static void PlayAstralThunderboltClimax(Player? player, Creature? primaryTarget, int spentArcana)
    {
        if (!TryGetVfxHost(player?.Creature, primaryTarget, out var vfxContainer, out var tree, out _, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        var root = CreateRoot(vfxContainer, "MeixuAstralThunderboltClimax", Vector2.Zero, zIndex: 25);
        Vector2 hitLocal = root.ToLocal(ResolveGlobalAnchor(targetNode!, waist: false));
        Vector2 feetLocal = root.ToLocal(ResolveGlobalFeet(targetNode!));
        Vector2 skyLocal = hitLocal + new Vector2(0f, -430f);
        var addMat = CreateAdditiveMat();

        Vector2 focusUv = new(
            Math.Clamp(hitLocal.X / MathF.Max(1f, screenSize.X), 0.16f, 0.88f),
            Math.Clamp(hitLocal.Y / MathF.Max(1f, screenSize.Y), 0.16f, 0.84f));

        var dim = CreateDimOverlay(screenSize, new Color(0.02f, 0.03f, 0.10f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.16f, 0.24f, 0.56f, 0f));
        var speedlines = new ColorRect
        {
            Position = Vector2.Zero,
            Size = screenSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = MeixuVfxTextures.CreateSpeedlineMaterial(focusUv, rayDensity: 54f, spinSpeed: 2.3f, innerClear: 0.20f),
            Color = WithAlpha(LightningCyan, 0f),
        };
        var flash = CreateScreenFlash(screenSize, addMat, new Color(0.62f, 0.90f, 1.00f, 0f));
        var skySeal = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(4.8f, 6.2f),
            Position = skyLocal,
            Modulate = WithAlpha(LightningCyan, 0f),
        };
        var skyOuter = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(-4.0f, 5.2f, 0.8f),
            Position = skyLocal,
            Modulate = WithAlpha(LightningViolet, 0f),
        };
        var flare = new Sprite2D { Texture = MeixuVfxTextures.CrossFlare, Material = addMat, Position = hitLocal, Modulate = WithAlpha(LightningCore, 0f) };
        var pillar = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 6.2f, direction: -1.0f),
            Centered = false,
            Offset = new Vector2(-128f, -246f),
            Position = feetLocal,
            Modulate = WithAlpha(LightningCyan, 0f),
        };

        var boltOuter = CreateLine(34f, MeixuVfxTextures.CoreBeamCurve, LightningCyan, addMat);
        var boltMid = CreateLine(18f, MeixuVfxTextures.CoreBeamCurve, LightningViolet, addMat);
        var boltCore = CreateLine(8f, MeixuVfxTextures.CoreBeamCurve, LightningCore, addMat);
        var forks = new Line2D[3];
        for (int f = 0; f < forks.Length; f++)
            forks[f] = CreateLine(5.5f, MeixuVfxTextures.CoreBeamCurve, f == 1 ? LightningCyan : LightningViolet, addMat);

        var hitRingB = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = hitLocal, Modulate = WithAlpha(LightningViolet, 0f) };
        var hitRingA = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = hitLocal, Modulate = WithAlpha(LightningCyan, 0f) };
        var hitStar = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = hitLocal, Modulate = WithAlpha(LightningCore, 0f) };

        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(speedlines);
        root.AddChild(flash);
        root.AddChild(pillar);
        root.AddChild(skyOuter);
        root.AddChild(skySeal);
        root.AddChild(boltOuter);
        root.AddChild(boltMid);
        root.AddChild(boltCore);
        foreach (var fk in forks)
            root.AddChild(fk);
        root.AddChild(hitRingB);
        root.AddChild(hitRingA);
        root.AddChild(hitStar);
        root.AddChild(flare);

        int moteCount = Math.Clamp(44 + spentArcana * 2, 44, 54);
        var motes = SpawnBurstMotes(root, addMat, moteCount, usePetals: false, LightningCyan, LightningViolet, 260f, 880f, hitLocal);
        AddThemeMotes(root, addMat, motes, hitLocal, LightningCyan, LightningViolet, false, false, false, true, false, false, noteCount: 8);
        uint seed = HashVisual((uint)Time.GetTicksMsec() ^ _visualSeed ^ (uint)(spentArcana * 97));
        _ = NextUnit();

        RegisterFx(tree, new AstralThunderboltClimaxFx
        {
            Root = root,
            DimOverlay = dim,
            Vignette = vig,
            Speedlines = speedlines,
            FlashRect = flash,
            SkySeal = skySeal,
            SkyOuter = skyOuter,
            Pillar = pillar,
            Flare = flare,
            BoltOuter = boltOuter,
            BoltMid = boltMid,
            BoltCore = boltCore,
            Forks = forks,
            HitRingA = hitRingA,
            HitRingB = hitRingB,
            HitStar = hitStar,
            Motes = motes,
            SkyLocal = skyLocal,
            HitLocal = hitLocal,
            ChargeDuration = 0.10f,
            BaseSeed = seed,
            Duration = 1.04f,
        });
    }
}
