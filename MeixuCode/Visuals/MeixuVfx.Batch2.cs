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
/// Batch-2 dedicated VFX suite for the 16 new Meixu cards and 3 new powers, matched directly to
/// the Batch-2 anime portraits and power icons.
/// - Cards 1-14 and 16 + all power procs are Tier 1 (refined classical magic, zero shake, zero dim).
/// - StarlightCannon (card 15) is Tier 2 (3-phase Japanese anime climax with brief charge dim,
///   prismatic tri-color rail-cannon beam, moderate ScreenShake, and sparkling afterglow).
/// Zero external assets, zero custom Godot Node subclasses, deterministic visual PRNG only.
/// </summary>
internal static partial class MeixuVfx
{
    private static readonly Color VenomLime = new(0.50f, 0.90f, 0.24f, 1f);
    private static readonly Color VenomEmerald = new(0.18f, 0.74f, 0.34f, 1f);
    private static readonly Color VenomCore = new(0.90f, 1.00f, 0.76f, 1f);
    private static readonly Color AmberStar = new(1.00f, 0.76f, 0.24f, 1f);
    private static readonly Color BrassGold = new(0.94f, 0.74f, 0.36f, 1f);

    // ==================== BATCH 2 ACTIVE FX INSTANCES ====================

    private sealed class RibbonNotesFx : ActiveFx
    {
        public required Line2D RibbonA;
        public required Line2D RibbonB;
        public required List<Sprite2D> Notes;
        public required List<Mote> Motes;
        public Vector2 EndLocal;
        public Vector2 Normal;
        public float WaveAmp;
        public float TravelDuration;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float headS = 1f - MathF.Pow(1f - Math.Clamp(Age / TravelDuration, 0f, 1f), 2.1f);
            float tailS = MeixuVfxTextures.SmoothStep(0.30f, 0.96f, t);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.12f, t) * (1f - MeixuVfxTextures.SmoothStep(0.45f, 1f, t));

            if (headS > tailS + 0.01f && alpha > 0.01f)
            {
                var ptsA = new Vector2[CurveSteps];
                var ptsB = new Vector2[CurveSteps];
                for (int i = 0; i < CurveSteps; i++)
                {
                    float s = Mathf.Lerp(tailS, headS, i / (float)(CurveSteps - 1));
                    Vector2 basePt = EndLocal * s;
                    float env = MathF.Sin(s * MathF.PI);
                    float wave = MathF.Sin(s * MathF.Tau * 1.4f - Age * 14f) * WaveAmp * env;
                    ptsA[i] = basePt + Normal * wave;
                    ptsB[i] = basePt - Normal * (wave * 0.75f);
                }
                RibbonA.Points = ptsA;
                RibbonB.Points = ptsB;
                RibbonA.DefaultColor = WithAlpha(RibbonA.DefaultColor, alpha * 0.88f);
                RibbonB.DefaultColor = WithAlpha(RibbonB.DefaultColor, alpha * 0.76f);
            }
            else
            {
                RibbonA.Points = [];
                RibbonB.Points = [];
            }

            for (int i = 0; i < Notes.Count; i++)
            {
                var note = Notes[i];
                if (!GodotObject.IsInstanceValid(note))
                    continue;
                float s = Math.Clamp(headS - i * 0.16f, 0f, 1f);
                float env = MathF.Sin(s * MathF.PI);
                float offset = MathF.Sin(s * MathF.Tau * 1.4f + i * 1.7f - Age * 12f) * (WaveAmp * 0.85f) * env;
                note.Position = EndLocal * s + Normal * offset + new Vector2(0f, -14f * MathF.Sin(t * MathF.PI));
                note.Rotation = MathF.Sin(Age * 6f + i * 1.5f) * 0.24f;
                float nA = MeixuVfxTextures.SmoothStep(0.05f, 0.20f, s) * alpha;
                note.Scale = Vector2.One * (0.34f + 0.14f * env);
                note.Modulate = WithAlpha(note.Modulate, nA);
            }

