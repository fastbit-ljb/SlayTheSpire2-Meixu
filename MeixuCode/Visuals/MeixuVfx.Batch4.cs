using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace Meixu.Visuals;

/// <summary>
/// Batch-4 dedicated VFX suite for all 16 Rare cards (C60-C75) and 5 Rare powers (Cast + Proc),
/// matched strictly to DESIGN_TABLE.md.
/// - Tier 2 (3-phase anime climax with brief charge dim + moderate ScreenShake):
///   RoseApocalypse (C65), SupernovaGrimoire (C66), CrimsonCataclysm (C68), PlagueRose (C70), PrismRift (C74).
/// - Tier 1 (refined high-craft rare presentation, zero shake, zero dim):
///   all 5 Rare powers and C67, C69, C71, C72, C73, C75.
/// Zero external assets, zero custom Godot Node subclasses, deterministic visual PRNG only.
/// </summary>
internal static partial class MeixuVfx
{
    // ==================== BATCH 4 ACTIVE FX INSTANCES ====================

    private sealed class SupernovaClimaxFx : ActiveFx
    {
        public required ColorRect DimOverlay;
        public required Sprite2D Vignette;
        public required ColorRect FlashRect;
        public required Sprite2D CoreSeal;
        public required Sprite2D SupernovaStar;
        public required Sprite2D ShockOuter;
        public required Sprite2D ShockInner;
        public required List<Line2D> SplashRays;
        public required List<Vector2> SplashTargets;
        public required List<Sprite2D> SplashHits;
        public required List<Mote> Motes;
        public Vector2 OriginLocal;
        public float ChargeDuration;
        public bool Detonated;

        public override void Step(float dt)
        {
            if (Age < ChargeDuration)
            {
                float ct = Age / MathF.Max(0.01f, ChargeDuration);
                DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, ct * 0.38f);
                Vignette.Modulate = WithAlpha(Vignette.Modulate, ct * 0.84f);
                CoreSeal.Rotation += dt * 6.0f;
                CoreSeal.Scale = Vector2.One * Mathf.Lerp(1.85f, 0.32f, ct * ct);
                CoreSeal.Modulate = WithAlpha(CoreSeal.Modulate, ct * 0.96f);
                return;
            }

            if (!Detonated)
            {
                Detonated = true;
                TryScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
            }

            float impAge = Age - ChargeDuration;
            float impLife = MathF.Max(0.28f, Duration - ChargeDuration);
            float impT = Math.Clamp(impAge / impLife, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - impT, 3f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.38f, 1f, impT);

            DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, 0.38f * (1f - MeixuVfxTextures.SmoothStep(0.14f, 0.82f, impT)));
            Vignette.Modulate = WithAlpha(Vignette.Modulate, (1f - MeixuVfxTextures.SmoothStep(0.36f, 1f, impT)) * 0.86f);
            FlashRect.Color = new Color(FlashRect.Color.R, FlashRect.Color.G, FlashRect.Color.B, MathF.Exp(-MathF.Pow(impT / 0.13f, 2f)) * 0.38f);

            CoreSeal.Rotation -= dt * 3.8f;
            CoreSeal.Scale = Vector2.One * Mathf.Lerp(0.45f, 2.35f, ease);
            CoreSeal.Modulate = WithAlpha(CoreSeal.Modulate, fade * 0.92f);

            SupernovaStar.Scale = Vector2.One * Mathf.Lerp(0.50f, 3.15f, ease);
            SupernovaStar.Rotation += dt * 2.2f;
            SupernovaStar.Modulate = WithAlpha(SupernovaStar.Modulate, MeixuVfxTextures.SmoothStep(0f, 0.06f, impT) * (1f - MeixuVfxTextures.SmoothStep(0.32f, 0.92f, impT)));

            ShockInner.Scale = Vector2.One * Mathf.Lerp(0.30f, 2.90f, ease);
            ShockInner.Modulate = WithAlpha(ShockInner.Modulate, fade * 0.96f);

            float oT = Math.Clamp((impT - 0.08f) / 0.92f, 0f, 1f);
            ShockOuter.Scale = Vector2.One * Mathf.Lerp(0.36f, 3.80f, 1f - MathF.Pow(1f - oT, 3f));
            ShockOuter.Modulate = WithAlpha(ShockOuter.Modulate, oT > 0f ? (1f - MeixuVfxTextures.SmoothStep(0.28f, 1f, oT)) * 0.88f : 0f);

            float rayHead = 1f - MathF.Pow(1f - Math.Clamp(impT / 0.24f, 0f, 1f), 2.4f);
            float rayTail = MeixuVfxTextures.SmoothStep(0.32f, 0.92f, impT);
            float rayA = MeixuVfxTextures.SmoothStep(0f, 0.08f, impT) * (1f - MeixuVfxTextures.SmoothStep(0.44f, 1f, impT));
            for (int i = 0; i < SplashRays.Count; i++)
            {
                if (rayHead > rayTail + 0.01f && rayA > 0.01f)
                {
                    SplashRays[i].Points = [OriginLocal.Lerp(SplashTargets[i], rayTail), OriginLocal.Lerp(SplashTargets[i], rayHead)];
                    SplashRays[i].DefaultColor = WithAlpha(SplashRays[i].DefaultColor, rayA * 0.94f);
                }
                else
                {
                    SplashRays[i].Points = [];
                }
                if (rayHead >= 0.85f)
                {
                    SplashHits[i].Scale = Vector2.One * Mathf.Lerp(0.35f, 1.50f, ease);
                    SplashHits[i].Rotation += dt * 3.0f;
                    SplashHits[i].Modulate = WithAlpha(SplashHits[i].Modulate, fade);
                }
            }

