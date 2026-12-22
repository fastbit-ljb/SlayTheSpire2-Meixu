using System;
using System.Collections.Generic;
using Godot;
using Meixu.Audio;
using Meixu.Mechanics;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace Meixu.Visuals;

/// <summary>
/// Batch-5 and Batch-6 dedicated VFX suite covering:
/// - 6 Batch-5 Rare cards (C76-C81)
/// - 2 Batch-5 Ancient cards (C82 CrimsonFinale, C83 AstralGrimoire)
/// - 5 Batch-5 Multiplayer-only cards (C84-C88)
/// - 8 Batch-6 Character Relics (Tier 1)
/// - 2 Batch-6 Character Potions (Tier 1)
/// Zero external assets, zero custom Godot Node subclasses, deterministic visual PRNG only.
/// </summary>
internal static partial class MeixuVfx
{
    // ==================== BATCH 5 ACTIVE FX INSTANCES ====================

    private sealed class TempestClimaxFx : ActiveFx
    {
        public required ColorRect DimOverlay;
        public required Sprite2D Vignette;
        public required ColorRect FlashRect;
        public required Sprite2D LowVortex;
        public required Sprite2D HighVortex;
        private Node2D? _lowVortexSquash;
        private Node2D? _highVortexSquash;
        public required List<Line2D> Bolts;
        public required List<Vector2> BoltStarts;
        public required List<Vector2> BoltEnds;
        public required List<float> BoltDelays;
        public required List<Sprite2D> BoltHits;
        public required List<Mote> Motes;
        public List<Vector2> EnemyLocals = [];
        public Line2D? ChainArcLine;
        public uint LightningSeed = 0xA7E17u;
        public float ChargeDuration;
        public bool Fired;

        public override void Step(float dt)
        {
            if (Age < ChargeDuration)
            {
                float ct = Age / MathF.Max(0.01f, ChargeDuration);
                DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, ct * 0.34f);
                Vignette.Modulate = WithAlpha(Vignette.Modulate, ct * 0.80f);
                _lowVortexSquash ??= EnsurePerspectiveWrapper(LowVortex, new Vector2(1f, 0.40f), "LowVortexSquash");
                LowVortex.Modulate = WithAlpha(LowVortex.Modulate, ct * 0.88f);
                LowVortex.Rotation += dt * 7.2f;
                return;
            }

            if (!Fired)
            {
                Fired = true;
                TryScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                MeixuAudio.PlayThunderClap(0.72f);
            }

            float impT = Math.Clamp((Age - ChargeDuration) / MathF.Max(0.28f, Duration - ChargeDuration), 0f, 1f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.42f, 1f, impT);
            float ease = 1f - MathF.Pow(1f - impT, 3f);

            DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, 0.34f * (1f - MeixuVfxTextures.SmoothStep(0.18f, 0.84f, impT)));
            Vignette.Modulate = WithAlpha(Vignette.Modulate, (1f - MeixuVfxTextures.SmoothStep(0.36f, 1f, impT)) * 0.82f);
            FlashRect.Color = new Color(FlashRect.Color.R, FlashRect.Color.G, FlashRect.Color.B, MathF.Exp(-MathF.Pow(impT / 0.14f, 2f)) * 0.30f);

            _lowVortexSquash ??= EnsurePerspectiveWrapper(LowVortex, new Vector2(1f, 0.40f), "LowVortexSquash");
            LowVortex.Rotation += dt * 8.4f;
            LowVortex.Scale = Vector2.One * Mathf.Lerp(1.1f, 2.25f, ease);
            LowVortex.Modulate = WithAlpha(LowVortex.Modulate, fade * 0.94f);

            _highVortexSquash ??= EnsurePerspectiveWrapper(HighVortex, new Vector2(1f, 0.40f), "HighVortexSquash");
            HighVortex.Rotation -= dt * 9.6f;
            HighVortex.Scale = Vector2.One * Mathf.Lerp(1.3f, 2.75f, ease);
            HighVortex.Modulate = WithAlpha(HighVortex.Modulate, fade * 0.90f);