            StepMotes(Motes, dt, alpha);
        }
    }

    private sealed class QuickSnapFx : ActiveFx
    {
        public required Sprite2D Star;
        public required Sprite2D Ring1;
        public required Sprite2D Ring2;
        public required List<Mote> Motes;
        public float MaxScale;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 3f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.28f, 1f, t);

            Star.Scale = Vector2.One * Mathf.Lerp(0.18f, MaxScale, ease);
            Star.Rotation += dt * 4.5f;
            Star.Modulate = WithAlpha(Star.Modulate, MeixuVfxTextures.SmoothStep(0f, 0.10f, t) * fade);

            Ring1.Scale = Vector2.One * Mathf.Lerp(0.16f, MaxScale * 1.12f, ease);
            Ring1.Modulate = WithAlpha(Ring1.Modulate, fade * 0.90f);

            float r2T = Math.Clamp((t - 0.12f) / 0.88f, 0f, 1f);
            float r2Ease = 1f - MathF.Pow(1f - r2T, 3f);
            Ring2.Scale = Vector2.One * Mathf.Lerp(0.14f, MaxScale * 1.38f, r2Ease);
            Ring2.Modulate = WithAlpha(Ring2.Modulate, r2T > 0f ? (1f - MeixuVfxTextures.SmoothStep(0.22f, 1f, r2T)) * 0.78f : 0f);

            StepMotes(Motes, dt, fade);
        }
    }

    private sealed class GroundPulseFx : ActiveFx
    {
        public required Sprite2D CircleInner;
        public required Sprite2D CircleOuter;
        private Node2D? _circleInnerSquash;
        private Node2D? _circleOuterSquash;
        public required Sprite2D Wave1;
        public required Sprite2D Wave2;
        public required List<Sprite2D> TargetPings;
        public required List<Mote> Motes;
        public float MaxRingScale;
        public Color MainColor;
        public Color AccentColor;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 3f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.36f, 1f, t);

            _circleInnerSquash ??= EnsurePerspectiveWrapper(CircleInner, new Vector2(1f, 0.40f), "CircleInnerSquash");
            float ci = Mathf.Lerp(0.45f, 1.32f, ease);
            CircleInner.Rotation += dt * 3.0f;
            CircleInner.Scale = Vector2.One * ci;
            CircleInner.Modulate = WithAlpha(MainColor, MeixuVfxTextures.SmoothStep(0f, 0.10f, t) * fade * 0.92f);

            _circleOuterSquash ??= EnsurePerspectiveWrapper(CircleOuter, new Vector2(1f, 0.42f), "CircleOuterSquash");
            float co = Mathf.Lerp(0.60f, 1.78f, ease);
            CircleOuter.Rotation -= dt * 2.1f;
            CircleOuter.Scale = Vector2.One * co;
            CircleOuter.Modulate = WithAlpha(AccentColor, MeixuVfxTextures.SmoothStep(0f, 0.14f, t) * fade * 0.80f);

            float w1 = Mathf.Lerp(0.28f, MaxRingScale, ease);
            Wave1.Scale = new Vector2(w1, w1 * 0.38f);
            Wave1.Modulate = WithAlpha(MainColor, fade * 0.92f);

            float w2T = Math.Clamp((t - 0.14f) / 0.86f, 0f, 1f);
            float w2Ease = 1f - MathF.Pow(1f - w2T, 3f);
            float w2 = Mathf.Lerp(0.24f, MaxRingScale * 1.18f, w2Ease);
            Wave2.Scale = new Vector2(w2, w2 * 0.38f);
            Wave2.Modulate = WithAlpha(AccentColor, w2T > 0f ? (1f - MeixuVfxTextures.SmoothStep(0.24f, 1f, w2T)) * 0.82f : 0f);

            float pingT = Math.Clamp((t - 0.16f) / 0.72f, 0f, 1f);
            float pingA = pingT > 0f ? MeixuVfxTextures.SmoothStep(0f, 0.14f, pingT) * (1f - MeixuVfxTextures.SmoothStep(0.32f, 1f, pingT)) : 0f;
            float pingEase = 1f - MathF.Pow(1f - pingT, 3f);
            foreach (var ping in TargetPings)
            {
                if (!GodotObject.IsInstanceValid(ping))
                    continue;
                ping.Rotation += dt * 3.2f;
                ping.Scale = Vector2.One * Mathf.Lerp(0.28f, 1.05f, pingEase);
                ping.Modulate = WithAlpha(ping.Modulate, pingA);
            }

            StepMotes(Motes, dt, fade);
        }
    }

    private sealed class ThornLashFx : ActiveFx
    {
        public required Line2D LashOuter;
        public required Line2D LashCore;
        public required Sprite2D ImpactSlash;
        public required Sprite2D ImpactRing;
        public required List<Mote> Motes;
        public Vector2 EndLocal;
        public Vector2 Normal;
        public float WhipAmp;
        public bool Cracked;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float snapT = Math.Clamp(t / 0.42f, 0f, 1f);
            float headS = 1f - MathF.Pow(1f - snapT, 2.5f);
            float tailS = MeixuVfxTextures.SmoothStep(0.38f, 0.98f, t);
            float lineA = MeixuVfxTextures.SmoothStep(0f, 0.08f, t) * (1f - MeixuVfxTextures.SmoothStep(0.44f, 1f, t));

            if (headS > tailS + 0.01f && lineA > 0.01f)
            {
                var pts = new Vector2[CurveSteps];
                for (int i = 0; i < CurveSteps; i++)
                {
                    float s = Mathf.Lerp(tailS, headS, i / (float)(CurveSteps - 1));
                    float env = MathF.Sin(s * MathF.PI);
                    float whip = MathF.Sin(s * MathF.Tau * 1.15f - t * 18f) * WhipAmp * env * (1f - t * 0.45f);
                    pts[i] = EndLocal * s + Normal * whip;
                }
                LashOuter.Points = pts;
                LashCore.Points = pts;
                LashOuter.DefaultColor = WithAlpha(LashOuter.DefaultColor, lineA * 0.94f);
                LashCore.DefaultColor = WithAlpha(LashCore.DefaultColor, lineA);
            }
            else
            {
                LashOuter.Points = [];
                LashCore.Points = [];
            }

            if (snapT >= 0.78f)
            {
                if (!Cracked)
                {
                    Cracked = true;
                    ImpactSlash.Visible = true;
                    ImpactRing.Visible = true;
                }

                float iT = Math.Clamp((t - 0.30f) / 0.70f, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - iT, 3f);
                float fade = 1f - MeixuVfxTextures.SmoothStep(0.28f, 1f, iT);

                float sScale = Mathf.Lerp(0.34f, 1.38f, ease);
                ImpactSlash.Scale = new Vector2(sScale * 1.24f, sScale * 0.76f);
                ImpactSlash.Modulate = WithAlpha(ImpactSlash.Modulate, fade);

                ImpactRing.Scale = Vector2.One * Mathf.Lerp(0.22f, 1.32f, ease);
                ImpactRing.Modulate = WithAlpha(ImpactRing.Modulate, fade * 0.88f);

                StepMotes(Motes, dt, fade);
            }
        }
    }

    private sealed class WardEmblemFx : ActiveFx
    {
        public required Sprite2D Emblem;
        public required Sprite2D HaloRing;
        private Node2D? _haloRingSquash;
        public required Sprite2D? SideSparkL;
        public required Sprite2D? SideSparkR;
        public required Line2D? OrbitArcA;
        public required Line2D? OrbitArcB;
        public required List<Mote> Motes;
        public float BaseScale;
        public bool IsEmblemFlat;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - Math.Clamp(t / 0.35f, 0f, 1f), 3f);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.14f, t) * (1f - MeixuVfxTextures.SmoothStep(0.48f, 1f, t));

            Emblem.Scale = Vector2.One * Mathf.Lerp(BaseScale * 0.72f, BaseScale * (IsEmblemFlat ? 1.06f : 1.12f), ease);
            Emblem.Modulate = WithAlpha(Emblem.Modulate, alpha * 0.94f);

            _haloRingSquash ??= EnsurePerspectiveWrapper(HaloRing, new Vector2(1f, 0.36f), "HaloRingSquash");
            HaloRing.Rotation += dt * 2.2f;
            float hs = Mathf.Lerp(BaseScale * 0.55f, BaseScale * 1.22f, ease);
            HaloRing.Scale = Vector2.One * hs;
            HaloRing.Modulate = WithAlpha(HaloRing.Modulate, alpha * 0.78f);

            if (SideSparkL is not null && GodotObject.IsInstanceValid(SideSparkL))
            {
                SideSparkL.Position = new Vector2(-118f - ease * 18f, -12f + MathF.Sin(Age * 10f) * 8f);
                SideSparkL.Rotation += dt * 3.8f;
                SideSparkL.Scale = Vector2.One * (0.48f + 0.16f * MathF.Sin(t * MathF.PI));
                SideSparkL.Modulate = WithAlpha(SideSparkL.Modulate, alpha);
            }

            if (SideSparkR is not null && GodotObject.IsInstanceValid(SideSparkR))
            {
                SideSparkR.Position = new Vector2(118f + ease * 18f, -12f - MathF.Sin(Age * 10f) * 8f);
                SideSparkR.Rotation -= dt * 3.8f;
                SideSparkR.Scale = Vector2.One * (0.48f + 0.16f * MathF.Sin(t * MathF.PI));
                SideSparkR.Modulate = WithAlpha(SideSparkR.Modulate, alpha);
            }

            if (OrbitArcA is not null && OrbitArcB is not null)
            {
                var ptsA = new Vector2[16];
                var ptsB = new Vector2[16];
                for (int i = 0; i < 16; i++)
                {
                    float frac = i / 15f;
                    float ang = Age * 5.2f + frac * 2.3f;
                    float r = 98f + ease * 14f;
                    ptsA[i] = new Vector2(MathF.Cos(ang) * r, MathF.Sin(ang) * r * 0.56f);
                    ptsB[i] = new Vector2(MathF.Cos(ang + MathF.PI) * r, MathF.Sin(ang + MathF.PI) * r * 0.56f);
                }
                OrbitArcA.Points = ptsA;
                OrbitArcB.Points = ptsB;
                OrbitArcA.DefaultColor = WithAlpha(OrbitArcA.DefaultColor, alpha * 0.86f);
                OrbitArcB.DefaultColor = WithAlpha(OrbitArcB.DefaultColor, alpha * 0.86f);
            }

            StepMotes(Motes, dt, alpha);
        }
    }

    private sealed class FlaskRiseFx : ActiveFx
    {
        public required List<Sprite2D> Orbs;
        public required List<Sprite2D> Pops;
        public required List<Vector2> Bases;
        public required List<float> Delays;
        public required List<Mote> Motes;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            for (int i = 0; i < Orbs.Count; i++)
            {
                float oAge = Age - Delays[i];
                if (oAge < 0f)
                    continue;
                float ot = Math.Clamp(oAge / MathF.Max(0.24f, Duration - Delays[i]), 0f, 1f);
                Vector2 pos = Bases[i] + new Vector2(MathF.Sin(ot * MathF.PI) * 14f, -ot * 78f);

                if (ot < 0.56f)
                {
                    float lift = ot / 0.56f;
                    Orbs[i].Position = pos;
                    Orbs[i].Scale = Vector2.One * Mathf.Lerp(0.18f, 0.54f, 1f - MathF.Pow(1f - lift, 2f));
                    Orbs[i].Modulate = WithAlpha(Orbs[i].Modulate, MeixuVfxTextures.SmoothStep(0f, 0.25f, lift));
                    Pops[i].Modulate = WithAlpha(Pops[i].Modulate, 0f);
                }
                else
                {
                    float popT = (ot - 0.56f) / 0.44f;
                    Orbs[i].Modulate = WithAlpha(Orbs[i].Modulate, (1f - popT) * 0.55f);
                    Pops[i].Position = pos;
                    Pops[i].Scale = Vector2.One * Mathf.Lerp(0.22f, 1.04f, 1f - MathF.Pow(1f - popT, 3f));
                    Pops[i].Rotation += dt * 3.5f;
                    Pops[i].Modulate = WithAlpha(Pops[i].Modulate, 1f - popT);
                }
            }

            StepMotes(Motes, dt, MeixuVfxTextures.SmoothStep(0f, 0.16f, t) * (1f - MeixuVfxTextures.SmoothStep(0.55f, 1f, t)));
        }
    }

    private sealed class CatMortarFx : ActiveFx
    {
        public required Sprite2D AlchemyRing;
        private Node2D? _alchemyRingSquash;
        public required Sprite2D Paw;
        public required Sprite2D PulseRing;
        public required List<Mote> Motes;
        public int LastBeat;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.10f, t) * (1f - MeixuVfxTextures.SmoothStep(0.66f, 1f, t));

            _alchemyRingSquash ??= EnsurePerspectiveWrapper(AlchemyRing, new Vector2(1f, 0.40f), "AlchemyRingSquash");
            AlchemyRing.Rotation += dt * 2.8f;
            AlchemyRing.Scale = Vector2.One * 0.76f;
            AlchemyRing.Modulate = WithAlpha(AlchemyRing.Modulate, alpha * 0.88f);

            // 3 cheerful mortar-pounding beats
            float phase = t * 3f;
            int beat = Math.Min(2, (int)phase);
            float frac = phase - beat;
            float bounce = MathF.Abs(MathF.Sin(frac * MathF.PI));
            Paw.Position = new Vector2(0f, -54f + bounce * 38f);
            Paw.Scale = Vector2.One * (0.46f + (1f - bounce) * 0.08f);
            Paw.Modulate = WithAlpha(Paw.Modulate, alpha * 0.96f);

            if (beat > LastBeat)
            {
                LastBeat = beat;
                PulseRing.Scale = new Vector2(0.28f, 0.12f);
            }
            float pScale = Mathf.Lerp(0.28f, 1.05f, frac);
            PulseRing.Scale = new Vector2(pScale, pScale * 0.38f);
            PulseRing.Modulate = WithAlpha(PulseRing.Modulate, (1f - frac) * alpha * 0.90f);

            StepMotes(Motes, dt, alpha);
        }
    }

    private sealed class GlyphDrawFx : ActiveFx
    {
        public required Line2D StrokeLine;
        public required Sprite2D Glyph;
        public required Sprite2D FlashStar;
        public required List<Mote> Motes;
        public float Radius;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float drawT = Math.Clamp(t / 0.44f, 0f, 1f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.54f, 1f, t);

            int count = Math.Max(2, (int)(drawT * 28f));
            var pts = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float frac = i / 27f;
                float ang = -MathF.PI * 0.5f + frac * MathF.Tau * 1.15f;
                pts[i] = new Vector2(MathF.Cos(ang) * Radius, MathF.Sin(ang) * Radius * 0.86f);
            }
            StrokeLine.Points = pts;
            StrokeLine.DefaultColor = WithAlpha(StrokeLine.DefaultColor, MeixuVfxTextures.SmoothStep(0f, 0.12f, t) * fade * 0.92f);

            float gA = MeixuVfxTextures.SmoothStep(0.26f, 0.56f, t) * fade;
            Glyph.Scale = Vector2.One * Mathf.Lerp(0.45f, 0.92f, 1f - MathF.Pow(1f - Math.Clamp((t - 0.20f) / 0.42f, 0f, 1f), 3f));
            Glyph.Rotation += dt * 0.45f;
            Glyph.Modulate = WithAlpha(Glyph.Modulate, gA);

            float flashT = Math.Clamp((t - 0.40f) / 0.42f, 0f, 1f);
            FlashStar.Scale = Vector2.One * Mathf.Lerp(0.20f, 0.96f, 1f - MathF.Pow(1f - flashT, 3f));
            FlashStar.Modulate = WithAlpha(FlashStar.Modulate, flashT > 0f ? (1f - flashT) * 0.95f : 0f);

            StepMotes(Motes, dt, gA);
        }
    }

    private sealed class SpiralRibbonsFx : ActiveFx
    {
        public required Line2D[] Ribbons;
        public required Color[] Colors;
        public required List<Sprite2D> TargetStars;
        public required List<Mote> Motes;
        public float RadiusX;
        public float RadiusY;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.12f, t) * (1f - MeixuVfxTextures.SmoothStep(0.52f, 1f, t));
            float expand = Mathf.Lerp(0.58f, 1.18f, 1f - MathF.Pow(1f - t, 2.2f));

            for (int r = 0; r < Ribbons.Length; r++)
            {
                var pts = new Vector2[20];
                float phase = r * (MathF.Tau / Ribbons.Length) + Age * 8.2f;
                for (int i = 0; i < 20; i++)
                {
                    float frac = i / 19f;
                    float ang = phase + frac * 2.5f;
                    float yWave = MathF.Sin(frac * MathF.PI + r) * 32f - frac * 34f;
                    pts[i] = new Vector2(MathF.Cos(ang) * RadiusX * expand, MathF.Sin(ang) * RadiusY * expand + yWave);
                }
                Ribbons[r].Points = pts;
                Ribbons[r].DefaultColor = WithAlpha(Colors[r], alpha * 0.90f);
            }

            foreach (var sp in TargetStars)
            {
                if (!GodotObject.IsInstanceValid(sp))
                    continue;
                float st = Math.Clamp((t - 0.16f) / 0.68f, 0f, 1f);
                sp.Scale = Vector2.One * Mathf.Lerp(0.24f, 0.88f, 1f - MathF.Pow(1f - st, 3f));
                sp.Rotation += dt * 4.0f;
                sp.Modulate = WithAlpha(sp.Modulate, st > 0f ? (1f - st) * 0.95f : 0f);
            }

            StepMotes(Motes, dt, alpha);
        }
    }

    private sealed class PatrolArcFx : ActiveFx
    {
        public required Line2D ArcLine;
        public required List<Sprite2D> Beacons;
        public required Sprite2D ScoutPaw;
        public required List<Mote> Motes;
        public Vector2 StartLocal;
        public Vector2 EndLocal;
        public Vector2 ControlLocal;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float headS = 1f - MathF.Pow(1f - Math.Clamp(t / 0.62f, 0f, 1f), 2.0f);
            float tailS = MeixuVfxTextures.SmoothStep(0.32f, 0.96f, t);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.10f, t) * (1f - MeixuVfxTextures.SmoothStep(0.58f, 1f, t));

            if (headS > tailS + 0.01f && alpha > 0.01f)
            {
                var pts = new Vector2[20];
                for (int i = 0; i < 20; i++)
                {
                    float s = Mathf.Lerp(tailS, headS, i / 19f);
                    float u = 1f - s;
                    pts[i] = u * u * StartLocal + 2f * u * s * ControlLocal + s * s * EndLocal;
                }
                ArcLine.Points = pts;
                ArcLine.DefaultColor = WithAlpha(ArcLine.DefaultColor, alpha * 0.85f);
            }
            else
            {
                ArcLine.Points = [];
            }

            float pu = 1f - headS;
            ScoutPaw.Position = pu * pu * StartLocal + 2f * pu * headS * ControlLocal + headS * headS * EndLocal;
            ScoutPaw.Rotation = MathF.Sin(Age * 10f) * 0.18f;
            ScoutPaw.Scale = Vector2.One * 0.36f;
            ScoutPaw.Modulate = WithAlpha(ScoutPaw.Modulate, alpha);

            for (int i = 0; i < Beacons.Count; i++)
            {
                float bS = (i + 1f) / (Beacons.Count + 1f);
                float hitT = Math.Clamp((headS - bS + 0.12f) / 0.28f, 0f, 1f);
                float bA = hitT > 0f ? MathF.Sin(hitT * MathF.PI) * alpha : 0f;
                Beacons[i].Scale = Vector2.One * Mathf.Lerp(0.22f, 0.72f, hitT);
                Beacons[i].Rotation += dt * 3.0f;
                Beacons[i].Modulate = WithAlpha(Beacons[i].Modulate, bA);
            }

            StepMotes(Motes, dt, alpha);
        }
    }

    private sealed class VenomBloomFx : ActiveFx
    {
        public required Sprite2D ThornRing;
        public required Sprite2D WispA;
        public required Sprite2D WispB;
        public required List<Mote> Motes;
        public float BaseScale;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 2.8f);
            float alpha = MeixuVfxTextures.SmoothStep(0f, 0.12f, t) * (1f - MeixuVfxTextures.SmoothStep(0.45f, 1f, t));

            ThornRing.Rotation += dt * 2.1f;
            ThornRing.Scale = Vector2.One * Mathf.Lerp(BaseScale * 0.42f, BaseScale * 1.15f, ease);
            ThornRing.Modulate = WithAlpha(ThornRing.Modulate, alpha * 0.90f);

            WispA.Position = new Vector2(-12f + MathF.Sin(Age * 6f) * 8f, -12f - ease * 36f);
            WispA.Scale = new Vector2(BaseScale * 0.85f, BaseScale * 1.15f);
            WispA.Modulate = WithAlpha(WispA.Modulate, alpha * 0.92f);

            WispB.Position = new Vector2(14f - MathF.Cos(Age * 5f) * 10f, -6f - ease * 44f);
            WispB.Scale = new Vector2(BaseScale * 0.72f, BaseScale * 1.05f);
            WispB.Modulate = WithAlpha(WispB.Modulate, alpha * 0.84f);

            StepMotes(Motes, dt, alpha);
        }
    }

    private sealed class CatCradleFx : ActiveFx
    {
        public required Line2D[] Strands;
        public required Color[] Colors;
        public required Sprite2D CenterStar;
        public required List<Mote> Motes;
        public required Vector2[] BaseOffsets;

        public override void Step(float dt)
        {
            float t = Math.Clamp(Age / Duration, 0f, 1f);
            float weaveT = Math.Clamp(t / 0.62f, 0f, 1f);
            float collapseT = MeixuVfxTextures.SmoothStep(0.58f, 0.92f, t);
            float lineA = MeixuVfxTextures.SmoothStep(0f, 0.12f, t) * (1f - MeixuVfxTextures.SmoothStep(0.76f, 1f, t));
            float shrink = 1f - collapseT * 0.92f;
            float spin = Age * 3.4f;

            for (int i = 0; i < Strands.Length; i++)
            {
                int aIdx = i % BaseOffsets.Length;
                int bIdx = (i + 2) % BaseOffsets.Length;
                Vector2 p0 = BaseOffsets[aIdx].Rotated(spin) * shrink;
                Vector2 p2 = BaseOffsets[bIdx].Rotated(-spin * 0.75f) * shrink;
                Vector2 mid = (p0 + p2) * 0.5f + new Vector2(0f, MathF.Sin(Age * 14f + i) * 18f * shrink);

                var pts = new Vector2[14];
                for (int k = 0; k < 14; k++)
                {
                    float s = (k / 13f) * weaveT;
                    float u = 1f - s;
                    pts[k] = u * u * p0 + 2f * u * s * mid + s * s * p2;
                }
                Strands[i].Points = pts;
                Strands[i].DefaultColor = WithAlpha(Colors[i], lineA * 0.92f);
            }

            float starT = MeixuVfxTextures.SmoothStep(0.56f, 0.96f, t);
            CenterStar.Scale = Vector2.One * Mathf.Lerp(0.18f, 1.32f, 1f - MathF.Pow(1f - starT, 3f));
            CenterStar.Rotation += dt * 4.2f;
            CenterStar.Modulate = WithAlpha(CenterStar.Modulate, starT > 0f ? MathF.Sin(starT * MathF.PI) : 0f);

            StepMotes(Motes, dt, MeixuVfxTextures.SmoothStep(0.18f, 0.40f, t) * (1f - MeixuVfxTextures.SmoothStep(0.68f, 1f, t)));
        }
    }

    private sealed class PrismCannonFx : ActiveFx
    {
        public required ColorRect DimOverlay;
        public required Sprite2D Vignette;
        public required ColorRect FlashRect;
        public required Sprite2D ChargeRingA;
        public required Sprite2D ChargeRingB;
        private Node2D? _chargeRingASquash;
        private Node2D? _chargeRingBSquash;
        public required Sprite2D BeamSprite;
        public required Line2D CoreLine;
        public required List<Sprite2D> ImpactStars;
        public required List<Sprite2D> ImpactRings;
        public required List<Mote> Motes;
        public Vector2 StartLocal;
        public Vector2 EndLocal;
        public float ChargeDuration;
        public float BeamLength;
        public float BeamWidth;
        public float DimPeakAlpha;
        public bool Fired;

        public override void Step(float dt)
        {
            if (Age < ChargeDuration)
            {
                float ct = Age / MathF.Max(0.01f, ChargeDuration);
                DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, ct * DimPeakAlpha);
                Vignette.Modulate = WithAlpha(Vignette.Modulate, ct * 0.78f);

                _chargeRingASquash ??= EnsurePerspectiveWrapper(ChargeRingA, new Vector2(0.46f, 1f), "ChargeRingASquash");
                _chargeRingBSquash ??= EnsurePerspectiveWrapper(ChargeRingB, new Vector2(0.40f, 1f), "ChargeRingBSquash");
                ChargeRingA.Rotation += dt * 5.6f;
                ChargeRingB.Rotation -= dt * 4.4f;
                float sA = Mathf.Lerp(1.65f, 0.88f, ct * ct);
                float sB = Mathf.Lerp(1.22f, 0.62f, ct * ct);
                ChargeRingA.Scale = Vector2.One * sA;
                ChargeRingB.Scale = Vector2.One * sB;
                ChargeRingA.Modulate = WithAlpha(ChargeRingA.Modulate, ct * 0.96f);
                ChargeRingB.Modulate = WithAlpha(ChargeRingB.Modulate, ct * 0.92f);
                return;
            }

            if (!Fired)
            {
                Fired = true;
                TryScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
            }

            float impAge = Age - ChargeDuration;
            float impLife = MathF.Max(0.32f, Duration - ChargeDuration);
            float impT = Math.Clamp(impAge / impLife, 0f, 1f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.46f, 1f, impT);
            float beamLife = MeixuVfxTextures.SmoothStep(0f, 0.06f, impT) * (1f - MeixuVfxTextures.SmoothStep(0.42f, 0.88f, impT));

            DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, DimPeakAlpha * (1f - MeixuVfxTextures.SmoothStep(0.14f, 0.80f, impT)));
            Vignette.Modulate = WithAlpha(Vignette.Modulate, (1f - MeixuVfxTextures.SmoothStep(0.36f, 1f, impT)) * 0.82f);

            float flashA = MathF.Exp(-MathF.Pow(impT / 0.12f, 2f)) * 0.34f;
            FlashRect.Color = new Color(FlashRect.Color.R, FlashRect.Color.G, FlashRect.Color.B, flashA);

            _chargeRingASquash ??= EnsurePerspectiveWrapper(ChargeRingA, new Vector2(0.46f, 1f), "ChargeRingASquash");
            _chargeRingBSquash ??= EnsurePerspectiveWrapper(ChargeRingB, new Vector2(0.40f, 1f), "ChargeRingBSquash");
            ChargeRingA.Rotation += dt * 3.0f;
            ChargeRingB.Rotation -= dt * 3.6f;
            float ringFade = 1f - MeixuVfxTextures.SmoothStep(0.35f, 0.92f, impT);
            ChargeRingA.Scale = Vector2.One * Mathf.Lerp(0.92f, 1.48f, impT);
            ChargeRingB.Scale = Vector2.One * Mathf.Lerp(0.68f, 1.24f, impT);
            ChargeRingA.Modulate = WithAlpha(ChargeRingA.Modulate, ringFade * 0.92f);
            ChargeRingB.Modulate = WithAlpha(ChargeRingB.Modulate, ringFade * 0.86f);

            // Beam thickness punches wide then snaps thin into a hairline white-gold spark
            float widthMod = impT < 0.16f
                ? Mathf.Lerp(0.62f, 1.18f, impT / 0.16f)
                : Mathf.Lerp(1.18f, 0.12f, (impT - 0.16f) / 0.84f);
            BeamSprite.Scale = new Vector2(BeamWidth * widthMod / 256f, BeamLength / 256f);
            BeamSprite.Modulate = WithAlpha(BeamSprite.Modulate, beamLife);

            if (beamLife > 0.02f)
            {
                CoreLine.Points = [StartLocal, EndLocal];
                CoreLine.Width = 34f * widthMod;
                CoreLine.DefaultColor = WithAlpha(GleamCore, beamLife);
            }
            else
            {
                CoreLine.Points = [];
            }

            float impEase = 1f - MathF.Pow(1f - impT, 3f);
            foreach (var st in ImpactStars)
            {
                if (!GodotObject.IsInstanceValid(st))
                    continue;
                st.Scale = Vector2.One * Mathf.Lerp(0.42f, 2.25f, impEase);
                st.Rotation += dt * 2.4f;
                st.Modulate = WithAlpha(st.Modulate, beamLife);
            }
            foreach (var rg in ImpactRings)
            {
                if (!GodotObject.IsInstanceValid(rg))
                    continue;
                rg.Scale = Vector2.One * Mathf.Lerp(0.30f, 2.55f, impEase);
                rg.Modulate = WithAlpha(rg.Modulate, fade * 0.90f);
            }

            StepMotes(Motes, dt, fade);
        }
    }

    // ==================== BATCH 2 PUBLIC VFX ENTRY POINTS (16 CARDS + 3 POWERS) ====================

    /// <summary>1. 蔷薇音符 (RoseNote): tri-color musical staff ribbons + floating eighth notes &amp; rose petals (Tier 1).</summary>
    public static void PlayRoseNote(Player? player, Creature? target = null)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        Vector2 endGlobal = targetNode is not null
            ? ResolveGlobalAnchor(targetNode, waist: false)
            : ResolveGlobalTopClearance(casterNode) + new Vector2(0f, -12f);

        var root = CreateRoot(vfxContainer, "MeixuRoseNoteVfx", startGlobal, zIndex: 20);
        Vector2 endLocal = root.ToLocal(endGlobal);
        Vector2 dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Up;
        Vector2 normal = new(-dir.Y, dir.X);
        var addMat = CreateAdditiveMat();

        var ribbonA = CreateLine(14f, MeixuVfxTextures.TaperBeamCurve, RoseColor, addMat);
        var ribbonB = CreateLine(10f, MeixuVfxTextures.TaperBeamCurve, AetherColor, addMat);
        root.AddChild(ribbonA);
        root.AddChild(ribbonB);

        var notes = new List<Sprite2D>(3);
        Color[] noteColors = [RoseCore, GleamColor, AetherColor];
        for (int i = 0; i < 3; i++)
        {
            var note = new Sprite2D
            {
                Texture = MeixuVfxTextures.MusicNote,
                Material = addMat,
                Modulate = WithAlpha(noteColors[i], 0f),
            };
            root.AddChild(note);
            notes.Add(note);
        }

        var motes = SpawnBurstMotes(root, addMat, 10, usePetals: true, RoseColor, GleamColor, 100f, 300f, endLocal);
        RegisterFx(tree, new RibbonNotesFx
        {
            Root = root,
            RibbonA = ribbonA,
            RibbonB = ribbonB,
            Notes = notes,
            Motes = motes,
            EndLocal = endLocal,
            Normal = normal,
            WaveAmp = targetNode is not null ? 26f : 34f,
            TravelDuration = 0.24f,
            Duration = 0.56f,
        });
    }

    /// <summary>2. 毒蔷薇 (VenomRose): crisp snap + crimson-thorn projectile trailing neon-lime venom droplets (Tier 1).</summary>
    public static void PlayVenomRose(Player? player, Creature? target)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        Vector2 endGlobal = ResolveGlobalAnchor(targetNode!, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuVenomRoseVfx", startGlobal, zIndex: 20);
        Vector2 endLocal = root.ToLocal(endGlobal);
        Vector2 dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Right;
        Vector2 normal = new(-dir.Y, dir.X);
        var addMat = CreateAdditiveMat();

        var castCircle = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.4f, pulseSpeed: 4.5f),
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var outer = CreateLine(18f, MeixuVfxTextures.TaperBeamCurve, RoseColor, addMat);
        var core = CreateLine(6f, MeixuVfxTextures.CoreBeamCurve, VenomCore, addMat);
        var helix = CreateLine(10f, MeixuVfxTextures.TaperBeamCurve, VenomLime, addMat);
        root.AddChild(castCircle);
        root.AddChild(outer);
        root.AddChild(core);
        root.AddChild(helix);

        var impRoot = new Node2D { Position = endLocal, Visible = false };
        root.AddChild(impRoot);
        var slash1 = new Sprite2D { Texture = MeixuVfxTextures.AnimeSlash, Material = addMat, Rotation = -0.35f, Modulate = WithAlpha(VenomLime, 0f) };
        var ring = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(RoseColor, 0f) };
        impRoot.AddChild(slash1);
        impRoot.AddChild(ring);

        var motes = new List<Mote>(14);
        motes.AddRange(SpawnBurstMotes(impRoot, addMat, 8, usePetals: true, RoseColor, VenomLime, 160f, 440f));
        for (int i = 0; i < 6; i++)
        {
            float ang = NextSigned() * MathF.PI;
            Vector2 d = new(MathF.Cos(ang), MathF.Sin(ang));
            var drop = new Sprite2D
            {
                Texture = MeixuVfxTextures.VenomDrop,
                Material = addMat,
                Modulate = WithAlpha(VenomLime, 0f),
            };
            impRoot.AddChild(drop);
            motes.Add(new Mote
            {
                Sprite = drop,
                Pos = d * 12f,
                Vel = d * (150f + NextUnit() * 210f) + new Vector2(0f, -80f),
                Gravity = 360f,
                Drag = 2.8f,
                Spin = 0f,
                BaseScale = 0.28f + NextUnit() * 0.22f,
                Tint = i % 2 == 0 ? VenomLime : VenomEmerald,
                StreakVelocity = true,
            });
        }

        RegisterFx(tree, new BeamImpactFx
        {
            Root = root,
            OuterLine = outer,
            CoreLine = core,
            HelixLine = helix,
            CastCircle = castCircle,
            ImpactRoot = impRoot,
            ImpactSlash1 = slash1,
            ImpactRing = ring,
            Motes = motes,
            EndLocal = endLocal,
            Ctrl1 = endLocal * 0.30f + normal * -72f,
            Ctrl2 = endLocal * 0.72f + normal * 48f,
            Normal = normal,
            TravelDuration = 0.17f,
            WaveAmp = 10f,
            SlashScaleMax = 1.24f,
            CastScaleMax = 0.58f,
            Duration = 0.50f,
        });
    }

    /// <summary>3. 扫帚俯冲 (BroomDive): diagonal swoop wind arc from upper-left onto target + crisp landing ring (Tier 1).</summary>
    public static void PlayBroomDive(Player? player, Creature? target)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out _, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 targetGlobal = ResolveGlobalAnchor(targetNode!, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuBroomDiveVfx", targetGlobal, zIndex: 20);
        Vector2 startLocal = new(-340f, -260f);
        Vector2 endLocal = new(90f, 36f);
        var addMat = CreateAdditiveMat();

        var arcGlow = CreateLine(34f, MeixuVfxTextures.SweepArcCurve, GleamColor, addMat);
        var arcCore = CreateLine(12f, MeixuVfxTextures.CoreBeamCurve, RoseCore, addMat);
        var burst = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = Vector2.Zero, Modulate = WithAlpha(RoseColor, 0f) };
        root.AddChild(arcGlow);
        root.AddChild(arcCore);
        root.AddChild(burst);

        var motes = SpawnBurstMotes(root, addMat, 14, usePetals: true, RoseColor, GleamColor, 180f, 520f);
        RegisterFx(tree, new SweepWaveFx
        {
            Root = root,
            ArcGlow = arcGlow,
            ArcCore = arcCore,
            TargetBursts = [burst],
            Motes = motes,
            StartPt = startLocal,
            ControlPt = new Vector2(-95f, -38f),
            EndPt = endLocal,
            Duration = 0.44f,
        });
    }

    /// <summary>4. 瞬发咏唱 (QuickCast): ultra-snappy 0.34s crimson-gold finger-snap sparkle (Tier 1).</summary>
    public static void PlayQuickCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 snapGlobal = ResolveGlobalAnchor(casterNode, waist: true) + new Vector2(36f, -38f);
        var root = CreateRoot(vfxContainer, "MeixuQuickCastVfx", snapGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var star = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(GleamCore, 0f) };
        var ring1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(RoseColor, 0f) };
        var ring2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(ring2);
        root.AddChild(ring1);
        root.AddChild(star);

        var motes = SpawnBurstMotes(root, addMat, 8, usePetals: false, RoseColor, GleamColor, 120f, 340f);
        RegisterFx(tree, new QuickSnapFx
        {
            Root = root,
            Star = star,
            Ring1 = ring1,
            Ring2 = ring2,
            Motes = motes,
            MaxScale = 0.92f,
            Duration = 0.34f,
        });
    }

    /// <summary>4b. 瞬发咏唱 (QuickCast, AnyEnemy attack per DESIGN_TABLE C29): finger-snap burst + fast crimson-gold dart &amp; trailing note (Tier 1).</summary>
    public static void PlayQuickCast(Player? player, Creature? target)
    {
        PlayQuickCast(player);
        if (target is null || !TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true) + new Vector2(36f, -38f);
        Vector2 endGlobal = ResolveGlobalAnchor(targetNode!, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuQuickCastBoltVfx", startGlobal, zIndex: 20);
        Vector2 endLocal = root.ToLocal(endGlobal);
        Vector2 dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Right;
        Vector2 normal = new(-dir.Y, dir.X);
        var addMat = CreateAdditiveMat();

        var ribbonA = CreateLine(12f, MeixuVfxTextures.CoreBeamCurve, RoseColor, addMat);
        var ribbonB = CreateLine(5f, MeixuVfxTextures.CoreBeamCurve, GleamCore, addMat);
        var note = new Sprite2D { Texture = MeixuVfxTextures.MusicNote, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(ribbonA);
        root.AddChild(ribbonB);
        root.AddChild(note);

        var motes = SpawnBurstMotes(root, addMat, 8, usePetals: false, RoseColor, GleamColor, 140f, 360f, endLocal);
        RegisterFx(tree, new RibbonNotesFx
        {
            Root = root,
            RibbonA = ribbonA,
            RibbonB = ribbonB,
            Notes = [note],
            Motes = motes,
            EndLocal = endLocal,
            Normal = normal,
            WaveAmp = 14f,
            TravelDuration = 0.14f,
            Duration = 0.36f,
        });
    }

    /// <summary>5. 星辉脉冲 (GleamPulse): expanding twin concentric gold-and-cyan ground rings + enemy hit sparks (Tier 1).</summary>
    public static void PlayGleamPulse(Player? player, IEnumerable<Creature> targets)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 feetGlobal = ResolveGlobalFeet(casterNode);
        var root = CreateRoot(vfxContainer, "MeixuGleamPulseVfx", feetGlobal, zIndex: 18);
        var addMat = CreateAdditiveMat();

        var cIn = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.2f, pulseSpeed: 4.8f),
            Modulate = WithAlpha(GleamColor, 0f),
        };
        var cOut = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: -2.4f, pulseSpeed: 4.0f, phase: 0.7f),
            Modulate = WithAlpha(AetherColor, 0f),
        };
        var w1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        var w2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(AetherColor, 0f) };
        root.AddChild(cOut);
        root.AddChild(cIn);
        root.AddChild(w1);
        root.AddChild(w2);

        var pings = new List<Sprite2D>();
        foreach (var enemy in targets)
        {
            if (!enemy.IsAlive)
                continue;
            var node = room.GetCreatureNode(enemy);
            if (node is null || !GodotObject.IsInstanceValid(node))
                continue;
            var sp = new Sprite2D
            {
                Texture = MeixuVfxTextures.StarBurst,
                Material = addMat,
                Position = root.ToLocal(ResolveGlobalAnchor(node, waist: false)),
                Modulate = WithAlpha(GleamCore, 0f),
            };
            root.AddChild(sp);
            pings.Add(sp);
        }

        var motes = SpawnBurstMotes(root, addMat, 14, usePetals: false, GleamColor, AetherColor, 180f, 520f);
        RegisterFx(tree, new GroundPulseFx
        {
            Root = root,
            CircleInner = cIn,
            CircleOuter = cOut,
            Wave1 = w1,
            Wave2 = w2,
            TargetPings = pings,
            Motes = motes,
            MaxRingScale = 5.4f,
            MainColor = GleamColor,
            AccentColor = AetherColor,
            Duration = 0.56f,
        });
    }

    /// <summary>6. 荆棘鞭笞 (ThornLash): S-curve crimson thorny whip snap + diagonal slash &amp; rose petals (Tier 1).</summary>
    public static void PlayThornLash(Player? player, Creature? target)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        Vector2 endGlobal = ResolveGlobalAnchor(targetNode!, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuThornLashVfx", startGlobal, zIndex: 21);
        Vector2 endLocal = root.ToLocal(endGlobal);
        Vector2 dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Right;
        Vector2 normal = new(-dir.Y, dir.X);
        var addMat = CreateAdditiveMat();

        var lashOuter = CreateLine(20f, MeixuVfxTextures.SweepArcCurve, RoseColor, addMat);
        var lashCore = CreateLine(6f, MeixuVfxTextures.CoreBeamCurve, RoseCore, addMat);
        var slash = new Sprite2D
        {
            Texture = MeixuVfxTextures.AnimeSlash,
            Material = addMat,
            Position = endLocal,
            Rotation = -0.58f,
            Visible = false,
            Modulate = WithAlpha(RoseCore, 0f),
        };
        var ring = new Sprite2D
        {
            Texture = MeixuVfxTextures.ShockRing,
            Material = addMat,
            Position = endLocal,
            Visible = false,
            Modulate = WithAlpha(GleamColor, 0f),
        };
        root.AddChild(lashOuter);
        root.AddChild(lashCore);
        root.AddChild(slash);
        root.AddChild(ring);

        var motes = SpawnBurstMotes(root, addMat, 12, usePetals: true, RoseColor, GleamColor, 180f, 480f, endLocal);
        RegisterFx(tree, new ThornLashFx
        {
            Root = root,
            LashOuter = lashOuter,
            LashCore = lashCore,
            ImpactSlash = slash,
            ImpactRing = ring,
            Motes = motes,
            EndLocal = endLocal,
            Normal = normal,
            WhipAmp = 68f,
            Duration = 0.46f,
        });
    }

    /// <summary>7. 秘能晶幕 (ArcanaWard): faceted octagonal crystal ward dome + twin crimson deflection sparks (Tier 1).</summary>
    public static void PlayArcanaWard(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        Vector2 feetGlobal = ResolveGlobalFeet(casterNode);
        var root = CreateRoot(vfxContainer, "MeixuArcanaWardVfx", centerGlobal, zIndex: 19);
        var addMat = CreateAdditiveMat();

        var dome = new Sprite2D
        {
            Texture = MeixuVfxTextures.CrystalWard,
            Material = MeixuVfxTextures.CreateShieldFlowMaterial(GleamColor, flowSpeed: 2.2f, phase: 0.3f),
            Modulate = WithAlpha(AetherCore, 0f),
        };
        var haloRing = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 2.4f, pulseSpeed: 3.8f),
            Position = root.ToLocal(feetGlobal),
            Modulate = WithAlpha(AetherColor, 0f),
        };
        var sparkL = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(RoseColor, 0f) };
        var sparkR = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(RoseColor, 0f) };
        root.AddChild(haloRing);
        root.AddChild(dome);
        root.AddChild(sparkL);
        root.AddChild(sparkR);

        var motes = SpawnRisingMotes(root, addMat, 10, usePetals: false, useDrops: false, AetherColor, GleamColor);
        RegisterFx(tree, new WardEmblemFx
        {
            Root = root,
            Emblem = dome,
            HaloRing = haloRing,
            SideSparkL = sparkL,
            SideSparkR = sparkR,
            OrbitArcA = null,
            OrbitArcB = null,
            Motes = motes,
            BaseScale = 1.06f,
            IsEmblemFlat = false,
            Duration = 0.56f,
        });
    }

    /// <summary>8. 瓶装星光 (BottledStarlight): 3 amber starlight flask orbs rise &amp; pop sequentially (Tier 1).</summary>
    public static void PlayBottledStarlight(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuBottledStarlightVfx", centerGlobal, zIndex: 19);
        var addMat = CreateAdditiveMat();

        var bases = new List<Vector2> { new(-56f, 22f), new(0f, 34f), new(56f, 22f) };
        var delays = new List<float> { 0.00f, 0.07f, 0.14f };
        var orbs = new List<Sprite2D>(3);
        var pops = new List<Sprite2D>(3);

        for (int i = 0; i < 3; i++)
        {
            var orb = new Sprite2D { Texture = MeixuVfxTextures.RuneOrb, Material = addMat, Position = bases[i], Modulate = WithAlpha(AmberStar, 0f) };
            var pop = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Position = bases[i], Modulate = WithAlpha(GleamCore, 0f) };
            root.AddChild(orb);
            root.AddChild(pop);
            orbs.Add(orb);
            pops.Add(pop);
        }

        var motes = SpawnRisingMotes(root, addMat, 14, usePetals: false, useDrops: true, AmberStar, GleamCore);
        RegisterFx(tree, new FlaskRiseFx
        {
            Root = root,
            Orbs = orbs,
            Pops = pops,
            Bases = bases,
            Delays = delays,
            Motes = motes,
            Duration = 0.62f,
        });
    }

    /// <summary>9. 猫猫捣药 (CatMortar): familiar paw rhythmically pounds 3 times inside a small alchemy ring (Tier 1).</summary>
    public static void PlayCatMortar(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 mortarGlobal = ResolveGlobalAnchor(casterNode, waist: true) + new Vector2(68f, 34f);
        var root = CreateRoot(vfxContainer, "MeixuCatMortarVfx", mortarGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var ring = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 2.8f, pulseSpeed: 5.0f),
            Modulate = WithAlpha(EmeraldThorn, 0f),
        };
        var pulse = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        var paw = new Sprite2D { Texture = MeixuVfxTextures.FamiliarPaw, Material = addMat, Modulate = WithAlpha(RoseCore, 0f) };
        root.AddChild(ring);
        root.AddChild(pulse);
        root.AddChild(paw);

        var motes = SpawnRisingMotes(root, addMat, 14, usePetals: true, useDrops: true, EmeraldThorn, GleamColor);
        RegisterFx(tree, new CatMortarFx
        {
            Root = root,
            AlchemyRing = ring,
            Paw = paw,
            PulseRing = pulse,
            Motes = motes,
            LastBeat = -1,
            Duration = 0.60f,
        });
    }

    /// <summary>9b. 猫猫研钵 (CatMortar, AllEnemies skill per DESIGN_TABLE C34): mortar beats + toxic herb splash on all living enemies (Tier 1).</summary>
    public static void PlayCatMortar(Player? player, IEnumerable<Creature>? targets)
    {
        PlayCatMortar(player);
        if (targets is null || !TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;

        var room = NCombatRoom.Instance!;
        foreach (var enemy in targets)
        {
            if (!enemy.IsAlive)
                continue;
            var node = room.GetCreatureNode(enemy);
            if (node is not null && GodotObject.IsInstanceValid(node))
                SpawnVenomBloomAt(vfxContainer, tree, node, scale: 0.78f, duration: 0.48f, dropCount: 7);
        }
    }

    /// <summary>10. 序章手记 (PrologueScribe): golden ink stroke draws a glowing crimson rose glyph above Meixu (Tier 1).</summary>
    public static void PlayPrologueScribe(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(0f, -20f);
        var root = CreateRoot(vfxContainer, "MeixuPrologueScribeVfx", topGlobal, zIndex: 21);
        var addMat = CreateAdditiveMat();

        var stroke = CreateLine(6f, MeixuVfxTextures.CoreBeamCurve, GleamColor, addMat);
        var glyph = new Sprite2D { Texture = MeixuVfxTextures.QuillGlyph, Material = addMat, Modulate = WithAlpha(RoseColor, 0f) };
        var flash = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(GleamCore, 0f) };
        root.AddChild(glyph);
        root.AddChild(stroke);
        root.AddChild(flash);

        var motes = SpawnBurstMotes(root, addMat, 10, usePetals: true, RoseColor, GleamColor, 80f, 240f);
        RegisterFx(tree, new GlyphDrawFx
        {
            Root = root,
            StrokeLine = stroke,
            Glyph = glyph,
            FlashStar = flash,
            Motes = motes,
            Radius = 56f,
            Duration = 0.60f,
        });
    }

    /// <summary>11. 星尘旋舞 (StardustTwirl): tri-color spiraling ribbons swirl around Meixu + optional target pings (Tier 1).</summary>
    public static void PlayStardustTwirl(Player? player, IEnumerable<Creature>? targets = null)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuStardustTwirlVfx", centerGlobal, zIndex: 19);
        var addMat = CreateAdditiveMat();

        Color[] cols = [RoseColor, GleamColor, AetherColor];
        var ribbons = new Line2D[3];
        for (int i = 0; i < 3; i++)
        {
            var ln = CreateLine(12f, MeixuVfxTextures.TaperBeamCurve, cols[i], addMat);
            root.AddChild(ln);
            ribbons[i] = ln;
        }

        var tStars = new List<Sprite2D>();
        if (targets is not null && NCombatRoom.Instance is { } room)
        {
            foreach (var enemy in targets)
            {
                if (!enemy.IsAlive)
                    continue;
                var node = room.GetCreatureNode(enemy);
                if (node is null || !GodotObject.IsInstanceValid(node))
                    continue;
                var sp = new Sprite2D
                {
                    Texture = MeixuVfxTextures.FourPointStar,
                    Material = addMat,
                    Position = root.ToLocal(ResolveGlobalAnchor(node, waist: false)),
                    Modulate = WithAlpha(GleamCore, 0f),
                };
                root.AddChild(sp);
                tStars.Add(sp);
            }
        }

        var motes = SpawnBurstMotes(root, addMat, 14, usePetals: true, RoseColor, AetherColor, 140f, 380f);
        RegisterFx(tree, new SpiralRibbonsFx
        {
            Root = root,
            Ribbons = ribbons,
            Colors = cols,
            TargetStars = tStars,
            Motes = motes,
            RadiusX = 112f,
            RadiusY = 48f,
            Duration = 0.58f,
        });
    }

    /// <summary>12a. 魔力圣盾 (ManaAegis cast): kite rose emblem shield + twin orbiting cyan water-mana arcs (Tier 1).</summary>
    public static void PlayManaAegisCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        Vector2 feetGlobal = ResolveGlobalFeet(casterNode);
        var root = CreateRoot(vfxContainer, "MeixuManaAegisCastVfx", centerGlobal, zIndex: 19);
        var addMat = CreateAdditiveMat();

        var emblem = new Sprite2D
        {
            Texture = MeixuVfxTextures.AegisEmblem,
            Material = MeixuVfxTextures.CreateShieldFlowMaterial(AetherColor, flowSpeed: 2.6f, phase: 0.2f),
            Modulate = WithAlpha(GleamColor, 0f),
        };
        var ring = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 2.2f, pulseSpeed: 3.6f),
            Position = root.ToLocal(feetGlobal),
            Modulate = WithAlpha(AetherColor, 0f),
        };
        var arcA = CreateLine(12f, MeixuVfxTextures.TaperBeamCurve, AetherColor, addMat);
        var arcB = CreateLine(12f, MeixuVfxTextures.TaperBeamCurve, GleamColor, addMat);
        root.AddChild(ring);
        root.AddChild(emblem);
        root.AddChild(arcA);
        root.AddChild(arcB);

        var motes = SpawnRisingMotes(root, addMat, 12, usePetals: true, useDrops: false, AetherColor, GleamColor);
        RegisterFx(tree, new WardEmblemFx
        {
            Root = root,
            Emblem = emblem,
            HaloRing = ring,
            SideSparkL = null,
            SideSparkR = null,
            OrbitArcA = arcA,
            OrbitArcB = arcB,
            Motes = motes,
            BaseScale = 0.88f,
            IsEmblemFlat = true,
            Duration = 0.58f,
        });
    }

    /// <summary>12b. 魔力圣盾 (ManaAegis proc): subtle cyan-gold crest flash on Block trigger (Tier 1).</summary>
    public static void PlayManaAegisProc(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuManaAegisProcVfx", centerGlobal, zIndex: 18);
        var addMat = CreateAdditiveMat();

        var star = new Sprite2D { Texture = MeixuVfxTextures.AegisEmblem, Material = MeixuVfxTextures.CreateShieldFlowMaterial(AetherColor, 3.0f), Modulate = WithAlpha(AetherCore, 0f) };
        var ring1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(AetherColor, 0f) };
        var ring2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        root.AddChild(ring2);
        root.AddChild(ring1);
        root.AddChild(star);

        var motes = SpawnBurstMotes(root, addMat, 6, usePetals: false, AetherColor, GleamColor, 70f, 190f);
        RegisterFx(tree, new QuickSnapFx
        {
            Root = root,
            Star = star,
            Ring1 = ring1,
            Ring2 = ring2,
            Motes = motes,
            MaxScale = 0.62f,
            Duration = 0.36f,
        });
    }

    /// <summary>13a. 使魔巡哨 (FamiliarPatrol cast): overhead patrol arc lighting 3 brass telescope star beacons (Tier 1).</summary>
    public static void PlayFamiliarPatrolCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(0f, -14f);
        var root = CreateRoot(vfxContainer, "MeixuFamiliarPatrolCastVfx", topGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var arc = CreateLine(8f, MeixuVfxTextures.TaperBeamCurve, BrassGold, addMat);
        var paw = new Sprite2D { Texture = MeixuVfxTextures.FamiliarPaw, Material = addMat, Modulate = WithAlpha(GleamCore, 0f) };
        root.AddChild(arc);
        root.AddChild(paw);

        var beacons = new List<Sprite2D>(3);
        Vector2 startL = new(-106f, 22f);
        Vector2 ctrlL = new(0f, -54f);
        Vector2 endL = new(106f, 22f);
        for (int i = 0; i < 3; i++)
        {
            float s = (i + 1f) / 4f;
            float u = 1f - s;
            Vector2 p = u * u * startL + 2f * u * s * ctrlL + s * s * endL;
            var sp = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Position = p, Modulate = WithAlpha(BrassGold, 0f) };
            root.AddChild(sp);
            beacons.Add(sp);
        }

        var motes = SpawnBurstMotes(root, addMat, 8, usePetals: false, BrassGold, AetherColor, 70f, 180f);
        RegisterFx(tree, new PatrolArcFx
        {
            Root = root,
            ArcLine = arc,
            Beacons = beacons,
            ScoutPaw = paw,
            Motes = motes,
            StartLocal = startL,
            ControlLocal = ctrlL,
            EndLocal = endL,
            Duration = 0.56f,
        });
    }

    /// <summary>13b. 使魔巡哨 (FamiliarPatrol proc): brass spyglass star ping + optional delicate tracer to target (Tier 1).</summary>
    public static void PlayFamiliarPatrolProc(Player? player, Creature? target = null)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(28f, -10f);
        var root = CreateRoot(vfxContainer, "MeixuFamiliarPatrolProcVfx", topGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var star = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(BrassGold, 0f) };
        var ring1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(GleamColor, 0f) };
        var ring2 = new Sprite2D { Texture = MeixuVfxTextures.FamiliarPaw, Material = addMat, Modulate = WithAlpha(RoseCore, 0f) };
        root.AddChild(ring1);
        root.AddChild(ring2);
        root.AddChild(star);

        var motes = SpawnBurstMotes(root, addMat, 6, usePetals: false, BrassGold, GleamCore, 65f, 190f);
        RegisterFx(tree, new QuickSnapFx
        {
            Root = root,
            Star = star,
            Ring1 = ring1,
            Ring2 = ring2,
            Motes = motes,
            MaxScale = 0.58f,
            Duration = 0.36f,
        });

        if (targetNode is not null)
        {
            var tRoot = CreateRoot(vfxContainer, "MeixuPatrolTraceVfx", topGlobal, zIndex: 19);
            Vector2 tLocal = tRoot.ToLocal(ResolveGlobalAnchor(targetNode, waist: false));
            var trace = CreateLine(4f, MeixuVfxTextures.CoreBeamCurve, BrassGold, addMat);
            var dummy = CreateLine(2f, MeixuVfxTextures.CoreBeamCurve, Colors.Transparent, addMat);
            tRoot.AddChild(trace);
            tRoot.AddChild(dummy);

            RegisterFx(tree, new RibbonNotesFx
            {
                Root = tRoot,
                RibbonA = trace,
                RibbonB = dummy,
                Notes = [],
                Motes = [],
                EndLocal = tLocal,
                Normal = Vector2.Up,
                WaveAmp = 10f,
                TravelDuration = 0.16f,
                Duration = 0.34f,
            });
        }
    }

    /// <summary>14. 绽放之毒 (BloomingVenom cast, Self power per DESIGN_TABLE C39): crimson thorn crown + venom wisp around Meixu (Tier 1).</summary>
    public static void PlayBloomingVenomCast(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuBloomingVenomSelfVfx", centerGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var thornCrown = new Sprite2D
        {
            Texture = MeixuVfxTextures.ThornCrown,
            Material = addMat,
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var wispA = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreateVenomWispMaterial(VenomLime, flowSpeed: 2.6f, phase: 0.1f),
            Modulate = WithAlpha(VenomEmerald, 0f),
        };
        var wispB = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreateVenomWispMaterial(VenomCore, flowSpeed: 3.2f, phase: 1.1f),
            Modulate = WithAlpha(VenomLime, 0f),
        };
        root.AddChild(thornCrown);
        root.AddChild(wispA);
        root.AddChild(wispB);

        var motes = SpawnRisingMotes(root, addMat, 12, usePetals: true, useDrops: true, VenomLime, RoseColor);
        RegisterFx(tree, new VenomBloomFx
        {
            Root = root,
            ThornRing = thornCrown,
            WispA = wispA,
            WispB = wispB,
            Motes = motes,
            BaseScale = 0.94f,
            Duration = 0.56f,
        });
    }

    /// <summary>14a. 毒焰绽放 (BloomingVenom cast, AOE): crimson thorn rings + shader-animated lime venom wisps (Tier 1).</summary>
    public static void PlayBloomingVenomCast(Player? player, IEnumerable<Creature> targets)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;
        var room = NCombatRoom.Instance!;
        foreach (var enemy in targets)
        {
            if (!enemy.IsAlive)
                continue;
            var node = room.GetCreatureNode(enemy);
            if (node is not null && GodotObject.IsInstanceValid(node))
                SpawnVenomBloomAt(vfxContainer, tree, node, scale: 0.92f, duration: 0.54f, dropCount: 8);
        }
    }

    /// <summary>14b. 毒焰绽放 (BloomingVenom cast, single target).</summary>
    public static void PlayBloomingVenomCast(Player? player, Creature? target)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out _, out var targetNode))
            return;
        SpawnVenomBloomAt(vfxContainer, tree, targetNode!, scale: 1.02f, duration: 0.54f, dropCount: 10);
    }

    /// <summary>14c. 毒焰绽放 (BloomingVenom proc, single target): compact chest-anchored venom wisp + petals avoiding enemy intents (Tier 1).</summary>
    public static void PlayBloomingVenomProc(Creature? target)
    {
        if (target is null || !target.IsAlive || Engine.GetMainLoop() is not SceneTree tree)
            return;
        var room = NCombatRoom.Instance;
        var container = room?.CombatVfxContainer;
        var targetNode = room?.GetCreatureNode(target);
        if (room is null || container is null || targetNode is null
            || !GodotObject.IsInstanceValid(room) || !GodotObject.IsInstanceValid(container) || !GodotObject.IsInstanceValid(targetNode))
        {
            return;
        }
        SpawnVenomBloomAt(container, tree, targetNode, scale: 0.72f, duration: 0.42f, dropCount: 6);
    }

    /// <summary>14d. 绽放之毒 (BloomingVenom proc, AllEnemies on Rose inscription per DESIGN_TABLE): compact chest venom blooms on all living enemies (Tier 1).</summary>
    public static void PlayBloomingVenomProc(IEnumerable<Creature> targets)
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
            return;
        var room = NCombatRoom.Instance;
        var container = room?.CombatVfxContainer;
        if (room is null || container is null || !GodotObject.IsInstanceValid(room) || !GodotObject.IsInstanceValid(container))
            return;

        foreach (var enemy in targets)
        {
            if (!enemy.IsAlive)
                continue;
            var node = room.GetCreatureNode(enemy);
            if (node is not null && GodotObject.IsInstanceValid(node))
                SpawnVenomBloomAt(container, tree, node, scale: 0.68f, duration: 0.42f, dropCount: 5);
        }
    }

    private static void SpawnVenomBloomAt(Control vfxContainer, SceneTree tree, NCreature targetNode, float scale, float duration, int dropCount)
    {
        MeixuVfxTextures.EnsureBuilt();
        // Strictly anchored at chest center so enemy intents above and HP bar below stay completely clear
        Vector2 chestGlobal = ResolveGlobalAnchor(targetNode, waist: false);
        var root = CreateRoot(vfxContainer, "MeixuVenomBloomVfx", chestGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var thornRing = new Sprite2D
        {
            Texture = MeixuVfxTextures.QuillGlyph,
            Material = addMat,
            Modulate = WithAlpha(RoseColor, 0f),
        };
        var wispA = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreateVenomWispMaterial(VenomLime, flowSpeed: 2.8f, phase: 0.2f),
            Modulate = WithAlpha(VenomEmerald, 0f),
        };
        var wispB = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreateVenomWispMaterial(VenomCore, flowSpeed: 3.4f, phase: 1.4f),
            Modulate = WithAlpha(VenomLime, 0f),
        };
        root.AddChild(thornRing);
        root.AddChild(wispA);
        root.AddChild(wispB);

        var motes = SpawnBurstMotes(root, addMat, dropCount, usePetals: true, RoseColor, VenomLime, 90f, 260f);
        for (int i = 0; i < 4; i++)
        {
            var drop = new Sprite2D { Texture = MeixuVfxTextures.VenomDrop, Material = addMat, Modulate = WithAlpha(VenomLime, 0f) };
            root.AddChild(drop);
            motes.Add(new Mote
            {
                Sprite = drop,
                Pos = new Vector2(NextSigned() * 34f, 6f),
                Vel = new Vector2(NextSigned() * 48f, -(140f + NextUnit() * 140f)),
                Gravity = 60f,
                Drag = 2.0f,
                Spin = 0f,
                BaseScale = 0.24f + NextUnit() * 0.16f,
                Tint = i % 2 == 0 ? VenomLime : VenomCore,
            });
        }

        RegisterFx(tree, new VenomBloomFx
        {
            Root = root,
            ThornRing = thornRing,
            WispA = wispA,
            WispB = wispB,
            Motes = motes,
            BaseScale = scale,
            Duration = duration,
        });
    }

    /// <summary>15a. 星光魔炮 (StarlightCannon, single target): Tier-2 3-phase anime prismatic rail-cannon climax.</summary>
    public static void PlayStarlightCannonFinisher(Player? player, Creature? target)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;
        SpawnStarlightCannonCore(vfxContainer, tree, casterNode, [targetNode!]);
    }

    /// <summary>15b. 星光魔炮 (StarlightCannon, AOE): Tier-2 3-phase anime prismatic rail-cannon sweeping across all targets.</summary>
    public static void PlayStarlightCannonAoeFinisher(Player? player, IEnumerable<Creature> targets)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        var room = NCombatRoom.Instance!;
        var nodes = new List<NCreature>();
        foreach (var e in targets)
        {
            if (!e.IsAlive)
                continue;
            var n = room.GetCreatureNode(e);
            if (n is not null && GodotObject.IsInstanceValid(n))
                nodes.Add(n);
        }
        SpawnStarlightCannonCore(vfxContainer, tree, casterNode, nodes);
    }

    private static void SpawnStarlightCannonCore(Control vfxContainer, SceneTree tree, NCreature casterNode, List<NCreature> targetNodes)
    {
        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true) + new Vector2(46f, -8f);
        var root = CreateRoot(vfxContainer, "MeixuStarlightCannonClimax", Vector2.Zero, zIndex: 25);
        Vector2 startLocal = root.ToLocal(startGlobal);
        Vector2 aimLocal = targetNodes.Count > 0
            ? root.ToLocal(ResolveGlobalAnchor(targetNodes[0], waist: false))
            : new Vector2(screenSize.X * 0.78f, startLocal.Y);
        Vector2 dir = (aimLocal - startLocal).LengthSquared() > 1f ? (aimLocal - startLocal).Normalized() : Vector2.Right;
        float beamLen = MathF.Max(screenSize.X * 0.92f, (aimLocal - startLocal).Length() + 420f);
        Vector2 endLocal = startLocal + dir * beamLen;
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.03f, 0.03f, 0.09f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(0.18f, 0.14f, 0.36f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, new Color(1.00f, 0.94f, 0.72f, 0f));
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);

        float beamAngle = MathF.Atan2(dir.Y, dir.X);
        var ringA = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 4.8f, pulseSpeed: 6.2f),
            Position = startLocal,
            Rotation = beamAngle,
            Modulate = WithAlpha(GleamColor, 0f),
        };
        var ringB = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: -4.2f, pulseSpeed: 5.5f, phase: 0.5f),
            Position = startLocal + dir * 32f,
            Rotation = beamAngle,
            Modulate = WithAlpha(AetherColor, 0f),
        };

        // MagicPillar flows along Y axis, so rotate by beamAngle - PI/2 (or +PI/2) so ribbons blast forward from caster
        var beamSprite = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreatePrismBeamMaterial(AetherColor, RoseColor, scrollSpeed: 6.8f),
            Centered = false,
            Offset = new Vector2(-128f, -256f),
            Position = startLocal,
            Rotation = beamAngle + MathF.PI * 0.5f,
            Modulate = WithAlpha(Colors.White, 0f),
        };
        var coreLine = CreateLine(32f, MeixuVfxTextures.CoreBeamCurve, GleamCore, addMat);

        root.AddChild(beamSprite);
        root.AddChild(coreLine);
        root.AddChild(ringA);
        root.AddChild(ringB);

        var impactStars = new List<Sprite2D>();
        var impactRings = new List<Sprite2D>();
        var motes = new List<Mote>();

        if (targetNodes.Count == 0)
        {
            Vector2 p = startLocal + dir * (screenSize.X * 0.45f);
            var st = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = p, Modulate = WithAlpha(GleamCore, 0f) };
            var rg = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = p, Modulate = WithAlpha(RoseColor, 0f) };
            root.AddChild(st);
            root.AddChild(rg);
            impactStars.Add(st);
            impactRings.Add(rg);
            motes.AddRange(SpawnBurstMotes(root, addMat, 26, usePetals: true, RoseColor, AetherColor, 240f, 820f, p));
        }
        else
        {
            foreach (var n in targetNodes)
            {
                Vector2 p = root.ToLocal(ResolveGlobalAnchor(n, waist: false));
                var st = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = p, Modulate = WithAlpha(GleamCore, 0f) };
                var rg = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = p, Modulate = WithAlpha(AetherColor, 0f) };
                root.AddChild(st);
                root.AddChild(rg);
                impactStars.Add(st);
                impactRings.Add(rg);
                motes.AddRange(SpawnBurstMotes(root, addMat, 14, usePetals: true, RoseColor, GleamColor, 220f, 760f, p));
            }
        }

        RegisterFx(tree, new PrismCannonFx
        {
            Root = root,
            DimOverlay = dim,
            Vignette = vig,
            FlashRect = flash,
            ChargeRingA = ringA,
            ChargeRingB = ringB,
            BeamSprite = beamSprite,
            CoreLine = coreLine,
            ImpactStars = impactStars,
            ImpactRings = impactRings,
            Motes = motes,
            StartLocal = startLocal,
            EndLocal = endLocal,
            ChargeDuration = 0.10f,
            BeamLength = beamLen,
            BeamWidth = 230f,
            DimPeakAlpha = 0.34f,
            Duration = 1.06f,
        });
    }

    /// <summary>16. 速织重构 (RapidReweave): tri-color cat's-cradle geometric weave converging to a bright center star (Tier 1).</summary>
    public static void PlayRapidReweave(Player? player)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        Vector2 topGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(0f, -18f);
        var root = CreateRoot(vfxContainer, "MeixuRapidReweaveVfx", topGlobal, zIndex: 21);
        var addMat = CreateAdditiveMat();

        Vector2[] offsets = new Vector2[6];
        for (int i = 0; i < 6; i++)
        {
            float a = i * (MathF.Tau / 6f);
            offsets[i] = new Vector2(MathF.Cos(a) * 76f, MathF.Sin(a) * 44f);
        }

        Color[] cols = [RoseColor, GleamColor, AetherColor, RoseColor, GleamColor, AetherColor];
        var strands = new Line2D[6];
        for (int i = 0; i < 6; i++)
        {
            var ln = CreateLine(6f, MeixuVfxTextures.CoreBeamCurve, cols[i], addMat);
            root.AddChild(ln);
            strands[i] = ln;
        }

        var centerStar = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(GleamCore, 0f) };
        root.AddChild(centerStar);

        var motes = SpawnBurstMotes(root, addMat, 12, usePetals: false, GleamColor, AetherColor, 90f, 260f);
        RegisterFx(tree, new CatCradleFx
        {
            Root = root,
            Strands = strands,
            Colors = cols,
            CenterStar = centerStar,
            Motes = motes,
            BaseOffsets = offsets,
            Duration = 0.56f,
        });
    }
}
