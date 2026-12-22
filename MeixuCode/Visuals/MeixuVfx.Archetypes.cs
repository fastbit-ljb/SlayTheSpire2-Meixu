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
/// Parameterized reusable VFX archetype library for future batches (Batch 3-6 cards, relics,
/// potions, powers, ancient cards, and multiplayer cards).
/// Reuses existing ActiveFx instances, inline shaders, %Bounds dynamic anchors, and deterministic
/// visual PRNG with zero external files and zero custom Godot Node subclasses.
/// </summary>
internal static partial class MeixuVfx
{
    public enum MagicElement
    {
        Rose,
        Gleam,
        Aether,
        Venom,
        Starlight,
        Prism,
    }

    private static (Color Main, Color Accent, Color Core) ResolveElementPalette(MagicElement element) => element switch
    {
        MagicElement.Rose => (RoseColor, GleamColor, RoseCore),
        MagicElement.Gleam => (GleamColor, AetherColor, GleamCore),
        MagicElement.Aether => (AetherColor, GleamColor, AetherCore),
        MagicElement.Venom => (VenomLime, VenomEmerald, VenomCore),
        MagicElement.Starlight => (AmberStar, AetherColor, GleamCore),
        MagicElement.Prism => (AetherColor, RoseColor, GleamCore),
        _ => (GleamColor, RoseColor, GleamCore),
    };

    /// <summary>Tier-1 parameterized curved elemental bolt from Meixu to target.</summary>
    public static void PlayElementalBolt(Player? player, Creature? target, MagicElement element, bool heavy = false)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var (mainCol, accentCol, coreCol) = ResolveElementPalette(element);
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        Vector2 endGlobal = ResolveGlobalAnchor(targetNode!, waist: false);
        var (boltOff, boltScale, boltDur) = NextCastChainSlot(ground: false);
        var root = CreateRoot(vfxContainer, $"MeixuElemBolt_{element}", startGlobal + boltOff, zIndex: 20);
        Vector2 endLocal = root.ToLocal(endGlobal);
        Vector2 dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Right;
        Vector2 normal = new(-dir.Y, dir.X);
        var addMat = CreateAdditiveMat();

