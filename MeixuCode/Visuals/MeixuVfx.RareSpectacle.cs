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
/// High-spectacle Japanese anime climax director for ALL 29 Rare &amp; Ancient Meixu cards.
/// Features card-art-inspired signature props (ClockGears, RoseLance, CastleSpires, MirageHalos,
/// TsunamiWave, Orbiting Relics) plus luminous musical staff ribbons, treble clefs, and floating notes.
/// Strictly obeys ZIndex = 0 (via CreateRoot), zero custom Godot Node subclasses,
/// zero external textures, and deterministic visual PRNG only.
/// </summary>
internal static partial class MeixuVfx
{
    private sealed class RareAwakeningFx : ActiveFx
    {
        public required ColorRect DimOverlay;
        public required ColorRect Speedlines;
        public required ColorRect FlashRect;
        public required Sprite2D GroundSeal;
        public required Sprite2D OuterSeal;
        private Node2D? _groundSquash;
        private Node2D? _outerSquash;
        public required Sprite2D BackHalo;
        public required Sprite2D Pillar;
        public required Sprite2D Flare;
        public required Sprite2D[] Rings;
        public required float[] RingDelays;
        public Sprite2D? Crown;
        public Sprite2D? Dome;
        public Sprite2D? Moon;
        public Sprite2D[]? OrbitProps;
        public float OrbitRadius = 150f;
        public float OrbitSpin = 2.6f;
        public bool OrbitSelfSpin = true;
        public Vector2 OrbitCenter;
        public Sprite2D[]? MirageHalos;
        public Sprite2D[]? CastleSpires;
        public Line2D[]? StaffLines;
        public Sprite2D[]? Clefs;
        public Vector2 StaffOrigin;
        public required List<Mote> Motes;
        public float ChargeDuration;
        public bool PlayBloomSfx;
        public bool Fired;

        public override void Step(float dt)
        {
            _groundSquash ??= EnsurePerspectiveWrapper(GroundSeal, new Vector2(1.26f, 0.38f), "RareAwakenGroundSquash");
            _outerSquash ??= EnsurePerspectiveWrapper(OuterSeal, new Vector2(1.26f, 0.38f), "RareAwakenOuterSquash");

            if (Age < ChargeDuration)
            {
                float ct = Age / MathF.Max(0.01f, ChargeDuration);
                DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, ct * 0.48f);
                Speedlines.Color = WithAlpha(Speedlines.Color, ct * 0.72f);
                GroundSeal.Rotation += dt * 5.2f;
                GroundSeal.Scale = Vector2.One * Mathf.Lerp(0.45f, 1.85f, ct);
                GroundSeal.Modulate = WithAlpha(GroundSeal.Modulate, ct * 0.94f);
                OuterSeal.Rotation -= dt * 4.4f;
                OuterSeal.Scale = Vector2.One * Mathf.Lerp(0.65f, 2.25f, ct);
                OuterSeal.Modulate = WithAlpha(OuterSeal.Modulate, ct * 0.78f);
                return;
            }

            if (!Fired)
            {
                Fired = true;
                TryScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                if (PlayBloomSfx)
                    MeixuAudio.PlayUltimateBloom(0.80f);
            }

            float impT = Math.Clamp((Age - ChargeDuration) / MathF.Max(0.28f, Duration - ChargeDuration), 0f, 1f);
            float ease = 1f - MathF.Pow(1f - impT, 3f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.44f, 1f, impT);

            DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, 0.48f * (1f - MeixuVfxTextures.SmoothStep(0.24f, 0.88f, impT)));
            Speedlines.Color = WithAlpha(Speedlines.Color, (1f - MeixuVfxTextures.SmoothStep(0.18f, 0.76f, impT)) * 0.86f);
            FlashRect.Color = new Color(FlashRect.Color.R, FlashRect.Color.G, FlashRect.Color.B, MathF.Exp(-MathF.Pow(impT / 0.14f, 2f)) * 0.44f);

            GroundSeal.Rotation += dt * 3.8f;
            GroundSeal.Scale = Vector2.One * Mathf.Lerp(1.85f, 2.45f, ease);
            GroundSeal.Modulate = WithAlpha(GroundSeal.Modulate, fade * 0.95f);

            OuterSeal.Rotation -= dt * 3.0f;
            OuterSeal.Scale = Vector2.One * Mathf.Lerp(2.25f, 2.95f, ease);
            OuterSeal.Modulate = WithAlpha(OuterSeal.Modulate, fade * 0.86f);

            BackHalo.Rotation += dt * 2.2f;
            BackHalo.Scale = Vector2.One * Mathf.Lerp(0.75f, 2.15f, ease);
            BackHalo.Modulate = WithAlpha(BackHalo.Modulate, fade * 0.78f);

            Pillar.Scale = new Vector2(Mathf.Lerp(1.05f, 1.72f, MathF.Exp(-MathF.Pow(impT / 0.34f, 2f))), 3.6f);
            Pillar.Modulate = WithAlpha(Pillar.Modulate, fade * 0.88f);

            float flareA = MathF.Exp(-MathF.Pow(impT / 0.22f, 2f));
            Flare.Scale = new Vector2(Mathf.Lerp(1.4f, 5.2f, ease), Mathf.Lerp(0.8f, 2.2f, ease));
            Flare.Modulate = WithAlpha(Flare.Modulate, flareA * 0.95f);

