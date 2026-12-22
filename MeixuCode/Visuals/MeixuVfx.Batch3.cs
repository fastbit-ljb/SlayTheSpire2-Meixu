using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace Meixu.Visuals;

/// <summary>
/// Batch-3 dedicated VFX suite for all 18 Uncommon cards (C42-C59) and 4 Uncommon powers
/// matched directly to DESIGN_TABLE.md and contact_sheet_batch3_18.png / powers_batch3_qa.png.
/// Every effect in Batch 3 is Tier 1 (refined classical magic, zero screen shake, zero full-screen dim).
/// Zero external assets, zero custom Godot Node subclasses, deterministic visual PRNG only.
/// </summary>
internal static partial class MeixuVfx
{
    private static readonly Color VioletHex = new(0.72f, 0.34f, 0.96f, 1f);

    // ==================== BATCH 3 ACTIVE FX INSTANCES ====================

    private sealed class ParallelVolleyFx : ActiveFx
    {
        public required List<Line2D> OuterLines;
        public required List<Line2D> CoreLines;
        public required List<Sprite2D> Heads;
        public required List<Sprite2D> Hits;
        public required List<float> OffsetsY;
        public required List<float> Staggers;
        public required List<Mote> Motes;
        public Vector2 EndLocal;
        public float TravelDuration;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float overallFade = 1f - MeixuVfxTextures.SmoothStep(0.54f, 1f, t);

            for (int i = 0; i < OuterLines.Count; i++)
            {
                float sAge = Age - Staggers[i];
                if (sAge < 0f)
                {
                    OuterLines[i].Points = [];
                    CoreLines[i].Points = [];
                    Heads[i].Modulate = WithAlpha(Heads[i].Modulate, 0f);
                    continue;
                }

                float st = Math.Clamp(sAge / MathF.Max(0.20f, Duration - Staggers[i]), 0f, 1f);
                float headS = 1f - MathF.Pow(1f - Math.Clamp(sAge / TravelDuration, 0f, 1f), 2.3f);
                float tailS = MeixuVfxTextures.SmoothStep(0.32f, 0.92f, st);
                float lineA = MeixuVfxTextures.SmoothStep(0f, 0.08f, st) * (1f - MeixuVfxTextures.SmoothStep(0.46f, 1f, st));

                Vector2 startPt = new(-24f, OffsetsY[i]);
                Vector2 targetPt = EndLocal + new Vector2(0f, OffsetsY[i] * 0.28f);

                if (headS > tailS + 0.01f && lineA > 0.01f)
                {
                    Vector2 p0 = startPt.Lerp(targetPt, tailS);
                    Vector2 p1 = startPt.Lerp(targetPt, headS);
                    OuterLines[i].Points = [p0, p1];
                    CoreLines[i].Points = [p0, p1];
                    OuterLines[i].DefaultColor = WithAlpha(OuterLines[i].DefaultColor, lineA * 0.94f);
                    CoreLines[i].DefaultColor = WithAlpha(CoreLines[i].DefaultColor, lineA);

                    Heads[i].Position = p1;
                    Heads[i].Scale = Vector2.One * 0.42f;
                    Heads[i].Rotation = MathF.Atan2(targetPt.Y - startPt.Y, targetPt.X - startPt.X);
                    Heads[i].Modulate = WithAlpha(Heads[i].Modulate, lineA);
                }
                else
                {
                    OuterLines[i].Points = [];
                    CoreLines[i].Points = [];
                    Heads[i].Modulate = WithAlpha(Heads[i].Modulate, 0f);
                }

                if (headS >= 0.85f)
                {
                    float hT = Math.Clamp((sAge - TravelDuration * 0.82f) / 0.24f, 0f, 1f);
                    float hEase = 1f - MathF.Pow(1f - hT, 3f);
                    Hits[i].Position = targetPt;
                    Hits[i].Scale = Vector2.One * Mathf.Lerp(0.24f, 0.98f, hEase);
                    Hits[i].Rotation += dt * 3.5f;
                    Hits[i].Modulate = WithAlpha(Hits[i].Modulate, (1f - hT) * 0.94f);
                }
            }