        var castCircle = new Sprite2D
        {
            Texture = element is MagicElement.Prism or MagicElement.Starlight
                ? MeixuVfxTextures.PentagramSeal
                : MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: heavy ? 4.0f : 3.2f, pulseSpeed: 4.8f, phase: NextUnit() * 4f),
            Modulate = WithAlpha(mainCol, 0f),
        };
        var projHead = new Sprite2D
        {
            Texture = element switch
            {
                MagicElement.Rose => MeixuVfxTextures.RoseBladeTex,
                MagicElement.Venom => MeixuVfxTextures.VenomDrop,
                MagicElement.Aether or MagicElement.Prism => MeixuVfxTextures.CrystalShard,
                _ => MeixuVfxTextures.ConstellationNode,
            },
            Material = addMat,
            Scale = Vector2.One * (heavy ? 0.44f : 0.34f),
            Modulate = coreCol,
        };
        var outer = CreateLine(heavy ? 28f : 18f, MeixuVfxTextures.TaperBeamCurve, mainCol, addMat);
        var core = CreateLine(heavy ? 10f : 6f, MeixuVfxTextures.CoreBeamCurve, coreCol, addMat);
        var helix = heavy ? CreateLine(12f, MeixuVfxTextures.TaperBeamCurve, accentCol, addMat) : null;
        root.AddChild(castCircle);
        root.AddChild(outer);
        root.AddChild(core);
        if (helix is not null)
            root.AddChild(helix);
        root.AddChild(projHead);

        var impRoot = new Node2D { Position = endLocal, Visible = false };
        root.AddChild(impRoot);
        Material slashMat = element switch
        {
            MagicElement.Venom => MeixuVfxTextures.CreateVenomWispMaterial(accentCol, flowSpeed: 3.8f),
            MagicElement.Rose or MagicElement.Prism or MagicElement.Aether => MeixuVfxTextures.CreatePrismaticSlashMaterial(mainCol, accentCol, speed: 5.8f),
            _ => addMat,
        };
        var slash1 = new Sprite2D
        {
            Texture = element == MagicElement.Venom ? MeixuVfxTextures.VenomDrop : MeixuVfxTextures.AnimeSlash,
            Material = slashMat,
            Rotation = -0.38f,
            Modulate = WithAlpha(mainCol, 0f),
        };
        var slash2 = heavy ? new Sprite2D { Texture = MeixuVfxTextures.AnimeSlash, Material = slashMat, Rotation = 0.62f, Modulate = WithAlpha(accentCol, 0f) } : null;
        var ring = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(accentCol, 0f) };
        var star = heavy ? new Sprite2D
        {
            Texture = element switch
            {
                MagicElement.Aether or MagicElement.Prism => MeixuVfxTextures.CrystalShard,
                MagicElement.Starlight or MagicElement.Gleam => MeixuVfxTextures.ConstellationNode,
                _ => MeixuVfxTextures.StarBurst,
            },
            Material = addMat,
            Modulate = WithAlpha(coreCol, 0f),
        } : null;
        impRoot.AddChild(slash1);
        if (slash2 is not null)
            impRoot.AddChild(slash2);
        impRoot.AddChild(ring);
        if (star is not null)
            impRoot.AddChild(star);

        var motes = SpawnBurstMotes(
            impRoot, addMat, heavy ? 16 : 10,
            usePetals: element is MagicElement.Rose or MagicElement.Prism,
            primaryTint: mainCol, secondaryTint: accentCol,
            speedMin: heavy ? 190f : 130f, speedMax: heavy ? 540f : 380f);

        RegisterFx(tree, new BeamImpactFx
        {
            Root = root,
            OuterLine = outer,
            CoreLine = core,
            HelixLine = helix,
            CastCircle = castCircle,
            ProjectileHead = projHead,
            OrientProjectileToTangent = element is MagicElement.Rose or MagicElement.Aether or MagicElement.Prism,
            ProjectileSpin = 7.0f,
            ImpactRoot = impRoot,
            ImpactSlash1 = slash1,
            ImpactSlash2 = slash2,
            ImpactRing = ring,
            ImpactStar = star,
            Motes = motes,
            EndLocal = endLocal,
            Ctrl1 = endLocal * 0.28f + normal * (heavy ? -110f : -66f),
            Ctrl2 = endLocal * 0.72f + normal * (heavy ? 82f : 42f),
            Normal = normal,
            TravelDuration = heavy ? 0.19f : 0.16f,
            WaveAmp = heavy ? 16f : 10f,
            SlashScaleMax = heavy ? 1.56f : 1.18f,
            CastScaleMax = (heavy ? 0.80f : 0.62f) * boltScale,
            Duration = (heavy ? 0.56f : 0.46f) + boltDur,
        });
    }

    /// <summary>Tier-1 parameterized expanding ground nova pulse hitting all targets.</summary>
    public static void PlayElementalNova(Player? player, IEnumerable<Creature> targets, MagicElement element)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var (mainCol, accentCol, coreCol) = ResolveElementPalette(element);
        var room = NCombatRoom.Instance!;
        var (novaOff, novaScale, novaDur) = NextCastChainSlot(ground: true);
        Vector2 feetGlobal = ResolveGlobalFeet(casterNode);
        var root = CreateRoot(vfxContainer, $"MeixuElemNova_{element}", feetGlobal + novaOff, zIndex: 18);
        var addMat = CreateAdditiveMat();

        var cIn = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.0f, pulseSpeed: 4.5f, phase: NextUnit() * 4f),
            Modulate = WithAlpha(mainCol, 0f),
        };
        var cOut = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: -2.2f, pulseSpeed: 4.0f, phase: 0.6f),
            Modulate = WithAlpha(accentCol, 0f),
        };
        var w1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(mainCol, 0f) };
        var w2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(accentCol, 0f) };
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
                Texture = element switch
                {
                    MagicElement.Rose => MeixuVfxTextures.ThornVineArc,
                    MagicElement.Venom => MeixuVfxTextures.VenomDrop,
                    MagicElement.Starlight => MeixuVfxTextures.ConstellationNode,
                    _ => MeixuVfxTextures.CrystalShard,
                },
                Material = element == MagicElement.Venom
                    ? MeixuVfxTextures.CreateVenomWispMaterial(accentCol, flowSpeed: 3.6f)
                    : addMat,
                Position = root.ToLocal(ResolveGlobalAnchor(node, waist: false)),
                Modulate = WithAlpha(coreCol, 0f),
            };
            root.AddChild(sp);
            pings.Add(sp);
        }

        var motes = SpawnBurstMotes(
            root, addMat, 14,
            usePetals: element is MagicElement.Rose or MagicElement.Venom,
            primaryTint: mainCol, secondaryTint: accentCol,
            speedMin: 160f, speedMax: 480f);

        RegisterFx(tree, new GroundPulseFx
        {
            Root = root,
            CircleInner = cIn,
            CircleOuter = cOut,
            Wave1 = w1,
            Wave2 = w2,
            TargetPings = pings,
            Motes = motes,
            MaxRingScale = 5.2f * novaScale,
            MainColor = mainCol,
            AccentColor = accentCol,
            Duration = 0.56f + novaDur,
        });
    }

    /// <summary>
    /// Lightweight Tier-1 power trigger ping.
    /// Players anchor in overhead clearance above %Bounds; enemies anchor at chest center (never overlapping intents/HP).
    /// </summary>
    public static void PlayPowerTriggerPing(Creature? creature, MagicElement element)
    {
        if (creature is null || !creature.IsAlive || Engine.GetMainLoop() is not SceneTree tree)
            return;
        var room = NCombatRoom.Instance;
        var container = room?.CombatVfxContainer;
        var node = room?.GetCreatureNode(creature);
        if (room is null || container is null || node is null
            || !GodotObject.IsInstanceValid(room) || !GodotObject.IsInstanceValid(container) || !GodotObject.IsInstanceValid(node))
        {
            return;
        }

        MeixuVfxTextures.EnsureBuilt();
        var (mainCol, accentCol, coreCol) = ResolveElementPalette(element);
        Vector2 anchorGlobal = creature.IsPlayer
            ? ResolveGlobalTopClearance(node) + new Vector2(0f, -12f)
            : ResolveGlobalAnchor(node, waist: false);
        var root = CreateRoot(container, $"MeixuPowerPing_{element}", anchorGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var star = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(coreCol, 0f) };
        var ring1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(mainCol, 0f) };
        var ring2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(accentCol, 0f) };
        root.AddChild(ring2);
        root.AddChild(ring1);
        root.AddChild(star);

        var motes = SpawnBurstMotes(root, addMat, 6, usePetals: false, mainCol, accentCol, 60f, 180f);
        RegisterFx(tree, new QuickSnapFx
        {
            Root = root,
            Star = star,
            Ring1 = ring1,
            Ring2 = ring2,
            Motes = motes,
            MaxScale = 0.62f,
            Duration = 0.34f,
        });
    }

    /// <summary>Tier-1 relic trigger pulse (crisp golden/elemental mini-circle and star chime).</summary>
    public static void PlayRelicPulse(Player? player, MagicElement element)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out var casterNode, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var (mainCol, accentCol, coreCol) = ResolveElementPalette(element);
        Vector2 anchorGlobal = ResolveGlobalTopClearance(casterNode) + new Vector2(-38f, -10f);
        var root = CreateRoot(vfxContainer, $"MeixuRelicPulse_{element}", anchorGlobal, zIndex: 20);
        var addMat = CreateAdditiveMat();

        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Modulate = WithAlpha(coreCol, 0f) };
        var ring1 = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.4f, pulseSpeed: 5.0f),
            Modulate = WithAlpha(mainCol, 0f),
        };
        var ring2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(accentCol, 0f) };
        root.AddChild(ring2);
        root.AddChild(ring1);
        root.AddChild(star);

        var motes = SpawnBurstMotes(root, addMat, 8, usePetals: false, mainCol, accentCol, 70f, 220f);
        RegisterFx(tree, new QuickSnapFx
        {
            Root = root,
            Star = star,
            Ring1 = ring1,
            Ring2 = ring2,
            Motes = motes,
            MaxScale = 0.72f,
            Duration = 0.42f,
        });
    }

    /// <summary>Tier-1 potion splash (self-pour flask sparkle or offensive throw splash onto target).</summary>
    public static void PlayPotionSplash(Player? player, Creature? target, MagicElement element)
    {
        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out var casterNode, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var (mainCol, accentCol, coreCol) = ResolveElementPalette(element);
        var addMat = CreateAdditiveMat();

        if (targetNode is null || target == player?.Creature)
        {
            Vector2 centerGlobal = ResolveGlobalAnchor(casterNode, waist: false);
            var root = CreateRoot(vfxContainer, $"MeixuPotionSelf_{element}", centerGlobal, zIndex: 19);
            var bases = new List<Vector2> { new(-42f, 20f), new(0f, 28f), new(42f, 20f) };
            var delays = new List<float> { 0.00f, 0.06f, 0.12f };
            var orbs = new List<Sprite2D>(3);
            var pops = new List<Sprite2D>(3);
            for (int i = 0; i < 3; i++)
            {
                var orb = new Sprite2D { Texture = MeixuVfxTextures.PotionDrop, Material = addMat, Position = bases[i], Modulate = WithAlpha(mainCol, 0f) };
                var pop = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Position = bases[i], Modulate = WithAlpha(coreCol, 0f) };
                root.AddChild(orb);
                root.AddChild(pop);
                orbs.Add(orb);
                pops.Add(pop);
            }
            var motes = SpawnRisingMotes(root, addMat, 12, usePetals: false, useDrops: true, mainCol, accentCol);
            RegisterFx(tree, new FlaskRiseFx
            {
                Root = root,
                Orbs = orbs,
                Pops = pops,
                Bases = bases,
                Delays = delays,
                Motes = motes,
                Duration = 0.56f,
            });
            return;
        }

        // Offensive throw arc
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        Vector2 endGlobal = ResolveGlobalAnchor(targetNode, waist: false);
        var throwRoot = CreateRoot(vfxContainer, $"MeixuPotionThrow_{element}", startGlobal, zIndex: 20);
        Vector2 endLocal = throwRoot.ToLocal(endGlobal);
        Vector2 dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Right;
        Vector2 normal = new(-dir.Y, dir.X);

        var castCircle = new Sprite2D { Texture = MeixuVfxTextures.MagicCircle, Material = addMat, Modulate = WithAlpha(mainCol, 0f) };
        var outer = CreateLine(14f, MeixuVfxTextures.TaperBeamCurve, mainCol, addMat);
        var core = CreateLine(5f, MeixuVfxTextures.CoreBeamCurve, coreCol, addMat);
        throwRoot.AddChild(castCircle);
        throwRoot.AddChild(outer);
        throwRoot.AddChild(core);

        var impRoot = new Node2D { Position = endLocal, Visible = false };
        throwRoot.AddChild(impRoot);
        var splashSlash = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Modulate = WithAlpha(mainCol, 0f) };
        var ring = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Modulate = WithAlpha(accentCol, 0f) };
        impRoot.AddChild(splashSlash);
        impRoot.AddChild(ring);

        var throwMotes = SpawnBurstMotes(impRoot, addMat, 10, usePetals: false, mainCol, accentCol, 140f, 380f);
        RegisterFx(tree, new BeamImpactFx
        {
            Root = throwRoot,
            OuterLine = outer,
            CoreLine = core,
            CastCircle = castCircle,
            ImpactRoot = impRoot,
            ImpactSlash1 = splashSlash,
            ImpactRing = ring,
            Motes = throwMotes,
            EndLocal = endLocal,
            Ctrl1 = endLocal * 0.30f + normal * -120f,
            Ctrl2 = endLocal * 0.70f + normal * -110f,
            Normal = normal,
            TravelDuration = 0.22f,
            WaveAmp = 6f,
            SlashScaleMax = 1.26f,
            CastScaleMax = 0.48f,
            Duration = 0.54f,
        });
    }

    /// <summary>Tier-1 multiplayer blessing ribbon linking caster to an ally with orbiting halo.</summary>
    public static void PlayAllyBlessing(Player? caster, Creature? ally, MagicElement element)
    {
        if (!TryGetVfxHost(caster?.Creature, ally, out var vfxContainer, out var tree, out var casterNode, out var allyNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var (mainCol, accentCol, coreCol) = ResolveElementPalette(element);
        Vector2 startGlobal = ResolveGlobalAnchor(casterNode, waist: true);
        Vector2 endGlobal = ResolveGlobalAnchor(allyNode!, waist: false);
        var root = CreateRoot(vfxContainer, $"MeixuAllyBless_{element}", startGlobal, zIndex: 20);
        Vector2 endLocal = root.ToLocal(endGlobal);
        Vector2 dir = endLocal.LengthSquared() > 1f ? endLocal.Normalized() : Vector2.Right;
        Vector2 normal = new(-dir.Y, dir.X);
        var addMat = CreateAdditiveMat();

        var ribbonA = CreateLine(12f, MeixuVfxTextures.TaperBeamCurve, mainCol, addMat);
        var ribbonB = CreateLine(8f, MeixuVfxTextures.TaperBeamCurve, accentCol, addMat);
        root.AddChild(ribbonA);
        root.AddChild(ribbonB);

        var stars = new List<Sprite2D>(2);
        for (int i = 0; i < 2; i++)
        {
            var st = new Sprite2D { Texture = MeixuVfxTextures.FourPointStar, Material = addMat, Modulate = WithAlpha(coreCol, 0f) };
            root.AddChild(st);
            stars.Add(st);
        }

        var motes = SpawnBurstMotes(root, addMat, 10, usePetals: true, mainCol, accentCol, 90f, 260f, endLocal);
        RegisterFx(tree, new RibbonNotesFx
        {
            Root = root,
            RibbonA = ribbonA,
            RibbonB = ribbonB,
            Notes = stars,
            Motes = motes,
            EndLocal = endLocal,
            Normal = normal,
            WaveAmp = 24f,
            TravelDuration = 0.24f,
            Duration = 0.56f,
        });
    }

    /// <summary>
    /// Tier-2 reusable 3-phase Japanese anime climax template (brief charge dim -> white-core
    /// cross-rift / celestial pillar / pentagram detonation + moderate ScreenShake -> afterglow).
    /// </summary>
    public static void PlayAnimeFinisher(
        Player? player,
        Creature? target,
        MagicElement element,
        bool aoe = false,
        IEnumerable<Creature>? targets = null)
    {
        if (aoe && targets is not null)
        {
            SpawnStarlightOrElemAoeClimax(player, targets, element);
            return;
        }

        if (!TryGetVfxHost(player?.Creature, target, out var vfxContainer, out var tree, out _, out var targetNode))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var (mainCol, accentCol, coreCol) = ResolveElementPalette(element);
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);
        Vector2 targetGlobal = targetNode is not null
            ? ResolveGlobalAnchor(targetNode, waist: false)
            : vfxContainer.GlobalPosition + new Vector2(screenSize.X * 0.72f, screenSize.Y * 0.52f);
        Vector2 feetGlobal = targetNode is not null
            ? ResolveGlobalFeet(targetNode)
            : targetGlobal + new Vector2(0f, 70f);

        var root = CreateRoot(vfxContainer, $"MeixuAnimeFinisher_{element}", Vector2.Zero, zIndex: 24);
        Vector2 targetLocal = root.ToLocal(targetGlobal);
        Vector2 feetLocal = root.ToLocal(feetGlobal);
        var addMat = CreateAdditiveMat();

        var dim = CreateDimOverlay(screenSize, new Color(0.05f, 0.02f, 0.06f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(mainCol.R * 0.40f, mainCol.G * 0.22f, mainCol.B * 0.36f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, WithAlpha(mainCol, 0f));
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);

        var seal1 = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 4.0f, pulseSpeed: 5.8f),
            Position = targetLocal,
            Modulate = WithAlpha(mainCol, 0f),
        };
        var seal2 = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: -3.2f, pulseSpeed: 4.8f, phase: 0.4f),
            Position = targetLocal,
            Modulate = WithAlpha(accentCol, 0f),
        };
        var pillar = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = element == MagicElement.Venom
                ? MeixuVfxTextures.CreateVenomWispMaterial(accentCol, flowSpeed: 4.2f)
                : MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 5.2f, direction: -1.0f),
            Centered = false,
            Offset = new Vector2(-128f, -246f),
            Position = feetLocal,
            Modulate = WithAlpha(mainCol, 0f),
        };

        var riftDark = CreateLine(86f, MeixuVfxTextures.RiftCurve, DarkObsidian, null);
        var riftGlow = CreateLine(56f, MeixuVfxTextures.RiftCurve, mainCol, addMat);
        var riftCore = CreateLine(18f, MeixuVfxTextures.CoreBeamCurve, coreCol, addMat);

        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = targetLocal, Modulate = WithAlpha(coreCol, 0f) };
        var ring1 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = targetLocal, Modulate = WithAlpha(mainCol, 0f) };
        var ring2 = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = targetLocal, Modulate = WithAlpha(accentCol, 0f) };

        root.AddChild(pillar);
        root.AddChild(seal2);
        root.AddChild(seal1);
        root.AddChild(riftDark);
        root.AddChild(riftGlow);
        root.AddChild(riftCore);
        root.AddChild(ring2);
        root.AddChild(ring1);
        root.AddChild(star);

        var motes = SpawnBurstMotes(
            root, addMat, 26,
            usePetals: element is MagicElement.Rose or MagicElement.Prism or MagicElement.Venom,
            primaryTint: mainCol, secondaryTint: accentCol,
            speedMin: 240f, speedMax: 820f, origin: targetLocal);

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
            RiftStart = targetLocal + new Vector2(-500f, 250f),
            RiftEnd = targetLocal + new Vector2(500f, -250f),
            ChargeDuration = 0.10f,
            DimPeakAlpha = 0.34f,
            SealScaleMax = 2.05f,
            FlashPeakAlpha = 0.32f,
            ShakeLevel = ShakeStrength.Medium,
            Duration = 0.80f,
        });
    }

    private static void SpawnStarlightOrElemAoeClimax(Player? player, IEnumerable<Creature> targets, MagicElement element)
    {
        if (!TryGetVfxHost(player?.Creature, null, out var vfxContainer, out var tree, out _, out _))
            return;

        MeixuVfxTextures.EnsureBuilt();
        var (mainCol, accentCol, coreCol) = ResolveElementPalette(element);
        var room = NCombatRoom.Instance!;
        Vector2 screenSize = ResolveScreenSize(vfxContainer, tree);

        var targetNodes = new List<NCreature>();
        foreach (var e in targets)
        {
            if (!e.IsAlive)
                continue;
            var node = room.GetCreatureNode(e);
            if (node is not null && GodotObject.IsInstanceValid(node))
                targetNodes.Add(node);
        }

        var root = CreateRoot(vfxContainer, $"MeixuAnimeAoeFinisher_{element}", Vector2.Zero, zIndex: 24);
        var addMat = CreateAdditiveMat();
        var dim = CreateDimOverlay(screenSize, new Color(0.05f, 0.02f, 0.06f, 0f));
        var vig = CreateScreenVignette(screenSize, new Color(mainCol.R * 0.42f, mainCol.G * 0.18f, mainCol.B * 0.34f, 0f));
        var flash = CreateScreenFlash(screenSize, addMat, WithAlpha(mainCol, 0f));
        root.AddChild(dim);
        root.AddChild(vig);
        root.AddChild(flash);

        var skySeal = new Sprite2D
        {
            Texture = MeixuVfxTextures.PentagramSeal,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 3.4f, pulseSpeed: 5.2f),
            Position = new Vector2(screenSize.X * 0.68f, screenSize.Y * 0.14f),
            Modulate = WithAlpha(mainCol, 0f),
        };
        root.AddChild(skySeal);

        var bolts = new List<MeteorShowerFx.MeteorBolt>();
        var motes = new List<Mote>();
        if (targetNodes.Count == 0)
        {
            var dummyPos = new Vector2(screenSize.X * 0.72f, screenSize.Y * 0.54f);
            bolts.Add(CreateElemMeteorBolt(root, addMat, dummyPos + new Vector2(-180f, -540f), dummyPos, dummyPos + new Vector2(0f, 70f), 0f, mainCol, accentCol, coreCol));
            motes.AddRange(SpawnBurstMotes(root, addMat, 22, true, mainCol, accentCol, 220f, 740f, dummyPos));
        }
        else
        {
            for (int i = 0; i < targetNodes.Count; i++)
            {
                Vector2 tLocal = root.ToLocal(ResolveGlobalAnchor(targetNodes[i], waist: false));
                Vector2 feetLocal = root.ToLocal(ResolveGlobalFeet(targetNodes[i]));
                Vector2 skyStart = tLocal + new Vector2(-210f + NextSigned() * 60f, -560f);
                bolts.Add(CreateElemMeteorBolt(root, addMat, skyStart, tLocal, feetLocal, i * 0.055f, mainCol, accentCol, coreCol));
                motes.AddRange(SpawnBurstMotes(root, addMat, 14, true, mainCol, accentCol, 220f, 700f, tLocal));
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
            Duration = 0.88f,
        });
    }

    private static MeteorShowerFx.MeteorBolt CreateElemMeteorBolt(
        Node2D root, CanvasItemMaterial addMat, Vector2 skyStart, Vector2 targetPos, Vector2 feetPos,
        float stagger, Color mainCol, Color accentCol, Color coreCol)
    {
        var dark = CreateLine(78f, MeixuVfxTextures.TaperBeamCurve, DarkObsidian, null);
        var glow = CreateLine(54f, MeixuVfxTextures.TaperBeamCurve, mainCol, addMat);
        var core = CreateLine(18f, MeixuVfxTextures.CoreBeamCurve, coreCol, addMat);
        var pillar = new Sprite2D
        {
            Texture = MeixuVfxTextures.MagicPillar,
            Material = MeixuVfxTextures.CreatePillarFlowMaterial(scrollSpeed: 5.2f, direction: -1.0f),
            Centered = false,
            Offset = new Vector2(-128f, -246f),
            Position = feetPos,
            Modulate = WithAlpha(mainCol, 0f),
        };
        var star = new Sprite2D { Texture = MeixuVfxTextures.StarBurst, Material = addMat, Position = targetPos, Modulate = WithAlpha(accentCol, 0f) };
        var ring = new Sprite2D { Texture = MeixuVfxTextures.ShockRing, Material = addMat, Position = targetPos, Modulate = WithAlpha(mainCol, 0f) };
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
}