            for (int i = 0; i < Rings.Length; i++)
            {
                float rAge = (Age - ChargeDuration) - RingDelays[i];
                if (rAge < 0f || rAge > 0.62f)
                {
                    Rings[i].Modulate = WithAlpha(Rings[i].Modulate, 0f);
                    continue;
                }
                float rt = rAge / 0.62f;
                float rEase = 1f - MathF.Pow(1f - rt, 3f);
                Rings[i].Scale = Vector2.One * Mathf.Lerp(0.32f, 2.4f + i * 0.52f, rEase);
                Rings[i].Modulate = WithAlpha(Rings[i].Modulate, (1f - MeixuVfxTextures.SmoothStep(0.35f, 1f, rt)) * 0.85f);
            }

            if (Crown is not null && GodotObject.IsInstanceValid(Crown))
            {
                Crown.Scale = Vector2.One * Mathf.Lerp(0.45f, 1.42f, ease);
                Crown.Rotation += dt * 1.4f;
                Crown.Modulate = WithAlpha(Crown.Modulate, fade * 0.95f);
            }

            if (Dome is not null && GodotObject.IsInstanceValid(Dome))
            {
                Dome.Scale = Vector2.One * Mathf.Lerp(0.70f, 1.72f, ease);
                Dome.Modulate = WithAlpha(Dome.Modulate, fade * 0.84f);
            }

            if (Moon is not null && GodotObject.IsInstanceValid(Moon))
            {
                Moon.Scale = Vector2.One * Mathf.Lerp(0.65f, 1.65f, ease);
                Moon.Rotation -= dt * 0.9f;
                Moon.Modulate = WithAlpha(Moon.Modulate, fade * 0.92f);
            }

            if (OrbitProps is not null)
            {
                for (int i = 0; i < OrbitProps.Length; i++)
                {
                    var prop = OrbitProps[i];
                    if (prop is null || !GodotObject.IsInstanceValid(prop))
                        continue;
                    float ang = i * (MathF.Tau / OrbitProps.Length) + Age * OrbitSpin;
                    float rad = Mathf.Lerp(OrbitRadius * 0.45f, OrbitRadius, ease);
                    prop.Position = OrbitCenter + new Vector2(MathF.Cos(ang) * rad, MathF.Sin(ang) * rad * 0.54f);
                    if (OrbitSelfSpin)
                        prop.Rotation += ((i & 1) == 0 ? 1f : -1f) * dt * 4.2f;
                    prop.Scale = Vector2.One * Mathf.Lerp(0.36f, 0.96f, ease);
                    prop.Modulate = WithAlpha(prop.Modulate, fade * 0.96f);
                }
            }

            if (MirageHalos is not null)
            {
                for (int i = 0; i < MirageHalos.Length; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    MirageHalos[i].Position = OrbitCenter + new Vector2(side * Mathf.Lerp(40f, 165f, ease), -10f);
                    MirageHalos[i].Scale = Vector2.One * Mathf.Lerp(0.60f, 1.38f, ease);
                    MirageHalos[i].Rotation += side * dt * 2.4f;
                    MirageHalos[i].Modulate = WithAlpha(MirageHalos[i].Modulate, fade * 0.88f);
                }
            }

            if (CastleSpires is not null)
            {
                for (int i = 0; i < CastleSpires.Length; i++)
                {
                    float hScale = i == 1 ? 4.2f : 3.2f;
                    CastleSpires[i].Scale = new Vector2(Mathf.Lerp(0.45f, 1.15f, ease), hScale * Math.Clamp(impT * 2.8f, 0f, 1f));
                    CastleSpires[i].Modulate = WithAlpha(CastleSpires[i].Modulate, fade * 0.82f);
                }
            }