            for (int i = 0; i < Bolts.Count; i++)
            {
                float bAge = (Age - ChargeDuration) - BoltDelays[i];
                if (bAge < 0f || bAge > 0.24f)
                {
                    Bolts[i].Points = [];
                    BoltHits[i].Modulate = WithAlpha(BoltHits[i].Modulate, 0f);
                    continue;
                }
                float bt = bAge / 0.24f;
                float bA = 1f - MeixuVfxTextures.SmoothStep(0.35f, 1f, bt);
                Vector2 s = BoltStarts[i];
                Vector2 e = BoltEnds[i];
                uint stepSeed = LightningSeed + (uint)(i * 919 + (int)(bAge / 0.032f) * 3571);
                Bolts[i].Points = BuildJaggedArc(s, e, 8, 28f, 0f, stepSeed);
                Bolts[i].DefaultColor = WithAlpha(Bolts[i].DefaultColor, bA);

                BoltHits[i].Scale = Vector2.One * Mathf.Lerp(0.30f, 1.38f, bt);
                BoltHits[i].Rotation += dt * 4.0f;
                BoltHits[i].Modulate = WithAlpha(BoltHits[i].Modulate, bA);
            }

            if (ChainArcLine is not null && EnemyLocals.Count >= 2)
            {
                float cAge = Age - ChargeDuration;
                float cA = MeixuVfxTextures.SmoothStep(0.04f, 0.12f, cAge) * (1f - MeixuVfxTextures.SmoothStep(0.28f, 0.62f, cAge));
                if (cA > 0.02f)
                {
                    uint stepSeed = LightningSeed + (uint)((int)(cAge / 0.032f) * 4327);
                    var chainPts = new List<Vector2>();
                    for (int eIdx = 0; eIdx < EnemyLocals.Count - 1; eIdx++)
                    {
                        var seg = BuildJaggedArc(EnemyLocals[eIdx], EnemyLocals[eIdx + 1], 7, 22f, -24f, stepSeed + (uint)(eIdx * 577));
                        for (int k = (eIdx == 0 ? 0 : 1); k < seg.Length; k++)
                            chainPts.Add(seg[k]);
                    }
                    ChainArcLine.Points = chainPts.ToArray();
                    ChainArcLine.DefaultColor = WithAlpha(LightningCyan, cA * 0.92f);
                }
                else
                {
                    ChainArcLine.Points = [];
                }
            }