            StepMotes(Motes, dt, overallFade);
        }
    }

    private sealed class CycloneTornadoFx : ActiveFx
    {
        public required Sprite2D LowerSwirl;
        public required Sprite2D MidSwirl;
        public required Sprite2D UpperSwirl;
        private Node2D? _lowerSwirlSquash;
        private Node2D? _midSwirlSquash;
        private Node2D? _upperSwirlSquash;
        public required List<Sprite2D> TargetHits;
        public required List<Mote> Motes;
        public Vector2 StartLocal;
        public Vector2 EndLocal;
        public float BaseScale;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float moveT = 1f - MathF.Pow(1f - Math.Clamp(t / 0.78f, 0f, 1f), 1.8f);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.12f, t) * (1f - MeixuVfxTextures.SmoothStep(0.58f, 1f, t));
            Vector2 center = StartLocal.Lerp(EndLocal, moveT);

            _lowerSwirlSquash ??= EnsurePerspectiveWrapper(LowerSwirl, new Vector2(1f, 0.40f), "LowerSwirlSquash");
            _lowerSwirlSquash.Position = center + new Vector2(0f, 34f);
            LowerSwirl.Rotation += dt * 6.4f;
            LowerSwirl.Scale = Vector2.One * (BaseScale * 0.90f);
            LowerSwirl.Modulate = WithAlpha(LowerSwirl.Modulate, alpha * 0.92f);

            _midSwirlSquash ??= EnsurePerspectiveWrapper(MidSwirl, new Vector2(1f, 0.40f), "MidSwirlSquash");
            _midSwirlSquash.Position = center + new Vector2(MathF.Sin(Age * 10f) * 14f, -44f);
            MidSwirl.Rotation -= dt * 7.6f;
            MidSwirl.Scale = Vector2.One * (BaseScale * 1.18f);
            MidSwirl.Modulate = WithAlpha(MidSwirl.Modulate, alpha * 0.95f);

            _upperSwirlSquash ??= EnsurePerspectiveWrapper(UpperSwirl, new Vector2(1f, 0.40f), "UpperSwirlSquash");
            _upperSwirlSquash.Position = center + new Vector2(-MathF.Cos(Age * 9f) * 18f, -124f);
            UpperSwirl.Rotation += dt * 8.4f;
            UpperSwirl.Scale = Vector2.One * (BaseScale * 1.46f);
            UpperSwirl.Modulate = WithAlpha(UpperSwirl.Modulate, alpha * 0.88f);

            float hitT = Math.Clamp((t - 0.18f) / 0.68f, 0f, 1f);
            float hitEase = 1f - MathF.Pow(1f - hitT, 3f);
            float hitA = hitT > 0f ? (1f - MeixuVfxTextures.SmoothStep(0.32f, 1f, hitT)) : 0f;
            foreach (var h in TargetHits)
            {
                if (!GodotObject.IsInstanceValid(h))
                    continue;
                h.Rotation += dt * 3.8f;
                h.Scale = Vector2.One * Mathf.Lerp(0.28f, 1.15f, hitEase);
                h.Modulate = WithAlpha(h.Modulate, hitA);
            }

            StepMotes(Motes, dt, alpha);
        }
    }

    private sealed class FocusLensFx : ActiveFx
    {
        public required Sprite2D Lens;
        public required Sprite2D CoreStar;
        public required Line2D RayA;
        public required Line2D RayB;
        public required Line2D RayC;
        public required List<Mote> Motes;
        public Vector2 LensOffset;
        public Vector2 FocusOffset;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - Math.Clamp(t / 0.36f, 0f, 1f), 3f);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.14f, t) * (1f - MeixuVfxTextures.SmoothStep(0.52f, 1f, t));

            Lens.Position = LensOffset + new Vector2(0f, MathF.Sin(Age * 5f) * 6f);
            Lens.Rotation += dt * 1.4f;
            Lens.Scale = Vector2.One * Mathf.Lerp(0.45f, 0.92f, ease);
            Lens.Modulate = WithAlpha(Lens.Modulate, alpha * 0.94f);

            float rayT = Math.Clamp((t - 0.12f) / 0.56f, 0f, 1f);
            float rayA = rayT > 0f ? MathF.Sin(rayT * MathF.PI) : 0f;
            RayA.Points = [Lens.Position + new Vector2(-18f, -24f), FocusOffset];
            RayB.Points = [Lens.Position, FocusOffset];
            RayC.Points = [Lens.Position + new Vector2(-14f, 24f), FocusOffset];
            RayA.DefaultColor = WithAlpha(RayA.DefaultColor, rayA * 0.88f);
            RayB.DefaultColor = WithAlpha(RayB.DefaultColor, rayA);
            RayC.DefaultColor = WithAlpha(RayC.DefaultColor, rayA * 0.88f);

            CoreStar.Position = FocusOffset;
            CoreStar.Rotation += dt * 3.6f;
            CoreStar.Scale = Vector2.One * Mathf.Lerp(0.24f, 1.08f, ease);
            CoreStar.Modulate = WithAlpha(CoreStar.Modulate, rayA);

            StepMotes(Motes, dt, alpha);
        }
    }

    private sealed class MirageEchoFx : ActiveFx
    {
        public required Sprite2D Ring1;
        public required Sprite2D Ring2;
        public required Sprite2D EchoOrbL;
        public required Sprite2D EchoOrbR;
        public required List<Mote> Motes;
        public float SpreadX;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 2.6f);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.12f, t) * (1f - MeixuVfxTextures.SmoothStep(0.46f, 1f, t));

            Ring1.Rotation += dt * 2.8f;
            Ring1.Scale = Vector2.One * Mathf.Lerp(0.45f, 1.24f, ease);
            Ring1.Modulate = WithAlpha(Ring1.Modulate, alpha * 0.86f);

            Ring2.Rotation -= dt * 2.2f;
            Ring2.Scale = Vector2.One * Mathf.Lerp(0.32f, 1.44f, ease);
            Ring2.Modulate = WithAlpha(Ring2.Modulate, alpha * 0.72f);

            EchoOrbL.Position = new Vector2(-SpreadX * ease, MathF.Sin(Age * 6f) * 8f);
            EchoOrbR.Position = new Vector2(SpreadX * ease, -MathF.Sin(Age * 6f) * 8f);
            EchoOrbL.Scale = Vector2.One * (0.62f * (1f - t * 0.35f));
            EchoOrbR.Scale = Vector2.One * (0.62f * (1f - t * 0.35f));
            EchoOrbL.Modulate = WithAlpha(EchoOrbL.Modulate, alpha * 0.90f);
            EchoOrbR.Modulate = WithAlpha(EchoOrbR.Modulate, alpha * 0.90f);

            StepMotes(Motes, dt, alpha);
        }
    }

    private sealed class RibbonDropFx : ActiveFx
    {
        public required List<Line2D> Ribbons;
        public required List<Color> Colors;
        public required Sprite2D Sigil;
        public required List<Mote> Motes;
        public float DropHeight;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float dropT = 1f - MathF.Pow(1f - Math.Clamp(t / 0.44f, 0f, 1f), 2.5f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.56f, 1f, t);

            for (int i = 0; i < Ribbons.Count; i++)
            {
                float x = (i - (Ribbons.Count - 1) * 0.5f) * 28f;
                float topY = -DropHeight * (1f - dropT * 0.35f) - 24f;
                float botY = Mathf.Lerp(-DropHeight * 0.5f, 18f, dropT);
                Ribbons[i].Points = [new Vector2(x, topY), new Vector2(x + MathF.Sin(Age * 9f + i) * 5f, (topY + botY) * 0.5f), new Vector2(x, botY)];
                Ribbons[i].DefaultColor = WithAlpha(Colors[i], MeixuVfxTextures.SmoothStep(0f, 0.12f, t) * fade * 0.94f);
            }

            float sT = Math.Clamp((t - 0.28f) / 0.58f, 0f, 1f);
            Sigil.Scale = Vector2.One * Mathf.Lerp(0.28f, 1.06f, 1f - MathF.Pow(1f - sT, 3f));
            Sigil.Rotation += dt * 3.2f;
            Sigil.Modulate = WithAlpha(Sigil.Modulate, sT > 0f ? MathF.Sin(sT * MathF.PI) : 0f);

            StepMotes(Motes, dt, fade);
        }
    }

    private sealed class OrbitCrownFx : ActiveFx
    {
        public required Sprite2D Crown;
        public required List<Sprite2D> Orbiters;
        public required List<Mote> Motes;
        public float BaseScale;
        public float OrbitRadiusX;
        public float OrbitRadiusY;
        public float SpinRate;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - Math.Clamp(t / 0.34f, 0f, 1f), 3f);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.14f, t) * (1f - MeixuVfxTextures.SmoothStep(0.56f, 1f, t));

            Crown.Rotation += dt * SpinRate * 0.45f;
            Crown.Scale = Vector2.One * Mathf.Lerp(BaseScale * 0.56f, BaseScale * 1.08f, ease);
            Crown.Modulate = WithAlpha(Crown.Modulate, alpha * 0.95f);

            for (int i = 0; i < Orbiters.Count; i++)
            {
                float ang = i * (MathF.Tau / Math.Max(1, Orbiters.Count)) + Age * SpinRate;
                Orbiters[i].Position = new Vector2(MathF.Cos(ang) * OrbitRadiusX, MathF.Sin(ang) * OrbitRadiusY);
                Orbiters[i].Rotation += dt * 2.4f;
                Orbiters[i].Scale = Vector2.One * (0.34f + 0.10f * MathF.Sin(Age * 6f + i));
                Orbiters[i].Modulate = WithAlpha(Orbiters[i].Modulate, alpha);
            }

            StepMotes(Motes, dt, alpha);
        }
    }

    // ==================== BATCH 3 PUBLIC VFX ENTRY POINTS (18 CARDS + 4 POWERS) ====================

    /// <summary>C42 蔷薇齐射 (RoseBarrage): staggered volley of crimson-gold thorn lances scaled by spentArcana (Tier 1).</summary>
    public static void PlayRoseBarrage(Player? player, Creature? target, int spentArcana = 2)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        Vector2 endGlobal = ResolveGlobalAnchor(targetNode!, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuRoseBarrageVfx", startGlobal, zIndex: 21);
        Vector2 endLocal = root.ToLocal(endGlobal);
        var addMat = CreateAdditiveMat();

        int count = Math.Clamp(3 + Math.Max(0, spentArcana), 3, 7);
        var outers = new List<Line2D>(count);
        var cores = new List<Line2D>(count);
        var heads = new List<Sprite2D>(count);
        var hits = new List<Sprite2D>(count);
        var offsetsY = new List<float>(count);
        var staggers = new List<float>(count);

        for (int i = 0; i < count; i++)
        {
            float spread = (i - (count - 1) * 0.5f) * 34f;
            var outer = CreateLine(14f, MeixuVfxTextures.TaperBeamCurve, RoseColor, addMat);
            var core = CreateLine(5f, MeixuVfxTextures.CoreBeamCurve, GleamCore, addMat);
            var head = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
            var hit = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Modulate = WithAlpha(RoseCore, 0f) };
            root.AddChild(outer);
            root.AddChild(core);
            root.AddChild(head);
            root.AddChild(hit);
            outers.Add(outer);
            cores.Add(core);
            heads.Add(head);
            hits.Add(hit);
            offsetsY.Add(spread);
            staggers.Add(i * 0.045f);
        }

        var motes = SpawnBurstMotes(root, addMat, 14, usePetals: true, RoseColor, GleamColor, 180f, 520f, endLocal);
        RegisterFx(tree, new ParallelVolleyFx
        {
            Root = root,
            OuterLines = outers,
            CoreLines = cores,
            Heads = heads,
            Hits = hits,
            OffsetsY = offsetsY,
            Staggers = staggers,
            Motes = motes,
            EndLocal = endLocal,
            TravelDuration = 0.16f,
            Duration = 0.42f + count * 0.045f,
        });
    }

    /// <summary>C43 绯红棘墙 (CrimsonBrier): sturdy thorny rose barrier wall with shader-flowing shimmer (Tier 1).</summary>
    public static void PlayCrimsonBrier(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        Vector2 feetGlobal = ResolveGlobalFeet(casterNode);
        var root = CreateRoot(vfxContainer, "MeixuCrimsonBrierVfx", centerGlobal, zIndex: 19);
        var addMat = CreateAdditiveMat();

        var crown = new Sprite2D
        {
            Texture = MeixuVfxTextures.ThornCrown,
            Material = MeixuVfxTextures.CreateShieldFlowMaterial(RoseColor, flowSpeed: 2.2f, phase: 0.4f),
            Modulate = WithAlpha(EmeraldThorn, 0f),
        };
        var ring = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 2.0f, pulseSpeed: 3.4f),
            Position = root.ToLocal(feetGlobal),
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var sparkL = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        var sparkR = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(ring);
        root.AddChild(crown);
        root.AddChild(sparkL);
        root.AddChild(sparkR);

        var motes = SpawnRisingMotes(root, addMat, 14, usePetals: true, useDrops: false, RoseColor, EmeraldThorn);
        RegisterFx(tree, new WardEmblemFx
        {
            Root = root,
            Emblem = crown,
            HaloRing = ring,
            SideSparkL = sparkL,
            SideSparkR = sparkR,
            OrbitArcA = null,
            OrbitArcB = null,
            Motes = motes,
            BaseScale = 1.12f,
            IsEmblemFlat = true,
            Duration = 0.62f,
        });
    }

    /// <summary>C44 荆棘爆裂 (BriarBurst): exploding central crimson rose sending thorny rays onto all enemies (Tier 1).</summary>
    public static void PlayBriarBurst(Player? player, IEnumerable<Creature> targets)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 feetGlobal = ResolveGlobalFeet(casterNode);
        var root = CreateRoot(vfxContainer, "MeixuBriarBurstVfx", feetGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var cIn = new Sprite2D
        {
            Texture = MeixuVfxTextures.ThornCrown,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.6f, pulseSpeed: 5.0f),
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var cOut = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: -2.8f, pulseSpeed: 4.2f, phase: 0.4f),
            Modulate = WithAlpha(EmeraldThorn, 0f),
        };
        var w1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(RoseColor, 0f) };
        var w2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(cOut);
        root.AddChild(cIn);
        root.AddChild(w1);
        root.AddChild(w2);

        var pings = new List<Sprite2D>();
        foreach (var e in targets)
        {
            if (!e.IsAlive) continue;
            var node = room.GetCreatureNode(e);
            if (node is null || !GodotObject.IsInstanceValid(node)) continue;
            var sp = new Sprite2D
            {
                Texture = MeixuVfxTextures.AnimeSlash,
                Material = addMat,
                Position = root.ToLocal(ResolveGlobalAnchor(node, waist: false)),
                Rotation = -0.45f,
                Modulate = WithAlpha(RoseCore, 0f),
            };
            root.AddChild(sp);
            pings.Add(sp);
        }

        var motes = SpawnBurstMotes(root, addMat, 18, usePetals: true, RoseColor, GleamColor, 200f, 560f);
        RegisterFx(tree, new GroundPulseFx
        {
            Root = root,
            CircleInner = cIn,
            CircleOuter = cOut,
            Wave1 = w1,
            Wave2 = w2,
            TargetPings = pings,
            Motes = motes,
            MaxRingScale = 5.6f,
            MainColor = RoseColor,
            AccentColor = EmeraldThorn,
            Duration = 0.56f,
        });
    }

    /// <summary>C45 毒液触媒 (VenomCatalyst): crimson droplet catalyzes fluorescent lime venom eruption on target chest (Tier 1).</summary>
    public static void PlayVenomCatalyst(Player? player, Creature? target)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out _, out var targetNode))
            return;

        SpawnVenomBloomAt(vfxContainer, tree, targetNode!, scale: 1.18f, duration: 0.62f, dropCount: 12);
    }

    /// <summary>C46 茄毒花瓣 (NightshadePetal): sweeping vortex of dark-red petals &amp; lime venom droplets hitting all enemies (Tier 1).</summary>
    public static void PlayNightshadePetal(Player? player, IEnumerable<Creature> targets)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        var root = CreateRoot(vfxContainer, "MeixuNightshadePetalVfx", startGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var hitSprites = new List<Sprite2D>();
        Vector2 sumLocal = Vector2.Zero;
        foreach (var e in targets)
        {
            if (!e.IsAlive) continue;
            var node = room.GetCreatureNode(e);
            if (node is null || !GodotObject.IsInstanceValid(node)) continue;
            Vector2 p = root.ToLocal(ResolveGlobalAnchor(node, waist: false));
            sumLocal += p;
            var sp = new Sprite2D { Texture = MeixuVfxTextures.VenomDrop, Material = addMat, Position = p, Modulate = WithAlpha(VenomLime, 0f) };
            root.AddChild(sp);
            hitSprites.Add(sp);
        }
        Vector2 endLocal = hitSprites.Count > 0 ? sumLocal / hitSprites.Count : new Vector2(560f, 0f);

        var low = new Sprite2D { Texture = MeixuVfxTextures.CycloneVortex, Material = MeixuVfxTextures.CreateVortexSwirlMaterial(VenomLime, 4.8f, 4.0f), Modulate = WithAlpha(RoseColor, 0f) };
        var mid = new Sprite2D { Texture = MeixuVfxTextures.CycloneVortex, Material = MeixuVfxTextures.CreateVortexSwirlMaterial(RoseColor, -5.4f, 4.4f, 0.7f), Modulate = WithAlpha(VenomEmerald, 0f) };
        var top = new Sprite2D { Texture = MeixuVfxTextures.CycloneVortex, Material = MeixuVfxTextures.CreateVortexSwirlMaterial(VenomCore, 6.0f, 3.8f, 1.4f), Modulate = WithAlpha(RoseColor, 0f) };
        root.AddChild(low);
        root.AddChild(mid);
        root.AddChild(top);

        var motes = SpawnBurstMotes(root, addMat, 18, usePetals: true, RoseColor, VenomLime, 180f, 500f, endLocal);
        RegisterFx(tree, new CycloneTornadoFx
        {
            Root = root,
            LowerSwirl = low,
            MidSwirl = mid,
            UpperSwirl = top,
            TargetHits = hitSprites,
            Motes = motes,
            StartLocal = new Vector2(120f, 20f),
            EndLocal = endLocal,
            BaseScale = 0.86f,
            Duration = 0.62f,
        });
    }

    /// <summary>C47 猫薄荷协奏 (CatnipChorus): cheerful golden baton arc with dancing notes, mint sparks &amp; familiar paws (Tier 1).</summary>
    public static void PlayCatnipChorus(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(0f, -16f);
        var root = CreateRoot(vfxContainer, "MeixuCatnipChorusVfx", topGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var ribbonA = CreateLine(12f, MeixuVfxTextures.TaperBeamCurve, GleamColor, addMat);
        var ribbonB = CreateLine(8f, MeixuVfxTextures.TaperBeamCurve, EmeraldThorn, addMat);
        root.AddChild(ribbonA);
        root.AddChild(ribbonB);

        var notes = new List<Sprite2D>(4);
        Color[] tints = [GleamCore, EmeraldThorn, RoseCore, AetherColor];
        for (int i = 0; i < 4; i++)
        {
            var sp = new Sprite2D
            {
                Texture = i == 3 ? MeixuVfxTextures.FamiliarPaw : MeixuVfxTextures.MusicNote,
                Material = addMat,
                Modulate = WithAlpha(tints[i], 0f),
            };
            root.AddChild(sp);
            notes.Add(sp);
        }

        var motes = SpawnBurstMotes(root, addMat, 12, usePetals: false, EmeraldThorn, GleamColor, 80f, 250f);
        RegisterFx(tree, new RibbonNotesFx
        {
            Root = root,
            RibbonA = ribbonA,
            RibbonB = ribbonB,
            Notes = notes,
            Motes = motes,
            EndLocal = new Vector2(90f, -24f),
            Normal = Vector2.Up,
            WaveAmp = 28f,
            TravelDuration = 0.24f,
            Duration = 0.58f,
        });
    }

    /// <summary>C48 秘流透镜 (AetherLens): ornate golden lens focuses prismatic cyan crystal rays into Meixu (Tier 1).</summary>
    public static void PlayAetherLens(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuAetherLensVfx", centerGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var lens = new Sprite2D { Texture = MeixuVfxTextures.LensRing, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        var coreStar = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Modulate = WithAlpha(AetherCore, 0f) };
        var rayA = CreateLine(8f, MeixuVfxTextures.CoreBeamCurve, AetherColor, addMat);
        var rayB = CreateLine(12f, MeixuVfxTextures.CoreBeamCurve, AetherCore, addMat);
        var rayC = CreateLine(8f, MeixuVfxTextures.CoreBeamCurve, GleamColor, addMat);
        root.AddChild(rayA);
        root.AddChild(rayB);
        root.AddChild(rayC);
        root.AddChild(lens);
        root.AddChild(coreStar);

        var motes = SpawnRisingMotes(root, addMat, 12, usePetals: false, useDrops: false, AetherColor, GleamColor);
        RegisterFx(tree, new FocusLensFx
        {
            Root = root,
            Lens = lens,
            CoreStar = coreStar,
            RayA = rayA,
            RayB = rayB,
            RayC = rayC,
            Motes = motes,
            LensOffset = new Vector2(-106f, -34f),
            FocusOffset = new Vector2(8f, -12f),
            Duration = 0.56f,
        });
    }

    /// <summary>C49 诗节回响 (VerseEcho): luminous cyan-white echo ripples &amp; twin mirror orbs beside Meixu (Tier 1).</summary>
    public static void PlayVerseEcho(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuVerseEchoVfx", centerGlobal, zIndex: 19);
        var addMat = CreateAdditiveMat();

        var r1 = new Sprite2D { Texture = MeixuVfxTextures.MagicCircle, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(3.0f, 4.4f), Modulate = WithAlpha(AetherColor, 0f) };
        var r2 = new Sprite2D { Texture = MeixuVfxTextures.PentagramSeal, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(-2.4f, 4.0f, 0.5f), Modulate = WithAlpha(RoseColor, 0f) };
        var orbL = new Sprite2D { Texture = MeixuVfxTextures.RuneOrb, Material = addMat, Modulate = WithAlpha(AetherCore, 0f) };
        var orbR = new Sprite2D { Texture = MeixuVfxTextures.RuneOrb, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(r2);
        root.AddChild(r1);
        root.AddChild(orbL);
        root.AddChild(orbR);

        var motes = SpawnBurstMotes(root, addMat, 12, usePetals: false, AetherColor, GleamColor, 90f, 260f);
        RegisterFx(tree, new MirageEchoFx
        {
            Root = root,
            Ring1 = r1,
            Ring2 = r2,
            EchoOrbL = orbL,
            EchoOrbR = orbR,
            Motes = motes,
            SpreadX = 112f,
            Duration = 0.58f,
        });
    }

    /// <summary>C50a 月华节拍 (MoonlitCadence cast): luminous golden crescent moon rises overhead with orbiting rose &amp; crystal sparkles (Tier 1).</summary>
    public static void PlayMoonlitCadenceCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(0f, -26f);
        var root = CreateRoot(vfxContainer, "MeixuMoonlitCadenceCastVfx", topGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var moon = new Sprite2D { Texture = MeixuVfxTextures.CrescentMoon, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(moon);

        var orbiters = new List<Sprite2D>(3);
        Color[] cols = [RoseColor, AetherColor, GleamCore];
        for (int i = 0; i < 3; i++)
        {
            var sp = new Sprite2D
            {
                Texture = i == 0 ? MeixuVfxTextures.MusicNote : MeixuVfxTextures.FourPointStar,
                Material = addMat,
                Modulate = WithAlpha(cols[i], 0f),
            };
            root.AddChild(sp);
            orbiters.Add(sp);
        }

        var motes = SpawnBurstMotes(root, addMat, 10, usePetals: true, GleamColor, AetherColor, 70f, 220f);
        RegisterFx(tree, new OrbitCrownFx
        {
            Root = root,
            Crown = moon,
            Orbiters = orbiters,
            Motes = motes,
            BaseScale = 1.02f,
            OrbitRadiusX = 76f,
            OrbitRadiusY = 30f,
            SpinRate = 3.2f,
            Duration = 0.64f,
        });
    }

    /// <summary>C50b 月华节拍 (MoonlitCadence proc): compact overhead crescent ping (Tier 1).</summary>
    public static void PlayMoonlitCadenceProc(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(-18f, -14f);
        var root = CreateRoot(vfxContainer, "MeixuMoonlitCadenceProcVfx", topGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var moon = new Sprite2D { Texture = MeixuVfxTextures.CrescentMoon, Material = addMat, Modulate = WithAlpha(GleamCore, 0f) };
        var r1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        var r2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(AetherColor, 0f) };
        root.AddChild(r2);
        root.AddChild(r1);
        root.AddChild(moon);

        var motes = SpawnBurstMotes(root, addMat, 6, usePetals: false, GleamColor, RoseColor, 60f, 170f);
        RegisterFx(tree, new QuickSnapFx
        {
            Root = root,
            Star = moon,
            Ring1 = r1,
            Ring2 = r2,
            Motes = motes,
            MaxScale = 0.64f,
            Duration = 0.36f,
        });
    }

    /// <summary>C51a 秘能导管 (ArcanaConduit cast): golden hourglass sigil with crossed gyro rings pouring cyan stardust (Tier 1).</summary>
    public static void PlayArcanaConduitCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(0f, -24f);
        var root = CreateRoot(vfxContainer, "MeixuArcanaConduitCastVfx", topGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var hg = new Sprite2D { Texture = MeixuVfxTextures.HourglassSigil, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(hg);

        var orbiters = new List<Sprite2D>(3);
        for (int i = 0; i < 3; i++)
        {
            var orb = new Sprite2D { Texture = MeixuVfxTextures.RuneOrb, Material = addMat, Modulate = WithAlpha(AetherColor, 0f) };
            root.AddChild(orb);
            orbiters.Add(orb);
        }

        var motes = SpawnRisingMotes(root, addMat, 12, usePetals: false, useDrops: true, AetherColor, GleamColor);
        RegisterFx(tree, new OrbitCrownFx
        {
            Root = root,
            Crown = hg,
            Orbiters = orbiters,
            Motes = motes,
            BaseScale = 1.04f,
            OrbitRadiusX = 72f,
            OrbitRadiusY = 34f,
            SpinRate = -3.4f,
            Duration = 0.62f,
        });
    }

    /// <summary>C51b 秘能导管 (ArcanaConduit proc): lightweight hourglass pulse (Tier 1).</summary>
    public static void PlayArcanaConduitProc(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(22f, -12f);
        var root = CreateRoot(vfxContainer, "MeixuArcanaConduitProcVfx", topGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var hg = new Sprite2D { Texture = MeixuVfxTextures.HourglassSigil, Material = addMat, Modulate = WithAlpha(AetherCore, 0f) };
        var r1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(AetherColor, 0f) };
        var r2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(r2);
        root.AddChild(r1);
        root.AddChild(hg);

        var motes = SpawnBurstMotes(root, addMat, 6, usePetals: false, AetherColor, GleamColor, 60f, 170f);
        RegisterFx(tree, new QuickSnapFx
        {
            Root = root,
            Star = hg,
            Ring1 = r1,
            Ring2 = r2,
            Motes = motes,
            MaxScale = 0.62f,
            Duration = 0.36f,
        });
    }

    /// <summary>C52a 棘冠光环 (ThornAura cast): rotating barbed crimson rose crown around Meixu (Tier 1).</summary>
    public static void PlayThornAuraCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuThornAuraCastVfx", centerGlobal, zIndex: 19);
        var addMat = CreateAdditiveMat();

        var crown = new Sprite2D { Texture = MeixuVfxTextures.ThornCrown, Material = addMat, Modulate = WithAlpha(RoseColor, 0f) };
        root.AddChild(crown);

        var orbiters = new List<Sprite2D>(4);
        for (int i = 0; i < 4; i++)
        {
            var sp = new Sprite2D { Texture = MeixuVfxTextures.RosePetal, Modulate = new Color(1f, 0.90f, 0.94f, 0f) };
            root.AddChild(sp);
            orbiters.Add(sp);
        }

        var motes = SpawnBurstMotes(root, addMat, 10, usePetals: true, RoseColor, GleamColor, 90f, 260f);
        RegisterFx(tree, new OrbitCrownFx
        {
            Root = root,
            Crown = crown,
            Orbiters = orbiters,
            Motes = motes,
            BaseScale = 1.08f,
            OrbitRadiusX = 112f,
            OrbitRadiusY = 104f,
            SpinRate = 2.6f,
            Duration = 0.62f,
        });
    }

    /// <summary>C52b 棘冠光环 (ThornAura proc): crown flash + optional counter-thorn spark on attacker chest (Tier 1).</summary>
    public static void PlayThornAuraProc(Player? player, Creature? attacker = null)
    {
        if (!TryGetVfxHost(player?.Creature, attacker, out var vfxContainer, out var tree, out var casterNode, out var attackerNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuThornAuraProcVfx", centerGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var crown = new Sprite2D { Texture = MeixuVfxTextures.ThornCrown, Material = addMat, Modulate = WithAlpha(RoseColor, 0f) };
        var r1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(RoseCore, 0f) };
        var r2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(r2);
        root.AddChild(r1);
        root.AddChild(crown);

        var motes = SpawnBurstMotes(root, addMat, 6, usePetals: true, RoseColor, GleamColor, 80f, 210f);
        RegisterFx(tree, new QuickSnapFx
        {
            Root = root,
            Star = crown,
            Ring1 = r1,
            Ring2 = r2,
            Motes = motes,
            MaxScale = 0.78f,
            Duration = 0.36f,
        });

        if (attackerNode is not null)
            PlayElementalBolt(player, attacker, MagicElement.Rose, heavy: false);
    }

    /// <summary>C53a 使魔快递 (FamiliarDelivery cast): feathered delivery arc carrying scroll sparkles from overhead to Hand (Tier 1).</summary>
    public static void PlayFamiliarDeliveryCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(0f, -14f);
        Vector2 handGlobal = ResolveHandGlobalCenter(vfxContainer, screenSize);
        var root = CreateRoot(vfxContainer, "MeixuFamiliarDeliveryCastVfx", topGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        Vector2 endLocal = root.ToLocal(handGlobal);
        var arc = CreateLine(10f, MeixuVfxTextures.TaperBeamCurve, GleamColor, addMat);
        var paw = new Sprite2D { Texture = MeixuVfxTextures.FamiliarPaw, Material = addMat, Modulate = WithAlpha(Colors.White, 0f) };
        root.AddChild(arc);
        root.AddChild(paw);

        var beacons = new List<Sprite2D>(3);
        for (int i = 0; i < 3; i++)
        {
            float s = (i + 1f) / 4f;
            var sp = new Sprite2D { Texture = MeixuVfxTextures.MusicNote, Material = addMat, Position = endLocal * s, Modulate = WithAlpha(GleamCore, 0f) };
            root.AddChild(sp);
            beacons.Add(sp);
        }

        var motes = SpawnBurstMotes(root, addMat, 10, usePetals: false, GleamColor, RoseCore, 80f, 220f, endLocal * 0.5f);
        RegisterFx(tree, new PatrolArcFx
        {
            Root = root,
            ArcLine = arc,
            Beacons = beacons,
            ScoutPaw = paw,
            Motes = motes,
            StartLocal = new Vector2(-42f, 0f),
            ControlLocal = new Vector2(120f, -86f),
            EndLocal = endLocal,
            Duration = 0.58f,
        });
    }

    /// <summary>C53b 使魔快递 (FamiliarDelivery proc): light wing/scroll delivery ping (Tier 1).</summary>
    public static void PlayFamiliarDeliveryProc(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(36f, -10f);
        var root = CreateRoot(vfxContainer, "MeixuFamiliarDeliveryProcVfx", topGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var paw = new Sprite2D { Texture = MeixuVfxTextures.FamiliarPaw, Material = addMat, Modulate = WithAlpha(GleamCore, 0f) };
        var r1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(BrassGold, 0f) };
        var r2 = new Sprite2D { Texture = MeixuVfxTextures.MusicNote, Material = addMat, Modulate = WithAlpha(RoseCore, 0f) };
        root.AddChild(r1);
        root.AddChild(r2);
        root.AddChild(paw);

        var motes = SpawnBurstMotes(root, addMat, 6, usePetals: false, BrassGold, GleamCore, 60f, 175f);
        RegisterFx(tree, new QuickSnapFx
        {
            Root = root,
            Star = paw,
            Ring1 = r1,
            Ring2 = r2,
            Motes = motes,
            MaxScale = 0.56f,
            Duration = 0.34f,
        });
    }

    /// <summary>C54 星光格挡 (StarlightParry): crisp golden wand parry arc scattering violet deflect sparks (Tier 1).</summary>
    public static void PlayStarlightParry(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 guardGlobal = ResolveGlobalAnchor(casterNode, waist: false) + new Vector2(42f, -6f);
        var root = CreateRoot(vfxContainer, "MeixuStarlightParryVfx", guardGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var arcGlow = CreateLine(28f, MeixuVfxTextures.SweepArcCurve, GleamColor, addMat);
        var arcCore = CreateLine(10f, MeixuVfxTextures.CoreBeamCurve, GleamCore, addMat);
        var burst = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = new Vector2(20f, 0f), Modulate = WithAlpha(GleamCore, 0f) };
        root.AddChild(arcGlow);
        root.AddChild(arcCore);
        root.AddChild(burst);

        var motes = SpawnBurstMotes(root, addMat, 14, usePetals: false, GleamColor, VioletHex, 170f, 460f, new Vector2(24f, 0f));
        RegisterFx(tree, new SweepWaveFx
        {
            Root = root,
            ArcGlow = arcGlow,
            ArcCore = arcCore,
            TargetBursts = [burst],
            Motes = motes,
            StartPt = new Vector2(-24f, -112f),
            ControlPt = new Vector2(78f, 0f),
            EndPt = new Vector2(-24f, 112f),
            Duration = 0.42f,
        });
    }

    /// <summary>C55 绯红喘息 (CrimsonReprieve): warm crimson-gold wreath &amp; soft blur echo veil (Tier 1).</summary>
    public static void PlayCrimsonReprieve(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuCrimsonReprieveVfx", centerGlobal, zIndex: 19);
        var addMat = CreateAdditiveMat();

        var r1 = new Sprite2D { Texture = MeixuVfxTextures.ShieldDome, Material = MeixuVfxTextures.CreateShieldFlowMaterial(RoseColor, 2.0f), Modulate = WithAlpha(GleamColor, 0f) };
        var r2 = new Sprite2D { Texture = MeixuVfxTextures.MagicCircle, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(1.8f, 3.0f), Modulate = WithAlpha(RoseCore, 0f) };
        var orbL = new Sprite2D { Texture = MeixuVfxTextures.RosePetal, Modulate = new Color(1f, 0.90f, 0.94f, 0f) };
        var orbR = new Sprite2D { Texture = MeixuVfxTextures.RosePetal, Modulate = new Color(1f, 0.90f, 0.94f, 0f) };
        root.AddChild(r2);
        root.AddChild(r1);
        root.AddChild(orbL);
        root.AddChild(orbR);

        var motes = SpawnRisingMotes(root, addMat, 12, usePetals: true, useDrops: false, RoseColor, GleamColor);
        RegisterFx(tree, new MirageEchoFx
        {
            Root = root,
            Ring1 = r1,
            Ring2 = r2,
            EchoOrbL = orbL,
            EchoOrbR = orbR,
            Motes = motes,
            SpreadX = 86f,
            Duration = 0.58f,
        });
    }

    /// <summary>C56 炼金烧瓶 (AlchemistFlask): tosses glowing cyan-lime potion arc erupting into venom mist on enemies (Tier 1).</summary>
    public static void PlayAlchemistFlask(Player? player, IEnumerable<Creature> targets)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;

        var room = NCombatRoom.Instance!;
        foreach (var e in targets)
        {
            if (!e.IsAlive) continue;
            var node = room.GetCreatureNode(e);
            if (node is not null && GodotObject.IsInstanceValid(node))
                SpawnVenomBloomAt(vfxContainer, tree, node, scale: 0.90f, duration: 0.54f, dropCount: 8);
        }
        PlayPotionSplash(player, null, MagicElement.Aether);
    }

    /// <summary>C57 魔导书签 (GrimoireBookmark): tri-color ribbon bookmarks drop crisply into overhead grimoire halo (Tier 1).</summary>
    public static void PlayGrimoireBookmark(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(0f, -12f);
        var root = CreateRoot(vfxContainer, "MeixuGrimoireBookmarkVfx", topGlobal, zIndex: 21);
        var addMat = CreateAdditiveMat();

        var colors = new List<Color> { RoseColor, GleamColor, AetherColor };
        var ribbons = new List<Line2D>(3);
        foreach (var col in colors)
        {
            var ln = CreateLine(10f, MeixuVfxTextures.TaperBeamCurve, col, addMat);
            root.AddChild(ln);
            ribbons.Add(ln);
        }
        var sigil = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(GleamCore, 0f) };
        root.AddChild(sigil);

        var motes = SpawnBurstMotes(root, addMat, 10, usePetals: false, RoseColor, AetherColor, 70f, 220f);
        RegisterFx(tree, new RibbonDropFx
        {
            Root = root,
            Ribbons = ribbons,
            Colors = colors,
            Sigil = sigil,
            Motes = motes,
            DropHeight = 112f,
            Duration = 0.52f,
        });
    }

    /// <summary>C58 魔女轻笑 (WitchCackle): playful violet-rose hex swirls on all enemies + trailing music note back to Meixu (Tier 1).</summary>
    public static void PlayWitchCackle(Player? player, IEnumerable<Creature> targets)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        var addMat = CreateAdditiveMat();
        foreach (var e in targets)
        {
            if (!e.IsAlive) continue;
            var node = room.GetCreatureNode(e);
            if (node is null || !GodotObject.IsInstanceValid(node)) continue;
            Vector2 chestGlobal = ResolveGlobalAnchor(node, waist: false);
            var root = CreateRoot(vfxContainer, "MeixuWitchCackleVfx", chestGlobal, zIndex: 20);

            var r1 = new Sprite2D { Texture = MeixuVfxTextures.CycloneVortex, Material = MeixuVfxTextures.CreateVortexSwirlMaterial(VioletHex, 5.2f, 4.4f), Modulate = WithAlpha(RoseColor, 0f) };
            var r2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(VioletHex, 0f) };
            var orbL = new Sprite2D { Texture = MeixuVfxTextures.MusicNote, Material = addMat, Modulate = WithAlpha(VioletHex, 0f) };
            var orbR = new Sprite2D { Texture = MeixuVfxTextures.MusicNote, Material = addMat, Modulate = WithAlpha(RoseCore, 0f) };
            root.AddChild(r2);
            root.AddChild(r1);
            root.AddChild(orbL);
            root.AddChild(orbR);

            var motes = SpawnBurstMotes(root, addMat, 8, usePetals: true, VioletHex, RoseColor, 80f, 220f);
            RegisterFx(tree, new MirageEchoFx
            {
                Root = root,
                Ring1 = r1,
                Ring2 = r2,
                EchoOrbL = orbL,
                EchoOrbR = orbR,
                Motes = motes,
                SpreadX = 64f,
                Duration = 0.50f,
            });
        }
        PlayRoseNote(player, null);
    }

    /// <summary>C59 花瓣旋风 (PetalCyclone): towering crimson-and-cyan swirling petal tornado sweeping across all enemies (high-craft Tier 1).</summary>
    public static void PlayPetalCyclone(Player? player, IEnumerable<Creature> targets)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        var root = CreateRoot(vfxContainer, "MeixuPetalCycloneVfx", startGlobal, zIndex: 21);
        var addMat = CreateAdditiveMat();

        var hitSprites = new List<Sprite2D>();
        Vector2 sumLocal = Vector2.Zero;
        foreach (var e in targets)
        {
            if (!e.IsAlive) continue;
            var node = room.GetCreatureNode(e);
            if (node is null || !GodotObject.IsInstanceValid(node)) continue;
            Vector2 p = root.ToLocal(ResolveGlobalAnchor(node, waist: false));
            sumLocal += p;
            var sp = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = p, Modulate = WithAlpha(RoseCore, 0f) };
            root.AddChild(sp);
            hitSprites.Add(sp);
        }
        Vector2 endLocal = hitSprites.Count > 0 ? sumLocal / hitSprites.Count : new Vector2(600f, 0f);

        var low = new Sprite2D { Texture = MeixuVfxTextures.CycloneVortex, Material = MeixuVfxTextures.CreateVortexSwirlMaterial(AetherColor, 5.4f, 4.6f), Modulate = WithAlpha(RoseColor, 0f) };
        var mid = new Sprite2D { Texture = MeixuVfxTextures.CycloneVortex, Material = MeixuVfxTextures.CreateVortexSwirlMaterial(RoseColor, -6.2f, 5.0f, 0.6f), Modulate = WithAlpha(AetherColor, 0f) };
        var top = new Sprite2D { Texture = MeixuVfxTextures.CycloneVortex, Material = MeixuVfxTextures.CreateVortexSwirlMaterial(GleamColor, 6.8f, 4.2f, 1.3f), Modulate = WithAlpha(RoseColor, 0f) };
        root.AddChild(low);
        root.AddChild(mid);
        root.AddChild(top);

        var motes = SpawnBurstMotes(root, addMat, 24, usePetals: true, RoseColor, AetherColor, 200f, 620f, endLocal);
        RegisterFx(tree, new CycloneTornadoFx
        {
            Root = root,
            LowerSwirl = low,
            MidSwirl = mid,
            UpperSwirl = top,
            TargetHits = hitSprites,
            Motes = motes,
            StartLocal = new Vector2(140f, 36f),
            EndLocal = endLocal,
            BaseScale = 1.08f,
            Duration = 0.72f,
        });
    }
}