            StepMusicalStaff(StaffLines, Clefs, StaffOrigin, impT, Age, fade);
            StepMotes(Motes, dt, fade);
        }
    }

    private sealed class RareSkyCataclysmFx : ActiveFx
    {
        public required ColorRect DimOverlay;
        public required ColorRect Speedlines;
        public required ColorRect FlashRect;
        public required Sprite2D SkySeal;
        public required Sprite2D SkyOuter;
        private Node2D? _skySquash;
        private Node2D? _skyOuterSquash;
        public required Sprite2D Flare;
        public required Line2D[] SlashDarks;
        public required Line2D[] SlashGlows;
        public required Line2D[] SlashCores;
        public required Vector2[] SlashStarts;
        public required Vector2[] SlashEnds;
        public required float[] SlashDelays;
        public required Sprite2D[] ConstellationPts;
        public required Line2D ConstellationLink;
        public required Sprite2D[] Rings;
        public required float[] RingDelays;
        public Sprite2D? RoseLanceSprite;
        public Vector2 LanceStart;
        public Vector2 LanceEnd;
        public Line2D[]? TsunamiArcs;
        public Vector2 TsunamiCenter;
        public Line2D[]? StaffLines;
        public Sprite2D[]? Clefs;
        public Vector2 StaffOrigin;
        public required List<Mote> Motes;
        public float ChargeDuration;
        public bool HeavyShake;
        public bool PlayBloomSfx;
        public bool Fired;

        public override void Step(float dt)
        {
            _skySquash ??= EnsurePerspectiveWrapper(SkySeal, new Vector2(1.22f, 0.36f), "RareCataclysmSkySquash");
            _skyOuterSquash ??= EnsurePerspectiveWrapper(SkyOuter, new Vector2(1.22f, 0.36f), "RareCataclysmOuterSquash");

            if (Age < ChargeDuration)
            {
                float ct = Age / MathF.Max(0.01f, ChargeDuration);
                DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, ct * 0.52f);
                Speedlines.Color = WithAlpha(Speedlines.Color, ct * 0.78f);
                SkySeal.Rotation += dt * 6.0f;
                SkySeal.Scale = Vector2.One * Mathf.Lerp(0.55f, 2.25f, ct);
                SkySeal.Modulate = WithAlpha(SkySeal.Modulate, ct * 0.96f);
                SkyOuter.Rotation -= dt * 4.8f;
                SkyOuter.Scale = Vector2.One * Mathf.Lerp(0.75f, 2.75f, ct);
                SkyOuter.Modulate = WithAlpha(SkyOuter.Modulate, ct * 0.80f);
                return;
            }

            if (!Fired)
            {
                Fired = true;
                TryScreenShake(HeavyShake ? ShakeStrength.Strong : ShakeStrength.Medium, ShakeDuration.Short);
                if (PlayBloomSfx)
                    MeixuAudio.PlayUltimateBloom(0.88f);
            }

            float impT = Math.Clamp((Age - ChargeDuration) / MathF.Max(0.28f, Duration - ChargeDuration), 0f, 1f);
            float ease = 1f - MathF.Pow(1f - impT, 3f);
            float fade = 1f - MeixuVfxTextures.SmoothStep(0.42f, 1f, impT);

            DimOverlay.Color = new Color(DimOverlay.Color.R, DimOverlay.Color.G, DimOverlay.Color.B, 0.52f * (1f - MeixuVfxTextures.SmoothStep(0.24f, 0.88f, impT)));
            Speedlines.Color = WithAlpha(Speedlines.Color, (1f - MeixuVfxTextures.SmoothStep(0.20f, 0.78f, impT)) * 0.90f);
            FlashRect.Color = new Color(FlashRect.Color.R, FlashRect.Color.G, FlashRect.Color.B, MathF.Exp(-MathF.Pow(impT / 0.14f, 2f)) * 0.50f);

            SkySeal.Rotation += dt * 4.4f;
            SkySeal.Scale = Vector2.One * Mathf.Lerp(2.25f, 2.85f, ease);
            SkySeal.Modulate = WithAlpha(SkySeal.Modulate, fade * 0.95f);

            SkyOuter.Rotation -= dt * 3.4f;
            SkyOuter.Scale = Vector2.One * Mathf.Lerp(2.75f, 3.35f, ease);
            SkyOuter.Modulate = WithAlpha(SkyOuter.Modulate, fade * 0.85f);

            float flareA = MathF.Exp(-MathF.Pow(impT / 0.22f, 2f));
            Flare.Scale = new Vector2(Mathf.Lerp(1.6f, 6.4f, ease), Mathf.Lerp(0.9f, 2.6f, ease));
            Flare.Modulate = WithAlpha(Flare.Modulate, flareA);

            for (int i = 0; i < SlashCores.Length; i++)
            {
                float sAge = (Age - ChargeDuration) - SlashDelays[i];
                if (sAge < 0f || sAge > 0.44f)
                {
                    SlashDarks[i].Points = [];
                    SlashGlows[i].Points = [];
                    SlashCores[i].Points = [];
                    continue;
                }
                float st = sAge / 0.44f;
                float drawEnd = 1f - MathF.Pow(1f - Math.Clamp(st / 0.22f, 0f, 1f), 3f);
                float drawStart = MeixuVfxTextures.SmoothStep(0.32f, 1f, st);
                float sA = 1f - MeixuVfxTextures.SmoothStep(0.42f, 1f, st);

                if (drawEnd > drawStart + 0.02f)
                {
                    Vector2 p0 = SlashStarts[i].Lerp(SlashEnds[i], drawStart);
                    Vector2 p1 = SlashStarts[i].Lerp(SlashEnds[i], (drawStart + drawEnd) * 0.5f);
                    Vector2 p2 = SlashStarts[i].Lerp(SlashEnds[i], drawEnd);
                    Vector2[] pts = [p0, p1, p2];
                    SlashDarks[i].Points = pts;
                    SlashGlows[i].Points = pts;
                    SlashCores[i].Points = pts;
                    SlashDarks[i].DefaultColor = WithAlpha(DarkObsidian, sA * 0.88f);
                    SlashGlows[i].DefaultColor = WithAlpha(SlashGlows[i].DefaultColor, sA * 0.96f);
                    SlashCores[i].DefaultColor = WithAlpha(SlashCores[i].DefaultColor, sA);
                }
                else
                {
                    SlashDarks[i].Points = [];
                    SlashGlows[i].Points = [];
                    SlashCores[i].Points = [];
                }
            }

            if (RoseLanceSprite is not null && GodotObject.IsInstanceValid(RoseLanceSprite))
            {
                float lt = Math.Clamp(impT / 0.22f, 0f, 1f);
                float lEase = 1f - MathF.Pow(1f - lt, 3f);
                RoseLanceSprite.Position = LanceStart.Lerp(LanceEnd, lEase);
                RoseLanceSprite.Scale = Vector2.One * Mathf.Lerp(1.65f, 1.95f, lt);
                RoseLanceSprite.Modulate = WithAlpha(RoseLanceSprite.Modulate, 1f - MeixuVfxTextures.SmoothStep(0.48f, 1f, impT));
            }

            if (TsunamiArcs is not null)
            {
                float sweepX = Mathf.Lerp(-440f, 340f, ease);
                for (int w = 0; w < TsunamiArcs.Length; w++)
                {
                    var pts = new Vector2[16];
                    float yOff = (w - 1) * 56f;
                    for (int k = 0; k < 16; k++)
                    {
                        float f = k / 15f;
                        float ang = Mathf.Lerp(-1.1f, 1.4f, f);
                        pts[k] = TsunamiCenter + new Vector2(sweepX + MathF.Cos(ang) * (180f + w * 32f), yOff - MathF.Sin(ang) * (175f + w * 28f) + MathF.Sin(Age * 18f + f * 6f) * 14f);
                    }
                    TsunamiArcs[w].Points = pts;
                    TsunamiArcs[w].DefaultColor = WithAlpha(TsunamiArcs[w].DefaultColor, fade * 0.92f);
                }
            }

            float cA = MeixuVfxTextures.SmoothStep(0.02f, 0.16f, impT) * (1f - MeixuVfxTextures.SmoothStep(0.55f, 0.95f, impT));
            var ringPts = new Vector2[ConstellationPts.Length + 1];
            for (int i = 0; i < ConstellationPts.Length; i++)
            {
                ConstellationPts[i].Rotation += dt * 3.2f;
                ConstellationPts[i].Scale = Vector2.One * Mathf.Lerp(0.28f, 0.78f, ease);
                ConstellationPts[i].Modulate = WithAlpha(ConstellationPts[i].Modulate, cA);
                ringPts[i] = ConstellationPts[i].Position;
            }
            if (ConstellationPts.Length > 0)
            {
                ringPts[^1] = ringPts[0];
                ConstellationLink.Points = cA > 0.02f ? ringPts : [];
                ConstellationLink.DefaultColor = WithAlpha(ConstellationLink.DefaultColor, cA * 0.72f);
            }

            for (int i = 0; i < Rings.Length; i++)
            {
                float rAge = (Age - ChargeDuration) - RingDelays[i];
                if (rAge < 0f || rAge > 0.62f)
                {
                    Rings[i].Modulate = WithAlpha(Rings[i].Modulate, 0f);
                    continue;
                }
                float rt = rAge / 0.62f;
                float rEase = 1f - MathF.Pow(1f - rt, 3f);
                Rings[i].Scale = Vector2.One * Mathf.Lerp(0.36f, 2.75f + i * 0.58f, rEase);
                Rings[i].Modulate = WithAlpha(Rings[i].Modulate, (1f - MeixuVfxTextures.SmoothStep(0.32f, 1f, rt)) * 0.90f);
            }

            StepMusicalStaff(StaffLines, Clefs, StaffOrigin, impT, Age, fade);
            StepMotes(Motes, dt, fade);
        }
    }

    private static (Line2D[]? Lines, Sprite2D[]? Clefs) CreateMusicalStaff(
        Node2D root,
        CanvasItemMaterial addMat,
        Vector2 origin,
        Color primary,
        Color accent,
        bool enabled)
    {
        if (!enabled)
            return (null, null);

        var lines = new Line2D[3];
        for (int i = 0; i < 3; i++)
        {
            lines[i] = CreateLine(i == 1 ? 4.4f : 2.8f, MeixuVfxTextures.CoreBeamCurve, i == 1 ? GleamCore : (i == 0 ? primary : accent), addMat);
            root.AddChild(lines[i]);
        }

        var clefs = new Sprite2D[2];
        for (int i = 0; i < 2; i++)
        {
            clefs[i] = new Sprite2D
            {
                Texture = MeixuVfxTextures.TrebleClef,
                Material = addMat,
                Position = origin + new Vector2(i == 0 ? -240f : 240f, i == 0 ? -24f : 24f),
                Modulate = WithAlpha(i == 0 ? GleamCore : accent, 0f),
            };
            root.AddChild(clefs[i]);
        }
        return (lines, clefs);
    }

    private static void StepMusicalStaff(Line2D[]? lines, Sprite2D[]? clefs, Vector2 origin, float impT, float age, float fade)
    {
        if (lines is null || clefs is null)
            return;

        float expand = 1f - MathF.Pow(1f - Math.Clamp(impT / 0.34f, 0f, 1f), 3f);
        float halfSpan = Mathf.Lerp(90f, 440f, expand);
        for (int i = 0; i < lines.Length; i++)
        {
            var pts = new Vector2[22];
            float laneY = (i - 1) * 26f;
            for (int k = 0; k < 22; k++)
            {
                float f = k / 21f;
                float x = Mathf.Lerp(-halfSpan, halfSpan, f);
                float wave = MathF.Sin(f * MathF.Tau * 1.4f - age * 7.2f + i * 0.45f) * 32f;
                pts[k] = origin + new Vector2(x, laneY + wave);
            }
            lines[i].Points = pts;
            lines[i].DefaultColor = WithAlpha(lines[i].DefaultColor, fade * 0.88f);
        }

        for (int i = 0; i < clefs.Length; i++)
        {
            float side = i == 0 ? -1f : 1f;
            clefs[i].Position = origin + new Vector2(side * halfSpan * 0.62f, MathF.Sin(age * 4.5f + i * MathF.PI) * 24f);
            clefs[i].Scale = Vector2.One * Mathf.Lerp(0.45f, 1.05f, expand);
            clefs[i].Rotation = MathF.Sin(age * 3.8f + i) * 0.16f;
            clefs[i].Modulate = WithAlpha(clefs[i].Modulate, fade * 0.94f);
        }
    }

    private static void AddThemeMotes(
        Node2D root,
        CanvasItemMaterial addMat,
        List<Mote> motes,
        Vector2 origin,
        Color primary,
        Color accent,
        bool withPetals,
        bool withPages,
        bool withMusicNotes,
        bool withShards,
        bool withVenom,
        bool withBlades,
        int noteCount)
    {
        void SpawnExtra(Texture2D tex, int count, float minSpd, float maxSpd, float scale, bool additive)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = (MathF.Tau * i / Math.Max(1, count)) + NextSigned() * 0.42f;
                float spd = Mathf.Lerp(minSpd, maxSpd, NextUnit());
                Color tint = (i & 1) == 0 ? primary : accent;
                var sp = new Sprite2D
                {
                    Texture = tex,
                    Material = additive ? addMat : null,
                    Position = origin,
                    Modulate = WithAlpha(tint, 0f),
                };
                root.AddChild(sp);
                motes.Add(new Mote
                {
                    Sprite = sp,
                    Pos = origin,
                    Vel = new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * spd,
                    Gravity = additive ? 45f : 140f,
                    Drag = 3.0f,
                    Spin = ((i & 1) == 0 ? 1f : -1f) * (4.2f + NextUnit() * 6.5f),
                    BaseScale = scale + NextUnit() * 0.22f,
                    Tint = tint,
                });
            }
        }

        if (withPetals)
            SpawnExtra(MeixuVfxTextures.RosePetal, 10, 260f, 760f, 0.56f, additive: false);
        if (withPages)
            SpawnExtra(MeixuVfxTextures.GrimoirePage, 9, 220f, 640f, 0.50f, additive: true);
        if (withMusicNotes)
            SpawnExtra(MeixuVfxTextures.MusicNote, 10, 200f, 620f, 0.54f, additive: true);
        if (withShards)
            SpawnExtra(MeixuVfxTextures.CrystalShard, 9, 280f, 820f, 0.52f, additive: true);
        if (withVenom)
            SpawnExtra(MeixuVfxTextures.VenomDrop, 9, 200f, 620f, 0.52f, additive: true);
        if (withBlades)
            SpawnExtra(MeixuVfxTextures.RoseBladeTex, 8, 340f, 920f, 0.54f, additive: true);

        if (noteCount > 0)
        {
            int singleCount = noteCount / 2;
            int doubleCount = noteCount - singleCount;
            SpawnExtra(MeixuVfxTextures.MusicNote, singleCount, 190f, 590f, 0.52f, additive: true);
            SpawnExtra(MeixuVfxTextures.DoubleNote, doubleCount, 210f, 640f, 0.54f, additive: true);
        }
    }

    /// <summary>
    /// High-spectacle awakening overdrive for Rare/Ancient Powers &amp; Skills:
    /// dim + speedlines + triple nested seals + pillar + CrossFlare + musical staff/notes + card-art props.
    /// </summary>
    private static void PlayRareAwakeningOverdrive(
        Player? player,
        Color primary,
        Color accent,
        bool withPetals = false,
        bool withPages = false,
        bool withMusicNotes = false,
        bool withShards = false,
        bool withVenom = false,
        bool withCrown = false,
        bool withDome = false,
        bool withMoon = false,
        bool withMusicalStaff = false,
        int noteCount = 8,
        Texture2D? orbitTex = null,
        int orbitCount = 0,
        bool orbitSelfSpin = true,
        bool withMirageHalos = false,
        bool withCastleSpires = false,
        bool playBloomSfx = true)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        Meixu.Character.MeixuSpineVisuals.TryTriggerSpecialAnim(player, Meixu.Character.MeixuSpineVisuals.CastUltimateTrigger);
        MeixuVfxTextures.EnsureBuilt();
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        var root = CreateRoot(vfxContainer, "MeixuRareAwakeningOverdrive", Vector2.Zero, zIndex: 0);
        Vector2 centerLocal = root.ToLocal(ResolveGlobalAnchor(casterNode, waist: false));
        Vector2 feetLocal = root.ToLocal(ResolveGlobalFeet(casterNode));
        var addMat = CreateAdditiveMat();

        Vector2 focusUv = new(
            Math.Clamp(centerLocal.X / MathF.Max(1f, screenSize.X), 0.12f, 0.88f),
            Math.Clamp(centerLocal.Y / MathF.Max(1f, screenSize.Y), 0.12f, 0.88f));

        var dim = CreateDimOverlay(screenSize, new Color(primary.R * 0.10f, primary.G * 0.08f, primary.B * 0.14f, 0f));
        var speedlines = new ColorRect
        {
            Position = Vector2.Zero,
            Size = screenSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = MeixuVfxTextures.CreateSpeedlineMaterial(focusUv, rayDensity: 46f, spinSpeed: 1.8f, innerClear: 0.22f),
            Color = WithAlpha(accent, 0f),
        };
        var flash = CreateScreenFlash(screenSize, addMat, WithAlpha(primary.Lerp(Colors.White, 0.35f), 0f));

        var groundSeal = new Sprite2D { Texture = MeixuVfxTextures.PentagramSeal, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(4.2f, 5.8f), Position = feetLocal, Modulate = WithAlpha(primary, 0f) };
        var outerSeal = new Sprite2D { Texture = MeixuVfxTextures.MagicCircle, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(-3.4f, 4.8f, 0.7f), Position = feetLocal, Modulate = WithAlpha(accent, 0f) };
        var backHalo = new Sprite2D { Texture = MeixuVfxTextures.LensRing, Material = addMat, Position = centerLocal, Modulate = WithAlpha(accent, 0f) };
        var pillar = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 5.2f, direction: 1.0f),
            Centered = false,
            Offset = new Vector2(-128f, -246f),
            Position = feetLocal,
            Modulate = WithAlpha(primary, 0f),
        };
        var flare = new Sprite2D { Texture = MeixuVfxTextures.CrossFlare, Material = addMat, Position = centerLocal, Modulate = WithAlpha(Colors.White, 0f) };

        root.AddChild(dim);
        root.AddChild(speedlines);
        root.AddChild(flash);

        Sprite2D[]? castleSpires = null;
        if (withCastleSpires)
        {
            castleSpires = new Sprite2D[3];
            float[] xs = [-110f, 0f, 110f];
            for (int i = 0; i < 3; i++)
            {
                castleSpires[i] = new Sprite2D
                {
                    Texture = MeixuVfxTextures.MagicPillar,
                    Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 3.6f + i * 0.4f, direction: 1.0f),
                    Centered = false,
                    Offset = new Vector2(-128f, -246f),
                    Position = feetLocal + new Vector2(xs[i], 0f),
                    Modulate = WithAlpha(i == 1 ? GleamCore : EmeraldThorn, 0f),
                };
                root.AddChild(castleSpires[i]);
            }
        }

        root.AddChild(outerSeal);
        root.AddChild(groundSeal);
        root.AddChild(backHalo);
        root.AddChild(pillar);

        Sprite2D[]? mirageHalos = null;
        if (withMirageHalos)
        {
            mirageHalos =
            [
                new Sprite2D { Texture = MeixuVfxTextures.MagicCircle, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(3.4f, 4.8f), Position = centerLocal, Modulate = WithAlpha(AetherColor, 0f) },
                new Sprite2D { Texture = MeixuVfxTextures.MagicCircle, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(-3.4f, 4.8f, 0.8f), Position = centerLocal, Modulate = WithAlpha(GleamColor, 0f) },
            ];
            foreach (var h in mirageHalos)
                root.AddChild(h);
        }

        Sprite2D? dome = null;
        if (withDome)
        {
            dome = new Sprite2D { Texture = MeixuVfxTextures.ShieldDome, Material = MeixuVfxTextures.CreateShieldFlowMaterial(accent, 3.6f), Position = centerLocal, Modulate = WithAlpha(primary, 0f) };
            root.AddChild(dome);
        }
        Sprite2D? moon = null;
        if (withMoon)
        {
            moon = new Sprite2D { Texture = MeixuVfxTextures.CrescentMoon, Material = addMat, Position = centerLocal + new Vector2(0f, -150f), Modulate = WithAlpha(GleamCore, 0f) };
            root.AddChild(moon);
        }
        Sprite2D? crown = null;
        if (withCrown)
        {
            crown = new Sprite2D { Texture = MeixuVfxTextures.ThornCrown, Material = addMat, Position = centerLocal + new Vector2(0f, -148f), Modulate = WithAlpha(primary, 0f) };
            root.AddChild(crown);
        }

        Sprite2D[]? orbitProps = null;
        if (orbitTex is not null && orbitCount > 0)
        {
            orbitProps = new Sprite2D[orbitCount];
            Color[] triCols = [RoseColor, GleamColor, AetherColor];
            for (int i = 0; i < orbitCount; i++)
            {
                Color tint = orbitCount == 3 && orbitTex == MeixuVfxTextures.RuneOrb ? triCols[i] : ((i & 1) == 0 ? primary : accent);
                orbitProps[i] = new Sprite2D
                {
                    Texture = orbitTex,
                    Material = addMat,
                    Position = centerLocal,
                    Modulate = WithAlpha(tint, 0f),
                };
                root.AddChild(orbitProps[i]);
            }
        }

        var rings = new Sprite2D[3];
        var ringDelays = new[] { 0f, 0.08f, 0.16f };
        for (int i = 0; i < 3; i++)
        {
            rings[i] = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = centerLocal, Modulate = WithAlpha((i & 1) == 0 ? primary : accent, 0f) };
            root.AddChild(rings[i]);
        }

        var (staffLines, clefs) = CreateMusicalStaff(root, addMat, centerLocal + new Vector2(0f, -36f), primary, accent, withMusicalStaff);
        root.AddChild(flare);

        var motes = SpawnBurstMotes(root, addMat, 30, usePetals: withPetals, primary, accent, 240f, 820f, centerLocal);
        AddThemeMotes(root, addMat, motes, centerLocal, primary, accent, withPetals, withPages, withMusicNotes, withShards, withVenom, withBlades: false, noteCount);

        RegisterFx(tree, new RareAwakeningFx
        {
            Root = root,
            DimOverlay = dim,
            Speedlines = speedlines,
            FlashRect = flash,
            GroundSeal = groundSeal,
            OuterSeal = outerSeal,
            BackHalo = backHalo,
            Pillar = pillar,
            Flare = flare,
            Rings = rings,
            RingDelays = ringDelays,
            Crown = crown,
            Dome = dome,
            Moon = moon,
            OrbitProps = orbitProps,
            OrbitCenter = centerLocal,
            OrbitRadius = orbitTex == MeixuVfxTextures.ClockGear ? 168f : 148f,
            OrbitSpin = orbitTex == MeixuVfxTextures.ClockGear ? 1.8f : 2.8f,
            OrbitSelfSpin = orbitSelfSpin,
            MirageHalos = mirageHalos,
            CastleSpires = castleSpires,
            StaffLines = staffLines,
            Clefs = clefs,
            StaffOrigin = centerLocal + new Vector2(0f, -36f),
            Motes = motes,
            ChargeDuration = 0.11f,
            PlayBloomSfx = playBloomSfx,
            Duration = 1.08f,
        });
    }

    /// <summary>
    /// High-spectacle sky cataclysm overlay for Rare/Ancient Attacks &amp; Finishers:
    /// dim + speedlines + giant double sky seals + CrossFlare + dark-edged slashes + constellation + musical staff/notes + card-art props.
    /// </summary>
    private static void PlayRareSkyCataclysmOverlay(
        Player? player,
        Creature? target,
        IEnumerable<Creature>? aoeTargets,
        Color primary,
        Color accent,
        int slashCount = 3,
        bool withPetals = true,
        bool withPages = false,
        bool withShards = false,
        bool withVenom = false,
        bool withBlades = false,
        bool withMusicalStaff = false,
        int noteCount = 8,
        bool withRoseLance = false,
        bool withTsunamiWave = false,
        bool heavyShake = true,
        bool playBloomSfx = true)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;

        Meixu.Character.MeixuSpineVisuals.TryTriggerSpecialAnim(player, Meixu.Character.MeixuSpineVisuals.CastUltimateTrigger);
        MeixuVfxTextures.EnsureBuilt();
        var room = NCombatRoom.Instance!;
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        var root = CreateRoot(vfxContainer, "MeixuRareSkyCataclysm", Vector2.Zero, zIndex: 0);
        var addMat = CreateAdditiveMat();

        Vector2 centerGlobal;
        if (target is not null && room.GetCreatureNode(target) is { } tn && GodotObject.IsInstanceValid(tn))
        {
            centerGlobal = ResolveGlobalAnchor(tn, waist: false);
        }
        else if (aoeTargets is not null)
        {
            Vector2 sum = Vector2.Zero;
            int cnt = 0;
            foreach (var e in aoeTargets)
            {
                if (!e.IsAlive) continue;
                var n = room.GetCreatureNode(e);
                if (n is null || !GodotObject.IsInstanceValid(n)) continue;
                sum += ResolveGlobalAnchor(n, waist: false);
                cnt++;
            }
            centerGlobal = cnt > 0 ? sum / cnt : vfxContainer.GlobalPosition + new Vector2(screenSize.X * 0.70f, screenSize.Y * 0.50f);
        }
        else
        {
            centerGlobal = vfxContainer.GlobalPosition + new Vector2(screenSize.X * 0.70f, screenSize.Y * 0.50f);
        }

        Vector2 cLocal = root.ToLocal(centerGlobal);
        Vector2 skyLocal = new(cLocal.X, MathF.Max(120f, cLocal.Y - 260f));
        Vector2 focusUv = new(
            Math.Clamp(cLocal.X / MathF.Max(1f, screenSize.X), 0.16f, 0.88f),
            Math.Clamp(cLocal.Y / MathF.Max(1f, screenSize.Y), 0.16f, 0.84f));

        var dim = CreateDimOverlay(screenSize, new Color(primary.R * 0.09f, primary.G * 0.06f, primary.B * 0.12f, 0f));
        var speedlines = new ColorRect
        {
            Position = Vector2.Zero,
            Size = screenSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = MeixuVfxTextures.CreateSpeedlineMaterial(focusUv, rayDensity: 52f, spinSpeed: 2.2f, innerClear: 0.20f),
            Color = WithAlpha(accent, 0f),
        };
        var flash = CreateScreenFlash(screenSize, addMat, WithAlpha(primary.Lerp(Colors.White, 0.42f), 0f));
        var skySeal = new Sprite2D { Texture = MeixuVfxTextures.PentagramSeal, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(5.2f, 6.4f), Position = skyLocal, Modulate = WithAlpha(primary, 0f) };
        var skyOuter = new Sprite2D { Texture = MeixuVfxTextures.MagicCircle, Material = MeixuVfxTextures.CreateArcaneCircleMaterial(-4.2f, 5.4f, 0.9f), Position = skyLocal, Modulate = WithAlpha(accent, 0f) };
        var flare = new Sprite2D { Texture = MeixuVfxTextures.CrossFlare, Material = addMat, Position = cLocal, Modulate = WithAlpha(Colors.White, 0f) };

        root.AddChild(dim);
        root.AddChild(speedlines);
        root.AddChild(flash);
        root.AddChild(skyOuter);
        root.AddChild(skySeal);

        Line2D[]? tsunamiArcs = null;
        if (withTsunamiWave)
        {
            tsunamiArcs =
            [
                CreateLine(38f, MeixuVfxTextures.TaperBeamCurve, RoseColor, addMat),
                CreateLine(26f, MeixuVfxTextures.TaperBeamCurve, EmeraldThorn, addMat),
                CreateLine(16f, MeixuVfxTextures.CoreBeamCurve, GleamCore, addMat),
            ];
            foreach (var w in tsunamiArcs)
                root.AddChild(w);
        }

        int count = Math.Clamp(slashCount, 2, 4);
        var sDarks = new Line2D[count];
        var sGlows = new Line2D[count];
        var sCores = new Line2D[count];
        var sStarts = new Vector2[count];
        var sEnds = new Vector2[count];
        var sDelays = new float[count];
        float[] angles = [-0.46f, 0.48f, -0.14f, 1.08f];
        for (int i = 0; i < count; i++)
        {
            float ang = angles[i % angles.Length] + NextSigned() * 0.08f;
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            Vector2 off = new(NextSigned() * 44f, NextSigned() * 34f);
            sStarts[i] = cLocal + off - dir * 640f;
            sEnds[i] = cLocal + off + dir * 640f;
            sDelays[i] = i * 0.055f;

            sDarks[i] = CreateLine(96f, MeixuVfxTextures.RiftCurve, DarkObsidian, null);
            sGlows[i] = CreateLine(62f, MeixuVfxTextures.RiftCurve, (i & 1) == 0 ? primary : accent, addMat);
            sCores[i] = CreateLine(20f, MeixuVfxTextures.CoreBeamCurve, Colors.White, addMat);
            root.AddChild(sDarks[i]);
            root.AddChild(sGlows[i]);
            root.AddChild(sCores[i]);
        }

        Sprite2D? roseLance = null;
        Vector2 lanceStart = cLocal + new Vector2(-280f, -520f);
        Vector2 lanceEnd = cLocal + new Vector2(18f, 16f);
        if (withRoseLance)
        {
            roseLance = new Sprite2D
            {
                Texture = MeixuVfxTextures.RoseLance,
                Material = addMat,
                Position = lanceStart,
                Rotation = MathF.Atan2(lanceEnd.Y - lanceStart.Y, lanceEnd.X - lanceStart.X) - MathF.PI * 0.5f,
                Modulate = WithAlpha(Colors.White, 0f),
            };
            root.AddChild(roseLance);
        }

        var cLink = CreateLine(3.2f, MeixuVfxTextures.CoreBeamCurve, accent, addMat);
        root.AddChild(cLink);
        var cPts = new Sprite2D[6];
        for (int i = 0; i < 6; i++)
        {
            float a = i * (MathF.Tau / 6f) - MathF.PI * 0.5f;
            Vector2 p = cLocal + new Vector2(MathF.Cos(a) * 230f, MathF.Sin(a) * 145f);
            cPts[i] = new Sprite2D { Texture = MeixuVfxTextures.ConstellationNode, Material = addMat, Position = p, Modulate = WithAlpha((i & 1) == 0 ? primary : accent, 0f) };
            root.AddChild(cPts[i]);
        }

        var rings = new Sprite2D[3];
        var ringDelays = new[] { 0f, 0.07f, 0.14f };
        for (int i = 0; i < 3; i++)
        {
            rings[i] = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = cLocal, Modulate = WithAlpha((i & 1) == 0 ? primary : accent, 0f) };
            root.AddChild(rings[i]);
        }

        var (staffLines, clefs) = CreateMusicalStaff(root, addMat, cLocal + new Vector2(-40f, -20f), primary, accent, withMusicalStaff);
        root.AddChild(flare);

        var motes = SpawnBurstMotes(root, addMat, 32, usePetals: withPetals, primary, accent, 280f, 920f, cLocal);
        AddThemeMotes(root, addMat, motes, cLocal, primary, accent, withPetals, withPages, withMusicNotes: false, withShards, withVenom, withBlades, noteCount);

        RegisterFx(tree, new RareSkyCataclysmFx
        {
            Root = root,
            DimOverlay = dim,
            Speedlines = speedlines,
            FlashRect = flash,
            SkySeal = skySeal,
            SkyOuter = skyOuter,
            Flare = flare,
            SlashDarks = sDarks,
            SlashGlows = sGlows,
            SlashCores = sCores,
            SlashStarts = sStarts,
            SlashEnds = sEnds,
            SlashDelays = sDelays,
            ConstellationPts = cPts,
            ConstellationLink = cLink,
            Rings = rings,
            RingDelays = ringDelays,
            RoseLanceSprite = roseLance,
            LanceStart = lanceStart,
            LanceEnd = lanceEnd,
            TsunamiArcs = tsunamiArcs,
            TsunamiCenter = cLocal,
            StaffLines = staffLines,
            Clefs = clefs,
            StaffOrigin = cLocal + new Vector2(-40f, -20f),
            Motes = motes,
            ChargeDuration = 0.10f,
            HeavyShake = heavyShake,
            PlayBloomSfx = playBloomSfx,
            Duration = 1.05f,
        });
    }
}