            StepMotes(Motes, dt, fade);
        }
    }

    private sealed class PactCovenantFx : ActiveFx
    {
        public required ColorRect DimOverlay;
        public required Sprite2D Vignette;
        public required ColorRect FlashRect;
        public required Sprite2D CenterSeal;
        public required List<Sprite2D> AllyPillars;
        public required List<Line2D> LinkLines;
        public required List<Vector2> AllyTargets;
        public required List<Mote> Motes;
        public Vector2 OriginLocal;
        public float ChargeDuration;
        public bool Fired;

        public override void Step(float dt)
        {
            if (Age < ChargeDuration)
            {
                float ct = Age / MathF.Max(0.01f, ChargeDuration);
                DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, ct * 0.28f);
                Vignette.Modulate = WithAlpha(Vignette.Modulate, ct * 0.72f);
                CenterSeal.Rotation += dt * 4.5f;
                CenterSeal.Scale = Vector2.One * Mathf.Lerp(1.6f, 0.90f, ct);
                CenterSeal.Modulate = WithAlpha(CenterSeal.Modulate, ct * 0.94f);
                return;
            }

            if (!Fired)
            {
                Fired = true;
                TryScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
            }

            float impT = Math.Clamp((Age - ChargeDuration) / MathF.Max(0.28f, Duration - ChargeDuration), 0f, 1f);
            float ease = 1f - MathF.Pow(1f - impT, 3f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.42f, 1f, impT);

            DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, 0.28f * (1f - MeixuVfxTextures.SmoothStep(0.18f, 0.84f, impT)));
            Vignette.Modulate = WithAlpha(Vignette.Modulate, (1f - MeixuVfxTextures.SmoothStep(0.36f, 1f, impT)) * 0.76f);
            FlashRect.Color = new Color(FlashRect.Color.R, FlashRect.Color.G, FlashRect.Color.B, MathF.Exp(-MathF.Pow(impT / 0.16f, 2f)) * 0.24f);

            CenterSeal.Rotation -= dt * 2.6f;
            CenterSeal.Scale = Vector2.One * Mathf.Lerp(0.95f, 1.95f, ease);
            CenterSeal.Modulate = WithAlpha(CenterSeal.Modulate, fade * 0.92f);

            for (int i = 0; i < AllyPillars.Count; i++)
            {
                AllyPillars[i].Scale = new Vector2(Mathf.Lerp(1.15f, 0.72f, impT), Mathf.Lerp(0.90f, 2.40f, ease));
                AllyPillars[i].Modulate = WithAlpha(AllyPillars[i].Modulate, fade * 0.90f);
            }
            for (int i = 0; i < LinkLines.Count; i++)
            {
                float head = 1f - MathF.Pow(1f - Math.Clamp(impT / 0.30f, 0f, 1f), 2.2f);
                LinkLines[i].Points = [OriginLocal, OriginLocal.Lerp(AllyTargets[i], head)];
                LinkLines[i].DefaultColor = WithAlpha(LinkLines[i].DefaultColor, fade * 0.92f);
            }

            StepMotes(Motes, dt, fade);
        }
    }

    // ==================== BATCH 5: 6 RARE CARDS (C76-C81) ====================

    /// <summary>C76 蔷薇处决 (RoseExecution): Tier-2 crimson-black X execution cross-slash + debuff-scaled thorn pillar.</summary>
    public static void PlayRoseExecutionFinisher(Player? player, Creature? target, int debuffCount = 0)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out _, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        var root = CreateRoot(vfxContainer, "MeixuRoseExecutionClimax", Vector2.Zero, zIndex: 25);
        Vector2 tLocal = root.ToLocal(ResolveGlobalAnchor(targetNode!, waist: false));
        Vector2 feetLocal = root.ToLocal(ResolveGlobalFeet(targetNode!));
        var addMat = CreateAdditiveMat();
        float boost = Math.Clamp(debuffCount * 0.04f, 0f, 0.42f);

        var dim = CreateDimOverlay(screenSize, new Color(0.08f, 0.01f, 0.03f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.56f, 0.02f, 0.12f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(1.00f, 0.24f, 0.38f, 0f));
        var seal1 = new Sprite2D { Texture = MeixuVfxTextures.ThornCrown, Material = addMat, Position = tLocal, Modulate = WithAlpha(RoseColor, 0f) };
        var seal2 = new Sprite2D { Texture = MeixuVfxTextures.PentagramSeal, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(-4.0f, 5.4f), Position = tLocal, Modulate = WithAlpha(GleamColor, 0f) };
        var pillar = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 5.6f, direction: -1.0f),
            Centered = false,
            Offset = new Vector2(-128f, -246f),
            Position = feetLocal,
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var riftDark = CreateLine(102f, MeixuVfxTextures.RiftCurve, DarkObsidian, null);
        var riftGlow = CreateLine(64f, MeixuVfxTextures.RiftCurve, RoseColor, addMat);
        var riftCore = CreateLine(18f, MeixuVfxTextures.CoreBeamCurve, RoseCore, addMat);
        var xDark = CreateLine(88f, MeixuVfxTextures.RiftCurve, DarkObsidian, null);
        var xGlow = CreateLine(52f, MeixuVfxTextures.RiftCurve, GleamColor, addMat);
        var xCore = CreateLine(14f, MeixuVfxTextures.CoreBeamCurve, GleamCore, addMat);
        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = tLocal, Modulate = WithAlpha(RoseCore, 0f) };
        var ring1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = tLocal, Modulate = WithAlpha(RoseColor, 0f) };
        var ring2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = tLocal, Modulate = WithAlpha(GleamColor, 0f) };

        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);
        root.AddChild(pillar);
        root.AddChild(seal2);
        root.AddChild(seal1);
        root.AddChild(riftDark);
        root.AddChild(riftGlow);
        root.AddChild(riftCore);
        root.AddChild(xDark);
        root.AddChild(xGlow);
        root.AddChild(xCore);
        root.AddChild(ring2);
        root.AddChild(ring1);
        root.AddChild(star);

        var motes = SpawnBurstMotes(root, addMat, 30, usePetals: true, RoseColor, GleamColor, 260f, 840f, tLocal);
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
            ExtraBeamDark = xDark,
            ExtraBeamGlow = xGlow,
            ExtraBeamCore = xCore,
            ImpactStar = star,
            ImpactRing1 = ring1,
            ImpactRing2 = ring2,
            Motes = motes,
            RiftStart = tLocal + new Vector2(-480f, 260f),
            RiftEnd = tLocal + new Vector2(480f, -260f),
            BeamStart = tLocal + new Vector2(-440f, -240f),
            BeamEnd = tLocal + new Vector2(440f, 240f),
            ChargeDuration = 0.11f,
            DimPeakAlpha = MathF.Min(0.50f, 0.42f + boost * 0.20f),
            SealScaleMax = 2.45f + boost,
            FlashPeakAlpha = MathF.Min(0.48f, 0.40f + boost * 0.20f),
            ShakeLevel = ShakeStrength.Strong,
            Duration = 0.96f,
        });
        PlayRareSkyCataclysmOverlay(player, target, null, RoseColor, GleamColor, slashCount: 4, withPetals: true, noteCount: 8, withRoseLance: true, heavyShake: true);
    }

    /// <summary>C77 星界圣域 (CelestialSanctum): soaring sky crystal sanctum dome + moon + airy musical staff.</summary>
    public static void PlayCelestialSanctum(Player? player)
    {
        PlayArcanaWard(player);
        PlayMoonlitCadenceCast(player);
        PlayRareAwakeningOverdrive(player, AetherColor, GleamColor, withPetals: true, withDome: true, withMoon: true, withMusicalStaff: true, noteCount: 12);
    }

    /// <summary>C78 毒蔷圆舞 (VenomousWaltz): crimson-emerald waltz ribbons + musical staff sweeping all enemies.</summary>
    public static void PlayVenomousWaltz(Player? player, IEnumerable<Creature> targets)
    {
        PlayNightshadePetal(player, targets);
        PlayStardustTwirl(player, null);
        PlayRareSkyCataclysmOverlay(player, null, targets, VenomLime, RoseColor, slashCount: 3, withPetals: true, withVenom: true, withMusicalStaff: true, noteCount: 14, heavyShake: true);
    }

    /// <summary>C79 星光全集 (StarlightOmnibus): twin side scroll starlight ribbons & fluttering grimoire pages converging into Hand (Tier 1).</summary>
    public static void PlayStarlightOmnibus(Player? player)
    {
        PlayFamiliarDeliveryCast(player);
        PlayGrimoireBookmark(player);
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;
        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode);
        var root = CreateRoot(vfxContainer, "MeixuOmnibusPagesVfx", topGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();
        var dummyRing = new Sprite2D { Texture = MeixuVfxTextures.ConstellationNode, Material = addMat, Modulate = WithAlpha(GleamCore, 0f) };
        root.AddChild(dummyRing);
        var pages = new List<Sprite2D>(16);
        for (int i = 0; i < 16; i++)
        {
            var pg = new Sprite2D { Texture = MeixuVfxTextures.GrimoirePage, Material = addMat, Modulate = WithAlpha((i & 1) == 0 ? GleamCore : AetherColor, 0f) };
            root.AddChild(pg);
            pages.Add(pg);
        }
        RegisterFx(tree, new SelfAuraFx
        {
            Root = root,
            CircleA = dummyRing,
            OrbitSprites = pages,
            OrbitRadius = 96f,
            OrbitSpin = 3.8f,
            Motes = [],
            TargetScale = 0.62f,
            SpinSpeed = 2.0f,
            RiseHeight = 90f,
            Duration = 0.56f,
        });
        PlayRareAwakeningOverdrive(player, GleamColor, AetherColor, withPages: true, withMusicalStaff: true, noteCount: 14);
    }

    /// <summary>C80 秘流风暴 (AetherTempest): Tier-2 giant cyan vortex cyclone + staggered aether lightning bolts.</summary>
    public static void PlayAetherTempestFinisher(Player? player, IEnumerable<Creature> targets, int arcanaCount = 3)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        var nodes = new List<NCreature>();
        Vector2 sum = Vector2.Zero;
        foreach (var e in targets)
        {
            if (!e.IsAlive) continue;
            var n = room.GetCreatureNode(e);
            if (n is null || !GodotObject.IsInstanceValid(n)) continue;
            nodes.Add(n);
            sum += ResolveGlobalAnchor(n, waist: false);
        }
        Vector2 centerGlobal = nodes.Count > 0 ? sum / nodes.Count : vfxContainer.GlobalPosition + new Vector2(screenSize.X * 0.70f, screenSize.Y * 0.50f);

        var root = CreateRoot(vfxContainer, "MeixuAetherTempestClimax", Vector2.Zero, zIndex: 25);
        Vector2 cLocal = root.ToLocal(centerGlobal);
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.02f, 0.04f, 0.09f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.10f, 0.28f, 0.52f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(0.46f, 0.88f, 1.00f, 0f));
        var low = new Sprite2D { Texture = MeixuVfxTextures.CycloneVortex, Material = MeixuVfxTextures.CreateVortexSwirlMaterial(AetherColor, 6.2f, 4.8f), Position = cLocal + new Vector2(0f, 64f), Modulate = WithAlpha(AetherColor, 0f) };
        var high = new Sprite2D { Texture = MeixuVfxTextures.CycloneVortex, Material = MeixuVfxTextures.CreateVortexSwirlMaterial(GleamColor, -6.8f, 4.4f, 0.8f), Position = cLocal + new Vector2(0f, -96f), Modulate = WithAlpha(AetherCore, 0f) };
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);
        root.AddChild(low);
        root.AddChild(high);

        int boltCount = Math.Clamp(2 + arcanaCount, 3, 7);
        var bolts = new List<Line2D>(boltCount);
        var starts = new List<Vector2>(boltCount);
        var ends = new List<Vector2>(boltCount);
        var delays = new List<float>(boltCount);
        var hits = new List<Sprite2D>(boltCount);
        for (int i = 0; i < boltCount; i++)
        {
            Vector2 ePt = nodes.Count > 0
                ? root.ToLocal(ResolveGlobalAnchor(nodes[i % nodes.Count], waist: false))
                : cLocal + new Vector2(NextSigned() * 140f, NextSigned() * 50f);
            Vector2 sPt = ePt + new Vector2(NextSigned() * 90f, -440f);
            var ln = CreateLine(14f, MeixuVfxTextures.CoreBeamCurve, i % 2 == 0 ? AetherCore : GleamColor, addMat);
            var hit = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = ePt, Modulate = WithAlpha(AetherCore, 0f) };
            root.AddChild(ln);
            root.AddChild(hit);
            bolts.Add(ln);
            starts.Add(sPt);
            ends.Add(ePt);
            delays.Add(i * 0.065f);
            hits.Add(hit);
        }

        var enemyLocals = new List<Vector2>(nodes.Count);
        foreach (var n in nodes)
            enemyLocals.Add(root.ToLocal(ResolveGlobalAnchor(n, waist: false)));
        Line2D? chainArcLine = null;
        if (enemyLocals.Count >= 2)
        {
            chainArcLine = CreateLine(9f, MeixuVfxTextures.CoreBeamCurve, LightningCyan, addMat);
            root.AddChild(chainArcLine);
        }

        var motes = SpawnBurstMotes(root, addMat, 28, usePetals: false, AetherColor, GleamColor, 240f, 780f, cLocal);
        uint tSeed = HashVisual((uint)Time.GetTicksMsec() ^ _visualSeed);
        _ = NextUnit();
        RegisterFx(tree, new TempestClimaxFx
        {
            Root = root,
            DimOverlay = dim,
            Vignette = vig,
            FlashRect = flash,
            LowVortex = low,
            HighVortex = high,
            Bolts = bolts,
            BoltStarts = starts,
            BoltEnds = ends,
            BoltDelays = delays,
            BoltHits = hits,
            Motes = motes,
            EnemyLocals = enemyLocals,
            ChainArcLine = chainArcLine,
            LightningSeed = tSeed,
            ChargeDuration = 0.10f,
            Duration = 0.96f,
        });
        PlayRareSkyCataclysmOverlay(player, null, targets, LightningCyan, GleamColor, slashCount: 2, withPetals: false, withShards: true, noteCount: 8, heavyShake: true, playBloomSfx: false);
    }

    /// <summary>C81 彗星扫帚 (BroomstickComet): grand golden-crimson comet crash across all enemies.</summary>
    public static void PlayBroomstickComet(Player? player, IEnumerable<Creature> targets, bool zeroCostBoosted = false)
    {
        PlayBroomstickSweep(player, targets);
        PlayRareSkyCataclysmOverlay(player, null, targets, GleamColor, RoseColor, slashCount: 3, withPetals: true, withShards: true, noteCount: 10, heavyShake: true);
        if (zeroCostBoosted)
            PlayStarlightParry(player);
    }

    // ==================== BATCH 5: 2 ANCIENT CARDS (C82-C83) ====================

    /// <summary>C82 绯红终章 (CrimsonFinale): crimson stained-glass rose halo + finale musical staff + 4 slashes.</summary>
    public static void PlayCrimsonFinaleFinisher(Player? player, Creature? target, bool compiledWoven = false)
    {
        PlayAnimeFinisher(player, target, MagicElement.Rose, aoe: false);
        PlayRareSkyCataclysmOverlay(player, target, null, RoseColor, GleamColor, slashCount: 4, withPetals: true, withBlades: true, withMusicalStaff: true, noteCount: 16, heavyShake: true);
        if (compiledWoven)
            PlayStardustTwirl(player, null);
    }

    /// <summary>C83a 星穹魔典 (AstralGrimoire cast): restrained Tier-2 celestial awakening star-map bloom.</summary>
    public static void PlayAstralGrimoireCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        var root = CreateRoot(vfxContainer, "MeixuAstralGrimoireAwaken", Vector2.Zero, zIndex: 24);
        Vector2 cLocal = root.ToLocal(ResolveGlobalAnchor(casterNode, waist: false));
        Vector2 feetLocal = root.ToLocal(ResolveGlobalFeet(casterNode));
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.03f, 0.02f, 0.08f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.24f, 0.14f, 0.44f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(0.84f, 0.90f, 1.00f, 0f));
        var seal1 = new Sprite2D { Texture = MeixuVfxTextures.PentagramSeal, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(4.2f, 5.6f), Position = cLocal, Modulate = WithAlpha(GleamColor, 0f) };
        var seal2 = new Sprite2D { Texture = MeixuVfxTextures.MagicCircle, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(-3.4f, 4.8f, 0.4f), Position = cLocal, Modulate = WithAlpha(AetherColor, 0f) };
        var pillar = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 4.4f, direction: 1.0f),
            Centered = false,
            Offset = new Vector2(-128f, -246f),
            Position = feetLocal,
            Modulate = WithAlpha(AetherColor, 0f),
        };
        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = cLocal, Modulate = WithAlpha(GleamCore, 0f) };
        var r1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = cLocal, Modulate = WithAlpha(RoseColor, 0f) };
        var r2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = cLocal, Modulate = WithAlpha(AetherColor, 0f) };

        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);
        root.AddChild(pillar);
        root.AddChild(seal2);
        root.AddChild(seal1);
        root.AddChild(r2);
        root.AddChild(r1);
        root.AddChild(star);

        var motes = SpawnBurstMotes(root, addMat, 22, usePetals: true, GleamColor, AetherColor, 200f, 680f, cLocal);
        for (int p = 0; p < 6; p++)
        {
            var pg = new Sprite2D { Texture = MeixuVfxTextures.GrimoirePage, Material = addMat, Position = cLocal, Modulate = WithAlpha(GleamCore, 0f) };
            root.AddChild(pg);
            float a = p * (MathF.Tau / 6f);
            motes.Add(new Mote { Sprite = pg, Pos = cLocal, Vel = new Vector2(MathF.Cos(a) * 320f, MathF.Sin(a) * 240f - 50f), Drag = 2.8f, Spin = (p & 1) == 0 ? 4.2f : -4.2f, BaseScale = 0.52f, Tint = (p & 1) == 0 ? GleamCore : AetherColor });
        }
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
            ImpactRing1 = r1,
            ImpactRing2 = r2,
            Motes = motes,
            ChargeDuration = 0.09f,
            DimPeakAlpha = 0.28f,
            SealScaleMax = 2.00f,
            FlashPeakAlpha = 0.24f,
            ShakeLevel = ShakeStrength.Strong,
            Duration = 0.92f,
        });
        PlayRareAwakeningOverdrive(player, AetherColor, GleamColor, withPages: true, withShards: true, withMusicalStaff: true, noteCount: 16, orbitTex: MeixuVfxTextures.RuneOrb, orbitCount: 3);
    }

    /// <summary>C83b 星穹魔典 (AstralGrimoire proc): gentle auto-inscription rune sparkle into overhead halo (Tier 1).</summary>
    public static void PlayAstralGrimoireProc(Player? player, MeixuRune inscribedRune) =>
        PlayRuneInscribe(player, inscribedRune);

    // ==================== BATCH 5: 5 MULTIPLAYER CARDS (C84-C88) ====================

    /// <summary>C84 星光穹顶 (StarlightCanopy): crystal ward canopy over every living ally (Tier 1).</summary>
    public static void PlayStarlightCanopy(Player? caster, IEnumerable<Creature> allies, bool grantsBlur = false)
    {
        if (!TryGetVfxHost(caster?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;
        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        var addMat = CreateAdditiveMat();

        foreach (var ally in allies)
        {
            if (!ally.IsAlive) continue;
            var node = room.GetCreatureNode(ally);
            if (node is null || !GodotObject.IsInstanceValid(node)) continue;
            Vector2 cGlobal = ResolveGlobalAnchor(node, waist: false);
            var root = CreateRoot(vfxContainer, "MeixuStarlightCanopyVfx", cGlobal, zIndex: 19);

            var dome = new Sprite2D
            {
                Texture = MeixuVfxTextures.CrystalWard,
                Material = MeixuVfxTextures.CreateShieldFlowMaterial(grantsBlur ? AetherColor : GleamColor, 2.4f),
                Modulate = WithAlpha(GleamColor, 0f),
            };
            var halo = new Sprite2D
            {
                Texture = MeixuVfxTextures.MagicCircle,
                Material = MeixuVfxTextures.CreateArcaneCircleMaterial(2.4f, 3.8f),
                Position = root.ToLocal(ResolveGlobalFeet(node)),
                Modulate = WithAlpha(AetherColor, 0f),
            };
            root.AddChild(halo);
            root.AddChild(dome);

            var motes = SpawnRisingMotes(root, addMat, 8, usePetals: false, useDrops: false, GleamColor, AetherColor);
            RegisterFx(tree, new WardEmblemFx
            {
                Root = root,
                Emblem = dome,
                HaloRing = halo,
                SideSparkL = null,
                SideSparkR = null,
                OrbitArcA = null,
                OrbitArcB = null,
                Motes = motes,
                BaseScale = 0.96f,
                IsEmblemFlat = false,
                Duration = 0.56f,
            });
        }
    }

    /// <summary>C85 共享魔导书 (SharedGrimoire): cyan-gold knowledge ribbons linking Meixu to every ally (Tier 1).</summary>
    public static void PlaySharedGrimoire(Player? caster, IEnumerable<Creature> allies)
    {
        foreach (var ally in allies)
        {
            if (ally is null || !ally.IsAlive) continue;
            PlayAllyBlessing(caster, ally, MagicElement.Aether);
        }
    }

    /// <summary>C86 蔷薇战旗 (RoseBanner): crimson war-banner shockwave shattering artifacts &amp; dusting debuffs on enemies (Tier 1).</summary>
    public static void PlayRoseBanner(Player? caster, IEnumerable<Creature> enemies) =>
        PlayElementalNova(caster, enemies, MagicElement.Rose);

    /// <summary>C87 使魔大合唱 (ChorusOfFamiliars): joyful chorus musical staff, treble clefs &amp; 18-note fireworks.</summary>
    public static void PlayChorusOfFamiliars(Player? caster, IEnumerable<Creature> allies, int debuffedEnemyCount = 1)
    {
        PlayFamiliarSymphonyCast(caster);
        int i = 0;
        foreach (var ally in allies)
        {
            if (ally is null || !ally.IsAlive) continue;
            PlayAllyBlessing(caster, ally, MagicElement.Starlight);
            if (++i >= Math.Clamp(debuffedEnemyCount + 2, 2, 5))
                break;
        }
    }

    /// <summary>C88 绯红契约 (CrimsonPact): restrained Tier-2 crimson-gold covenant seal &amp; pillars blessing all allies.</summary>
    public static void PlayCrimsonPactFinisher(Player? caster, IEnumerable<Creature> allies)
    {
        if (!TryGetVfxHost(caster?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        var root = CreateRoot(vfxContainer, "MeixuCrimsonPactClimax", Vector2.Zero, zIndex: 24);
        Vector2 originLocal = root.ToLocal(ResolveGlobalAnchor(casterNode, waist: false));
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.06f, 0.02f, 0.04f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.42f, 0.10f, 0.20f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(1.00f, 0.78f, 0.56f, 0f));
        var centerSeal = new Sprite2D { Texture = MeixuVfxTextures.PentagramSeal, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(3.4f, 4.8f), Position = originLocal, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);
        root.AddChild(centerSeal);

        var pillars = new List<Sprite2D>();
        var lines = new List<Line2D>();
        var targetsLocal = new List<Vector2>();
        var motes = new List<Mote>();

        foreach (var ally in allies)
        {
            if (!ally.IsAlive) continue;
            var node = room.GetCreatureNode(ally);
            if (node is null || !GodotObject.IsInstanceValid(node)) continue;
            Vector2 cPt = root.ToLocal(ResolveGlobalAnchor(node, waist: false));
            Vector2 fPt = root.ToLocal(ResolveGlobalFeet(node));

            var pillar = new Sprite2D
            {
                Texture = MeixuVfxTextures.MagicPillar,
                Material = MeixuVfxTextures.CreatePillarFlowMaterial(4.2f, 1.0f),
                Centered = false,
                Offset = new Vector2(-128f, -246f),
                Position = fPt,
                Modulate = WithAlpha(RoseColor, 0f),
            };
            var ln = CreateLine(12f, MeixuVfxTextures.CoreBeamCurve, GleamColor, addMat);
            root.AddChild(pillar);
            root.AddChild(ln);
            pillars.Add(pillar);
            lines.Add(ln);
            targetsLocal.Add(cPt);
            motes.AddRange(SpawnBurstMotes(root, addMat, 10, true, RoseColor, GleamColor, 140f, 440f, cPt));
        }

        RegisterFx(tree, new PactCovenantFx
        {
            Root = root,
            DimOverlay = dim,
            Vignette = vig,
            FlashRect = flash,
            CenterSeal = centerSeal,
            AllyPillars = pillars,
            LinkLines = lines,
            AllyTargets = targetsLocal,
            Motes = motes,
            OriginLocal = originLocal,
            ChargeDuration = 0.09f,
            Duration = 0.92f,
        });
        PlayRareAwakeningOverdrive(player: caster, primary: RoseColor, accent: GleamColor, withPetals: true, withCrown: true, withMusicalStaff: true, noteCount: 12);
    }

    // ==================== BATCH 6: 8 CHARACTER RELICS (TIER 1) ====================

    public static void PlayRelicStarlightSatchel(Player? player) =>
        PlayRelicPulse(player, MagicElement.Starlight);

    public static void PlayRelicRoseWaxSeal(Player? player, IEnumerable<Creature>? enemies = null)
    {
        PlayRelicPulse(player, MagicElement.Rose);
        if (enemies is not null)
            PlayBloomingVenomProc(enemies);
    }

    public static void PlayRelicSilverQuill(Player? player) =>
        PlayRelicPulse(player, MagicElement.Aether);

    public static void PlayRelicThornBrooch(Player? player) =>
        PlayRelicPulse(player, MagicElement.Rose);

    public static void PlayRelicVenomVialPendant(Player? player, IEnumerable<Creature> enemies)
    {
        PlayRelicPulse(player, MagicElement.Venom);
        PlayBloomingVenomProc(enemies);
    }

    public static void PlayRelicPrismAstrolabe(Player? player, Creature? target = null)
    {
        PlayRelicPulse(player, MagicElement.Prism);
        if (target is not null)
            PlayElementalBolt(player, target, MagicElement.Prism, heavy: false);
    }

    public static void PlayRelicCrimsonDiadem(Player? player) =>
        PlayRelicPulse(player, MagicElement.Gleam);

    public static void PlayRelicWitchsCatBell(Player? player, IEnumerable<Creature> enemies)
    {
        PlayRelicPulse(player, MagicElement.Starlight);
        PlayElementalNova(player, enemies, MagicElement.Starlight);
    }

    // ==================== BATCH 6: 2 CHARACTER POTIONS (TIER 1) ====================

    /// <summary>P2 毒蔷甘露 (VenomRoseElixir): crimson-lime toxic rose wave splashed across all enemies (Tier 1).</summary>
    public static void PlayPotionVenomRoseElixir(Player? player, IEnumerable<Creature> enemies)
    {
        PlayPotionSplash(player, null, MagicElement.Venom);
        PlayBloomingVenomCast(player, enemies);
    }

    /// <summary>P3 秘能圣饮 (GrandArcanaDraught): ascending gold-cyan full-arcana pillar + tri-rune burst (Tier 1).</summary>
    public static void PlayPotionGrandArcanaDraught(Player? player)
    {
        PlayArcanaAscensionCast(player);
        PlayPotionSplash(player, null, MagicElement.Prism);
    }
}