            StepMotes(Motes, dt, fade);
        }
    }

    private sealed class PlagueDetonationFx : ActiveFx
    {
        public required ColorRect DimOverlay;
        public required Sprite2D Vignette;
        public required ColorRect FlashRect;
        public required List<Sprite2D> RoseSeals;
        public required List<Sprite2D> ToxicRings;
        public required List<Sprite2D> Wisps;
        public required List<Mote> Motes;
        public float ChargeDuration;
        public bool Detonated;

        public override void Step(float dt)
        {
            if (Age < ChargeDuration)
            {
                float ct = Age / MathF.Max(0.01f, ChargeDuration);
                DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, ct * 0.32f);
                Vignette.Modulate = WithAlpha(Vignette.Modulate, ct * 0.80f);
                foreach (var seal in RoseSeals)
                {
                    seal.Rotation += dt * 5.0f;
                    seal.Scale = Vector2.One * Mathf.Lerp(1.35f, 0.72f, ct);
                    seal.Modulate = WithAlpha(seal.Modulate, ct * 0.95f);
                }
                return;
            }

            if (!Detonated)
            {
                Detonated = true;
                TryScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
            }

            float impT = Math.Clamp((Age - ChargeDuration) / MathF.Max(0.28f, Duration - ChargeDuration), 0f, 1f);
            float ease = 1f - MathF.Pow(1f - impT, 3f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.38f, 1f, impT);

            DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, 0.32f * (1f - MeixuVfxTextures.SmoothStep(0.16f, 0.82f, impT)));
            Vignette.Modulate = WithAlpha(Vignette.Modulate, (1f - MeixuVfxTextures.SmoothStep(0.36f, 1f, impT)) * 0.82f);
            FlashRect.Color = new Color(FlashRect.Color.R, FlashRect.Color.G, FlashRect.Color.B, MathF.Exp(-MathF.Pow(impT / 0.14f, 2f)) * 0.30f);

            foreach (var seal in RoseSeals)
            {
                seal.Rotation -= dt * 2.4f;
                seal.Scale = Vector2.One * Mathf.Lerp(0.76f, 1.85f, ease);
                seal.Modulate = WithAlpha(seal.Modulate, fade * 0.95f);
            }
            foreach (var ring in ToxicRings)
            {
                ring.Scale = Vector2.One * Mathf.Lerp(0.32f, 2.55f, ease);
                ring.Modulate = WithAlpha(ring.Modulate, fade * 0.96f);
            }
            foreach (var wisp in Wisps)
            {
                wisp.Scale = new Vector2(Mathf.Lerp(0.75f, 1.38f, ease), Mathf.Lerp(0.90f, 2.20f, ease));
                wisp.Modulate = WithAlpha(wisp.Modulate, fade * 0.92f);
            }

            StepMotes(Motes, dt, fade);
        }
    }

    private sealed class PrismRiftClimaxFx : ActiveFx
    {
        public required ColorRect DimOverlay;
        public required Sprite2D Vignette;
        public required ColorRect FlashRect;
        public required Line2D DarkRift;
        public required Line2D GlowRiftA;
        public required Line2D GlowRiftB;
        public required Line2D CoreRift;
        public required Sprite2D RiftStar;
        public required Sprite2D RiftRing;
        public required Vector2[] JaggedOffsets;
        public required List<Mote> Motes;
        public Vector2 StartLocal;
        public Vector2 EndLocal;
        public float ChargeDuration;
        public bool Detonated;

        public override void Step(float dt)
        {
            if (Age < ChargeDuration)
            {
                float ct = Age / MathF.Max(0.01f, ChargeDuration);
                DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, ct * 0.36f);
                Vignette.Modulate = WithAlpha(Vignette.Modulate, ct * 0.82f);
                return;
            }

            if (!Detonated)
            {
                Detonated = true;
                TryScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
            }

            float impT = Math.Clamp((Age - ChargeDuration) / MathF.Max(0.28f, Duration - ChargeDuration), 0f, 1f);
            float ease = 1f - MathF.Pow(1f - impT, 3f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.38f, 1f, impT);
            float lineA = MeixuVfxTextures.SmoothStep(0f, 0.05f, impT) * (1f - MeixuVfxTextures.SmoothStep(0.46f, 1f, impT));

            DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, 0.36f * (1f - MeixuVfxTextures.SmoothStep(0.14f, 0.80f, impT)));
            Vignette.Modulate = WithAlpha(Vignette.Modulate, (1f - MeixuVfxTextures.SmoothStep(0.36f, 1f, impT)) * 0.84f);
            FlashRect.Color = new Color(FlashRect.Color.R, FlashRect.Color.G, FlashRect.Color.B, MathF.Exp(-MathF.Pow(impT / 0.12f, 2f)) * 0.36f);

            float headS = 1f - MathF.Pow(1f - Math.Clamp(impT / 0.22f, 0f, 1f), 2.5f);
            int n = JaggedOffsets.Length;
            var pts = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float s = (i / (float)(n - 1)) * headS;
                pts[i] = StartLocal.Lerp(EndLocal, s) + JaggedOffsets[i] * MathF.Sin(s * MathF.PI);
            }

            if (lineA > 0.01f)
            {
                DarkRift.Points = pts;
                GlowRiftA.Points = pts;
                GlowRiftB.Points = pts;
                CoreRift.Points = pts;
                DarkRift.DefaultColor = WithAlpha(DarkRift.DefaultColor, lineA * 0.92f);
                GlowRiftA.DefaultColor = WithAlpha(AetherColor, lineA * 0.95f);
                GlowRiftB.DefaultColor = WithAlpha(RoseColor, lineA * 0.82f);
                CoreRift.DefaultColor = WithAlpha(GleamCore, lineA);
            }
            else
            {
                DarkRift.Points = [];
                GlowRiftA.Points = [];
                GlowRiftB.Points = [];
                CoreRift.Points = [];
            }

            RiftStar.Scale = Vector2.One * Mathf.Lerp(0.45f, 2.75f, ease);
            RiftStar.Rotation += dt * 2.4f;
            RiftStar.Modulate = WithAlpha(RiftStar.Modulate, lineA);

            RiftRing.Scale = Vector2.One * Mathf.Lerp(0.30f, 3.00f, ease);
            RiftRing.Modulate = WithAlpha(RiftRing.Modulate, fade * 0.92f);

            StepMotes(Motes, dt, fade);
        }
    }

    private sealed class ClockworkOverdriveFx : ActiveFx
    {
        public required Sprite2D OuterClock;
        public required Sprite2D InnerPentagram;
        public required Sprite2D RingPulse;
        public required Line2D[] Arcs;
        public required Color[] ArcColors;
        public required List<Mote> Motes;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 2.6f);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.12f, t) * (1f - MeixuVfxTextures.SmoothStep(0.56f, 1f, t));

            OuterClock.Rotation += dt * 6.8f;
            OuterClock.Scale = Vector2.One * Mathf.Lerp(0.56f, 1.38f, ease);
            OuterClock.Modulate = WithAlpha(OuterClock.Modulate, alpha * 0.92f);

            InnerPentagram.Rotation -= dt * 8.4f;
            InnerPentagram.Scale = Vector2.One * Mathf.Lerp(0.40f, 1.06f, ease);
            InnerPentagram.Modulate = WithAlpha(InnerPentagram.Modulate, alpha * 0.96f);

            RingPulse.Scale = Vector2.One * Mathf.Lerp(0.35f, 1.85f, ease);
            RingPulse.Modulate = WithAlpha(RingPulse.Modulate, alpha * 0.85f);

            for (int i = 0; i < Arcs.Length; i++)
            {
                var pts = new Vector2[16];
                float baseAng = i * (MathF.Tau / Arcs.Length) + Age * 9.0f;
                float r = 74f + ease * 46f;
                for (int k = 0; k < 16; k++)
                {
                    float a = baseAng + (k / 15f) * 1.45f;
                    pts[k] = new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r * 0.65f);
                }
                Arcs[i].Points = pts;
                Arcs[i].DefaultColor = WithAlpha(ArcColors[i], alpha * 0.92f);
            }

            StepMotes(Motes, dt, alpha);
        }
    }

    // ==================== 5 RARE POWERS (CAST + PROC, TIER 1) ====================

    /// <summary>C60a 大魔导典 (GrandGrimoire cast): twin prism pentagram pages unfolding overhead (Tier 1).</summary>
    public static void PlayGrandGrimoireCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;
        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(0f, -18f);
        var root = CreateRoot(vfxContainer, "MeixuGrandGrimoireCastVfx", topGlobal, zIndex: 21);
        var addMat = CreateAdditiveMat();

        var r1 = new Sprite2D { Texture = MeixuVfxTextures.PentagramSeal, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(3.4f, 4.8f), Modulate = WithAlpha(GleamColor, 0f) };
        var r2 = new Sprite2D { Texture = MeixuVfxTextures.MagicCircle, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(-2.8f, 4.2f, 0.5f), Modulate = WithAlpha(AetherColor, 0f) };
        var orbL = new Sprite2D { Texture = MeixuVfxTextures.GrimoirePage, Material = addMat, Modulate = WithAlpha(RoseColor, 0f) };
        var orbR = new Sprite2D { Texture = MeixuVfxTextures.GrimoirePage, Material = addMat, Modulate = WithAlpha(AetherColor, 0f) };
        root.AddChild(r2);
        root.AddChild(r1);
        root.AddChild(orbL);
        root.AddChild(orbR);

        var motes = SpawnBurstMotes(root, addMat, 14, usePetals: true, GleamColor, AetherColor, 90f, 280f);
        for (int p = 0; p < 4; p++)
        {
            var pg = new Sprite2D { Texture = MeixuVfxTextures.GrimoirePage, Material = addMat, Modulate = WithAlpha((p & 1) == 0 ? GleamCore : AetherColor, 0f) };
            root.AddChild(pg);
            float a = -MathF.PI * 0.8f + p * 0.52f;
            motes.Add(new Mote { Sprite = pg, Pos = Vector2.Zero, Vel = new Vector2(MathF.Cos(a) * 180f, MathF.Sin(a) * 140f - 40f), Drag = 2.8f, Spin = (p & 1) == 0 ? 3.2f : -3.2f, BaseScale = 0.44f, Tint = (p & 1) == 0 ? GleamCore : AetherColor });
        }
        RegisterFx(tree, new MirageEchoFx { Root = root, Ring1 = r1, Ring2 = r2, EchoOrbL = orbL, EchoOrbR = orbR, Motes = motes, SpreadX = 94f, Duration = 0.64f });
        PlayRareAwakeningOverdrive(player, GleamColor, AetherColor, withPages: true, withMusicalStaff: true, noteCount: 14);
    }

    /// <summary>C60b 大魔导典 (GrandGrimoire proc): golden duplicate silk ribbon into Hand (Tier 1).</summary>
    public static void PlayGrandGrimoireProc(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;
        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode);
        Vector2 handGlobal = ResolveHandGlobalCenter(vfxContainer, screenSize);
        var root = CreateRoot(vfxContainer, "MeixuGrandGrimoireProcVfx", topGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var rA = CreateLine(10f, MeixuVfxTextures.CoreBeamCurve, GleamColor, addMat);
        var rB = CreateLine(6f, MeixuVfxTextures.CoreBeamCurve, RoseColor, addMat);
        var note = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(GleamCore, 0f) };
        root.AddChild(rA);
        root.AddChild(rB);
        root.AddChild(note);

        Vector2 endLocal = root.ToLocal(handGlobal);
        var motes = SpawnBurstMotes(root, addMat, 6, usePetals: false, GleamColor, AetherColor, 70f, 190f, endLocal);
        RegisterFx(tree, new RibbonNotesFx { Root = root, RibbonA = rA, RibbonB = rB, Notes = [note], Motes = motes, EndLocal = endLocal, Normal = Vector2.Right, WaveAmp = 22f, TravelDuration = 0.20f, Duration = 0.42f });
    }

    /// <summary>C61a 秘能升华 (ArcanaAscension cast): ascending cyan-white pillar + hourglass sigil (Tier 1).</summary>
    public static void PlayArcanaAscensionCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;
        MeixuVfxTextures.EnsureBuilt();
        Vector2 feetGlobal = ResolveGlobalFeet(casterNode);
        var root = CreateRoot(vfxContainer, "MeixuArcanaAscensionCastVfx", feetGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var pillar = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 4.8f, direction: 1.0f),
            Centered = false,
            Offset = new Vector2(-128f, -246f),
            Modulate = WithAlpha(AetherColor, 0f),
        };
        var hg = new Sprite2D { Texture = MeixuVfxTextures.HourglassSigil, Material = addMat, Position = new Vector2(0f, -180f), Modulate = WithAlpha(GleamCore, 0f) };
        var r1 = new Sprite2D { Texture = MeixuVfxTextures.MagicCircle, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(3.4f, 5.0f), Modulate = WithAlpha(AetherColor, 0f) };
        var r2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(pillar);
        root.AddChild(r1);
        root.AddChild(r2);
        root.AddChild(hg);

        var motes = SpawnRisingMotes(root, addMat, 16, usePetals: false, useDrops: true, AetherColor, GleamColor);
        RegisterFx(tree, new QuickSnapFx { Root = root, Star = hg, Ring1 = r1, Ring2 = r2, Motes = motes, MaxScale = 1.18f, Duration = 0.66f });
        PlayRareAwakeningOverdrive(player, AetherColor, GleamColor, withShards: true, noteCount: 8, orbitTex: MeixuVfxTextures.CrystalShard, orbitCount: 6);
    }

    /// <summary>C61b 秘能升华 (ArcanaAscension proc): crisp cyan-gold ascension sparkle (Tier 1).</summary>
    public static void PlayArcanaAscensionProc(Player? player) =>
        PlayPowerTriggerPing(player?.Creature, MagicElement.Aether);

    /// <summary>C62a 荆棘女王 (QueenOfThorns cast): grand crimson thorn crown halo with orbiting roses (Tier 1).</summary>
    public static void PlayQueenOfThornsCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;
        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuQueenOfThornsCastVfx", centerGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var crown = new Sprite2D { Texture = MeixuVfxTextures.ThornCrown, Material = addMat, Modulate = WithAlpha(RoseColor, 0f) };
        root.AddChild(crown);

        var orbiters = new List<Sprite2D>(6);
        for (int i = 0; i < 6; i++)
        {
            var sp = new Sprite2D { Texture = i % 2 == 0 ? MeixuVfxTextures.FourPointStar : MeixuVfxTextures.RosePetal, Material = i % 2 == 0 ? addMat : null, Modulate = WithAlpha(i % 2 == 0 ? GleamColor : RoseColor, 0f) };
            root.AddChild(sp);
            orbiters.Add(sp);
        }

        var motes = SpawnBurstMotes(root, addMat, 16, usePetals: true, RoseColor, GleamColor, 100f, 300f);
        RegisterFx(tree, new OrbitCrownFx { Root = root, Crown = crown, Orbiters = orbiters, Motes = motes, BaseScale = 1.24f, OrbitRadiusX = 122f, OrbitRadiusY = 112f, SpinRate = 3.2f, Duration = 0.68f });
        PlayRareAwakeningOverdrive(player, RoseColor, EmeraldThorn, withPetals: true, withCrown: true, noteCount: 8);
    }

    /// <summary>C62b 荆棘女王 (QueenOfThorns proc): crown glint + crimson thorn shot at random enemy (Tier 1).</summary>
    public static void PlayQueenOfThornsProc(Player? player, Creature? target = null)
    {
        PlayPowerTriggerPing(player?.Creature, MagicElement.Rose);
        if (target is not null)
            PlayElementalBolt(player, target, MagicElement.Rose, heavy: false);
    }

    /// <summary>C63a 剧毒盛放 (VenomousBloom cast): giant blooming toxic rose + emerald-crimson overdrive.</summary>
    public static void PlayVenomousBloomCast(Player? player)
    {
        PlayBloomingVenomCast(player);
        PlayRareAwakeningOverdrive(player, VenomLime, RoseColor, withPetals: true, withVenom: true, noteCount: 6);
    }

    /// <summary>C63b 剧毒盛放 (VenomousBloom proc): chest-anchored toxic ember tick on enemy (Tier 1).</summary>
    public static void PlayVenomousBloomProc(Creature? target) =>
        PlayBloomingVenomProc(target);

    /// <summary>C64a 使魔交响 (FamiliarSymphony cast): five-note tri-color orchestral ribbon arc + paw finale (Tier 1).</summary>
    public static void PlayFamiliarSymphonyCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;
        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(0f, -20f);
        var root = CreateRoot(vfxContainer, "MeixuFamiliarSymphonyCastVfx", topGlobal, zIndex: 21);
        var addMat = CreateAdditiveMat();

        var rA = CreateLine(14f, MeixuVfxTextures.TaperBeamCurve, GleamColor, addMat);
        var rB = CreateLine(10f, MeixuVfxTextures.TaperBeamCurve, RoseColor, addMat);
        root.AddChild(rA);
        root.AddChild(rB);

        var notes = new List<Sprite2D>(5);
        Color[] cols = [RoseColor, GleamColor, AetherColor, GleamCore, RoseCore];
        for (int i = 0; i < 5; i++)
        {
            var sp = new Sprite2D { Texture = i == 4 ? MeixuVfxTextures.FamiliarPaw : MeixuVfxTextures.MusicNote, Material = addMat, Modulate = WithAlpha(cols[i], 0f) };
            root.AddChild(sp);
            notes.Add(sp);
        }

        var motes = SpawnBurstMotes(root, addMat, 16, usePetals: true, GleamColor, RoseColor, 90f, 300f);
        RegisterFx(tree, new RibbonNotesFx { Root = root, RibbonA = rA, RibbonB = rB, Notes = notes, Motes = motes, EndLocal = new Vector2(124f, -30f), Normal = Vector2.Up, WaveAmp = 34f, TravelDuration = 0.28f, Duration = 0.66f });
        PlayRareAwakeningOverdrive(player, GleamColor, RoseColor, withMusicNotes: true, withMusicalStaff: true, noteCount: 18);
    }

    /// <summary>C64b 使魔交响 (FamiliarSymphony proc): snappy starlight beat ping (Tier 1).</summary>
    public static void PlayFamiliarSymphonyProc(Player? player) =>
        PlayPowerTriggerPing(player?.Creature, MagicElement.Starlight);

    // ==================== 5 TIER-2 RARE ANIME CLIMAX FINISHERS ====================

    /// <summary>C65 蔷薇末世 (RoseApocalypse): Tier-2 crimson apocalypse pillar + pentagram storm scaled by compileCount.</summary>
    public static void PlayRoseApocalypseFinisher(Player? player, IEnumerable<Creature> targets, int compileCount = 1)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;
        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);

        Vector2 sum = Vector2.Zero;
        int n = 0;
        foreach (var e in targets)
        {
            if (!e.IsAlive) continue;
            var node = room.GetCreatureNode(e);
            if (node is null || !GodotObject.IsInstanceValid(node)) continue;
            sum += ResolveGlobalAnchor(node, waist: false);
            n++;
        }
        Vector2 centerGlobal = n > 0 ? sum / n : vfxContainer.GlobalPosition + new Vector2(screenSize.X * 0.72f, screenSize.Y * 0.50f);
        float powerBoost = Math.Clamp(compileCount * 0.08f, 0f, 0.48f);

        var root = CreateRoot(vfxContainer, "MeixuRoseApocalypseClimax", Vector2.Zero, zIndex: 25);
        Vector2 cLocal = root.ToLocal(centerGlobal);
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.08f, 0.01f, 0.03f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.55f, 0.04f, 0.14f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(1.00f, 0.24f, 0.42f, 0f));
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);

        var seal1 = new Sprite2D { Texture = MeixuVfxTextures.PentagramSeal, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(4.2f, 6.0f), Position = cLocal, Modulate = WithAlpha(RoseColor, 0f) };
        var seal2 = new Sprite2D { Texture = MeixuVfxTextures.ThornCrown, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(-3.6f, 5.2f, 0.5f), Position = cLocal, Modulate = WithAlpha(GleamColor, 0f) };
        var pillar = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 5.8f, direction: -1.0f),
            Centered = false,
            Offset = new Vector2(-128f, -246f),
            Position = cLocal + new Vector2(0f, 120f),
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var riftDark = CreateLine(104f, MeixuVfxTextures.RiftCurve, DarkObsidian, null);
        var riftGlow = CreateLine(70f, MeixuVfxTextures.RiftCurve, RoseColor, addMat);
        var riftCore = CreateLine(22f, MeixuVfxTextures.CoreBeamCurve, GleamCore, addMat);
        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = cLocal, Modulate = WithAlpha(GleamCore, 0f) };
        var ring1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = cLocal, Modulate = WithAlpha(RoseColor, 0f) };
        var ring2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = cLocal, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(pillar);
        root.AddChild(seal2);
        root.AddChild(seal1);
        root.AddChild(riftDark);
        root.AddChild(riftGlow);
        root.AddChild(riftCore);
        root.AddChild(ring2);
        root.AddChild(ring1);
        root.AddChild(star);

        var motes = SpawnBurstMotes(root, addMat, 34, usePetals: true, RoseColor, GleamColor, 260f, 880f, cLocal);
        RegisterFx(tree, new AnimeClimaxFx
        {
            Root = root,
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
            Motes = motes,
            RiftStart = cLocal + new Vector2(-600f, 260f),
            RiftEnd = cLocal + new Vector2(600f, -260f),
            ChargeDuration = 0.12f,
            DimPeakAlpha = MathF.Min(0.52f, 0.44f + powerBoost * 0.25f),
            SealScaleMax = 2.65f + powerBoost,
            FlashPeakAlpha = MathF.Min(0.50f, 0.42f + powerBoost * 0.20f),
            ShakeLevel = ShakeStrength.Strong,
            Duration = 0.98f,
        });
        PlayRareSkyCataclysmOverlay(player, null, targets, RoseColor, GleamColor, slashCount: 4, withPetals: true, withBlades: true, withMusicalStaff: true, noteCount: 12, heavyShake: true);
    }

    /// <summary>C66 超新星书 (SupernovaGrimoire): Tier-2 imploding core -> blinding tri-color supernova + splash rays.</summary>
    public static void PlaySupernovaGrimoireFinisher(Player? player, Creature? target, IEnumerable<Creature>? splashTargets = null)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out _, out var targetNode))
            return;
        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        var root = CreateRoot(vfxContainer, "MeixuSupernovaClimax", Vector2.Zero, zIndex: 25);
        Vector2 originLocal = root.ToLocal(ResolveGlobalAnchor(targetNode!, waist: false));
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.03f, 0.02f, 0.09f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.28f, 0.10f, 0.42f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(1.00f, 0.92f, 0.78f, 0f));
        var seal = new Sprite2D { Texture = MeixuVfxTextures.PentagramSeal, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(5.0f, 6.4f), Position = originLocal, Modulate = WithAlpha(GleamColor, 0f) };
        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = originLocal, Modulate = WithAlpha(GleamCore, 0f) };
        var sIn = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = originLocal, Modulate = WithAlpha(AetherColor, 0f) };
        var sOut = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = originLocal, Modulate = WithAlpha(RoseColor, 0f) };
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);
        root.AddChild(seal);
        root.AddChild(sOut);
        root.AddChild(sIn);
        root.AddChild(star);

        var rays = new List<Line2D>();
        var targetsLocal = new List<Vector2>();
        var hits = new List<Sprite2D>();
        if (splashTargets is not null)
        {
            foreach (var e in splashTargets)
            {
                if (!e.IsAlive || e == target) continue;
                var node = room.GetCreatureNode(e);
                if (node is null || !GodotObject.IsInstanceValid(node)) continue;
                Vector2 p = root.ToLocal(ResolveGlobalAnchor(node, waist: false));
                var ray = CreateLine(18f, MeixuVfxTextures.CoreBeamCurve, AetherColor, addMat);
                var hit = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = p, Modulate = WithAlpha(RoseCore, 0f) };
                root.AddChild(ray);
                root.AddChild(hit);
                rays.Add(ray);
                targetsLocal.Add(p);
                hits.Add(hit);
            }
        }

        var motes = SpawnBurstMotes(root, addMat, 30, usePetals: true, GleamColor, AetherColor, 260f, 860f, originLocal);
        RegisterFx(tree, new SupernovaClimaxFx
        {
            Root = root,
            DimOverlay = dim,
            Vignette = vig,
            FlashRect = flash,
            CoreSeal = seal,
            SupernovaStar = star,
            ShockInner = sIn,
            ShockOuter = sOut,
            SplashRays = rays,
            SplashTargets = targetsLocal,
            SplashHits = hits,
            Motes = motes,
            OriginLocal = originLocal,
            ChargeDuration = 0.11f,
            Duration = 0.96f,
        });
        PlayRareSkyCataclysmOverlay(player, target, splashTargets, GleamColor, AetherColor, slashCount: 3, withPages: true, withShards: true, noteCount: 10, heavyShake: true);
    }

    /// <summary>C68 绯红灾变 (CrimsonCataclysm): Tier-2 X-scaled crimson + venom meteor cataclysm across all enemies.</summary>
    public static void PlayCrimsonCataclysmFinisher(Player? player, IEnumerable<Creature> targets, int xValue = 2)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        int extraSalvo = Math.Clamp(xValue, 1, 5);

        var targetNodes = new List<NCreature>();
        foreach (var e in targets)
        {
            if (!e.IsAlive) continue;
            var node = room.GetCreatureNode(e);
            if (node is not null && GodotObject.IsInstanceValid(node))
                targetNodes.Add(node);
        }

        var root = CreateRoot(vfxContainer, "MeixuCrimsonCataclysmClimax", Vector2.Zero, zIndex: 25);
        var addMat = CreateAdditiveMat();
        var dim = CreateDimOverlay(screenSize, new Color(0.06f, 0.01f, 0.03f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.42f, 0.08f, 0.14f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(0.95f, 0.35f, 0.25f, 0f));
        var skySeal = new Sprite2D { Texture = MeixuVfxTextures.PentagramSeal, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(3.8f, 5.4f), Position = new Vector2(screenSize.X * 0.68f, screenSize.Y * 0.14f), Modulate = WithAlpha(RoseColor, 0f) };
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);
        root.AddChild(skySeal);

        var bolts = new List<MeteorShowerFx.MeteorBolt>();
        var motes = new List<Mote>();
        if (targetNodes.Count == 0)
        {
            var dummyPos = new Vector2(screenSize.X * 0.72f, screenSize.Y * 0.54f);
            bolts.Add(CreateElemMeteorBolt(root, addMat, dummyPos + new Vector2(-190f, -540f), dummyPos, dummyPos + new Vector2(0f, 70f), 0f, RoseColor, VenomLime, GleamCore));
            motes.AddRange(SpawnBurstMotes(root, addMat, 24, true, RoseColor, VenomLime, 220f, 760f, dummyPos));
        }
        else
        {
            for (int r = 0; r < extraSalvo; r++)
            {
                for (int i = 0; i < targetNodes.Count; i++)
                {
                    bool toxic = ((r + i) & 1) == 1;
                    Vector2 tLocal = root.ToLocal(ResolveGlobalAnchor(targetNodes[i], waist: false));
                    Vector2 feetLocal = root.ToLocal(ResolveGlobalFeet(targetNodes[i]));
                    Vector2 skyStart = tLocal + new Vector2(-220f + NextSigned() * 90f, -560f);
                    float stagger = MathF.Min(0.38f, r * 0.08f + i * 0.04f);
                    bolts.Add(CreateElemMeteorBolt(root, addMat, skyStart, tLocal, feetLocal, stagger, toxic ? VenomLime : RoseColor, toxic ? RoseColor : GleamColor, GleamCore));
                }
            }
            foreach (var n in targetNodes)
                motes.AddRange(SpawnBurstMotes(root, addMat, 12, true, RoseColor, VenomLime, 200f, 680f, root.ToLocal(ResolveGlobalAnchor(n, waist: false))));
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
            Duration = 0.98f,
        });
        PlayRareSkyCataclysmOverlay(player, null, targets, RoseColor, VenomLime, slashCount: 3, withPetals: true, withVenom: true, noteCount: 8, withTsunamiWave: true, heavyShake: true);
    }

    /// <summary>C70 瘟疫蔷薇 (PlagueRose): Tier-2 simultaneous crimson rose seal + fluorescent venom detonation on all enemies.</summary>
    public static void PlayPlagueRoseFinisher(Player? player, IEnumerable<Creature> targets)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        var root = CreateRoot(vfxContainer, "MeixuPlagueRoseClimax", Vector2.Zero, zIndex: 25);
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.03f, 0.05f, 0.02f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.18f, 0.42f, 0.08f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(0.56f, 0.96f, 0.28f, 0f));
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);

        var seals = new List<Sprite2D>();
        var rings = new List<Sprite2D>();
        var wisps = new List<Sprite2D>();
        var motes = new List<Mote>();

        foreach (var e in targets)
        {
            if (!e.IsAlive) continue;
            var node = room.GetCreatureNode(e);
            if (node is null || !GodotObject.IsInstanceValid(node)) continue;
            Vector2 p = root.ToLocal(ResolveGlobalAnchor(node, waist: false));

            var seal = new Sprite2D { Texture = MeixuVfxTextures.ThornCrown, Material = addMat, Position = p, Modulate = WithAlpha(RoseColor, 0f) };
            var ring = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = p, Modulate = WithAlpha(VenomLime, 0f) };
            var wisp = new Sprite2D { Texture = MeixuVfxTextures.MagicPillar, Material = MeixuVfxTextures.CreateVenomWispMaterial(VenomLime, 4.4f), Position = p + new Vector2(0f, -12f), Modulate = WithAlpha(VenomEmerald, 0f) };
            root.AddChild(wisp);
            root.AddChild(seal);
            root.AddChild(ring);
            seals.Add(seal);
            rings.Add(ring);
            wisps.Add(wisp);
            motes.AddRange(SpawnBurstMotes(root, addMat, 14, true, RoseColor, VenomLime, 180f, 580f, p));
        }

        RegisterFx(tree, new PlagueDetonationFx
        {
            Root = root,
            DimOverlay = dim,
            Vignette = vig,
            FlashRect = flash,
            RoseSeals = seals,
            ToxicRings = rings,
            Wisps = wisps,
            Motes = motes,
            ChargeDuration = 0.10f,
            Duration = 0.94f,
        });
        PlayRareSkyCataclysmOverlay(player, null, targets, VenomLime, RoseColor, slashCount: 2, withPetals: true, withVenom: true, noteCount: 6, heavyShake: true);
    }

    /// <summary>C74 棱镜裂隙 (PrismRift): Tier-2 jagged white-core prism dimensional tear; if spentArcana >= 4, also unfolds CrystalWard on Meixu.</summary>
    public static void PlayPrismRiftFinisher(Player? player, Creature? target, int spentArcana = 4)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out _, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        var root = CreateRoot(vfxContainer, "MeixuPrismRiftClimax", Vector2.Zero, zIndex: 25);
        Vector2 tLocal = root.ToLocal(ResolveGlobalAnchor(targetNode!, waist: false));
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.03f, 0.02f, 0.08f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.18f, 0.24f, 0.44f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(0.84f, 0.94f, 1.00f, 0f));
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);

        var darkRift = CreateLine(96f, MeixuVfxTextures.RiftCurve, DarkObsidian, null);
        var glowA = CreateLine(60f, MeixuVfxTextures.RiftCurve, AetherColor, addMat);
        var glowB = CreateLine(42f, MeixuVfxTextures.RiftCurve, RoseColor, addMat);
        var core = CreateLine(18f, MeixuVfxTextures.CoreBeamCurve, GleamCore, addMat);
        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = tLocal, Modulate = WithAlpha(GleamCore, 0f) };
        var ring = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = tLocal, Modulate = WithAlpha(AetherColor, 0f) };
        root.AddChild(darkRift);
        root.AddChild(glowB);
        root.AddChild(glowA);
        root.AddChild(core);
        root.AddChild(ring);
        root.AddChild(star);

        var jagged = new Vector2[12];
        for (int i = 0; i < jagged.Length; i++)
            jagged[i] = new Vector2(NextSigned() * 24f, NextSigned() * 38f);

        var motes = SpawnBurstMotes(root, addMat, 28, usePetals: true, AetherColor, RoseColor, 240f, 820f, tLocal);
        RegisterFx(tree, new PrismRiftClimaxFx
        {
            Root = root,
            DimOverlay = dim,
            Vignette = vig,
            FlashRect = flash,
            DarkRift = darkRift,
            GlowRiftA = glowA,
            GlowRiftB = glowB,
            CoreRift = core,
            RiftStar = star,
            RiftRing = ring,
            JaggedOffsets = jagged,
            Motes = motes,
            StartLocal = tLocal + new Vector2(-460f, 220f),
            EndLocal = tLocal + new Vector2(460f, -220f),
            ChargeDuration = 0.10f,
            Duration = 0.94f,
        });
        PlayRareSkyCataclysmOverlay(player, target, null, AetherColor, RoseColor, slashCount: 4, withShards: true, noteCount: 8, heavyShake: true);

        if (spentArcana >= 4)
            PlayArcanaWard(player);
    }

    // ==================== 6 TIER-1 HIGH-CRAFT RARE CARDS ====================

    /// <summary>C67 星穹主权 (AstralSovereign): royal tri-rune orbiting orbs + astral dome overdrive.</summary>
    public static void PlayAstralSovereign(Player? player)
    {
        PlayArcanaWard(player);
        PlayGrimoireBookmark(player);
        PlayRareAwakeningOverdrive(player, AetherColor, GleamColor, withShards: true, withDome: true, noteCount: 8, orbitTex: MeixuVfxTextures.RuneOrb, orbitCount: 3);
    }

    /// <summary>C69 永恒棘堡 (EternalBriar): rising golden castle spire pillars + thorn crown + fortress dome.</summary>
    public static void PlayEternalBriar(Player? player)
    {
        PlayManaAegisCast(player);
        PlayCrimsonBrier(player);
        PlayRareAwakeningOverdrive(player, EmeraldThorn, GleamColor, withPetals: true, withCrown: true, withDome: true, noteCount: 8, withCastleSpires: true);
    }

    /// <summary>C71 星光幻影 (StarlightMirage): twin cyan &amp; gold mirage halos + pages + musical staff.</summary>
    public static void PlayStarlightMirage(Player? player)
    {
        PlayVerseEcho(player);
        PlayGrandGrimoireProc(player);
        PlayRareAwakeningOverdrive(player, AetherColor, GleamColor, withPages: true, withShards: true, withMusicalStaff: true, noteCount: 10, withMirageHalos: true);
    }

    /// <summary>C72a 使魔群扑 (FamiliarStampede): cheerful grand familiar stampede + rainbow notes &amp; speedlines.</summary>
    public static void PlayFamiliarStampede(Player? player, IEnumerable<Creature> hitTargets)
    {
        int i = 0;
        foreach (var target in hitTargets)
        {
            if (target is null || !target.IsAlive)
                continue;
            PlayFamiliarStampedeHit(player, target, i++);
            if (i >= 6)
                break;
        }
        PlayRareSkyCataclysmOverlay(player, null, hitTargets, GleamColor, RoseColor, slashCount: 3, withPetals: true, noteCount: 12, heavyShake: false);
        Meixu.Character.MeixuSpineVisuals.TryTriggerSpecialAnim(player, Meixu.Character.MeixuSpineVisuals.FamiliarCommandTrigger);
    }

    /// <summary>C72b 使魔群扑单次命中 (FamiliarStampedeHit): paw impact flash offset deterministically by hitIndex (Tier 1).</summary>
    public static void PlayFamiliarStampedeHit(Player? player, Creature? target, int hitIndex = 0)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out _, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 jitter = new(((hitIndex & 1) == 0 ? -1f : 1f) * 26f, -18f + (hitIndex % 3) * 18f);
        Vector2 hitGlobal = ResolveGlobalAnchor(targetNode!, waist: false) + jitter;
        var root = CreateRoot(vfxContainer, "MeixuStampedeHitVfx", hitGlobal, zIndex: 21);
        var addMat = CreateAdditiveMat();

        var paw = new Sprite2D { Texture = MeixuVfxTextures.FamiliarPaw, Material = addMat, Modulate = WithAlpha(GleamCore, 0f) };
        var r1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(RoseColor, 0f) };
        var r2 = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(r1);
        root.AddChild(r2);
        root.AddChild(paw);

        var motes = SpawnBurstMotes(root, addMat, 6, usePetals: false, GleamColor, RoseColor, 90f, 260f);
        RegisterFx(tree, new QuickSnapFx
        {
            Root = root,
            Delay = MathF.Min(0.32f, hitIndex * 0.055f),
            Star = paw,
            Ring1 = r1,
            Ring2 = r2,
            Motes = motes,
            MaxScale = 1.42f,
            Duration = 0.42f,
        });
    }

    /// <summary>C73 魔导超频 (GrimoireOverclock): rapid counter-spinning clockwork arcane circles &amp; dual energy arcs (Tier 1).</summary>
    public static void PlayGrimoireOverclock(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuGrimoireOverclockVfx", centerGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var outer = new Sprite2D { Texture = MeixuVfxTextures.MagicCircle, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(5.2f, 6.2f), Modulate = WithAlpha(AetherColor, 0f) };
        var inner = new Sprite2D { Texture = MeixuVfxTextures.PentagramSeal, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(-6.0f, 7.0f), Modulate = WithAlpha(GleamColor, 0f) };
        var pulse = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(RoseColor, 0f) };
        root.AddChild(outer);
        root.AddChild(inner);
        root.AddChild(pulse);

        Color[] cols = [RoseColor, GleamColor, AetherColor];
        var arcs = new Line2D[3];
        for (int i = 0; i < 3; i++)
        {
            var ln = CreateLine(10f, MeixuVfxTextures.CoreBeamCurve, cols[i], addMat);
            root.AddChild(ln);
            arcs[i] = ln;
        }

        var motes = SpawnBurstMotes(root, addMat, 14, usePetals: false, GleamColor, AetherColor, 140f, 400f);
        for (int p = 0; p < 5; p++)
        {
            var pg = new Sprite2D { Texture = MeixuVfxTextures.GrimoirePage, Material = addMat, Modulate = WithAlpha((p & 1) == 0 ? GleamColor : AetherColor, 0f) };
            root.AddChild(pg);
            float a = p * (MathF.Tau / 5f);
            motes.Add(new Mote { Sprite = pg, Pos = Vector2.Zero, Vel = new Vector2(MathF.Cos(a) * 260f, MathF.Sin(a) * 220f), Drag = 3.2f, Spin = (p & 1) == 0 ? 4.8f : -4.8f, BaseScale = 0.42f, Tint = (p & 1) == 0 ? GleamCore : AetherColor });
        }
        RegisterFx(tree, new ClockworkOverdriveFx
        {
            Root = root,
            OuterClock = outer,
            InnerPentagram = inner,
            RingPulse = pulse,
            Arcs = arcs,
            ArcColors = cols,
            Motes = motes,
            Duration = 0.64f,
        });
        PlayRareAwakeningOverdrive(player, GleamColor, AetherColor, withPages: true, noteCount: 10, orbitTex: MeixuVfxTextures.ClockGear, orbitCount: 3);
    }

    /// <summary>C75 暮光圆舞 (TwilightWaltz): halo inversion + giant moon + grand twilight waltz musical staff.</summary>
    public static void PlayTwilightWaltz(Player? player)
    {
        MeixuGrimoireHalo.TriggerInvertVisual(player);
        PlayMoonlitCadenceCast(player);
        PlayStardustTwirl(player, null);
        PlayRareAwakeningOverdrive(player, RoseColor, GleamColor, withPetals: true, withMoon: true, withMusicalStaff: true, noteCount: 16);
    }
}
