using System;
using System.Collections.Generic;
using Godot;
using Meixu.Mechanics;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2RitsuLib.Utils;

namespace Meixu.Visuals;

/// <summary>
/// Persistent lightweight overhead Grimoire rune halo anchored strictly above Meixu's %Bounds
/// clearance zone (never overlapping the HP bar, Block badge, or buffs).
/// Displays 0..3 ordered Runes (Rose crimson / Gleam gold / Aether cyan), lights a breathing
/// shader-driven outer ring when full (3/3), animates clean slot-swap arcs on InvertVerse,
/// and triggers a center-collapse flash + ribbon flight to Hand upon WovenSpell compilation.
/// Zero custom Godot Node subclasses; auto-cleans when NCombatRoom disappears.
/// </summary>
internal static class MeixuGrimoireHalo
{
    private const string HaloNodeName = "MeixuGrimoireHaloRoot";

    private static readonly Color RoseColor = new(0.95f, 0.22f, 0.42f, 1f);
    private static readonly Color GleamColor = new(1.00f, 0.82f, 0.34f, 1f);
    private static readonly Color AetherColor = new(0.36f, 0.84f, 1f, 1f);
    private static readonly Color EmptySlotTint = new(0.92f, 0.84f, 0.78f, 0.24f);

    // 3 ordered slot offsets in an elegant overhead crown arc: left (slot 0), center-high (slot 1), right (slot 2)
    private static readonly Vector2[] SlotOffsets =
    [
        new Vector2(-46f, 8f),
        new Vector2(0f, -8f),
        new Vector2(46f, 8f),
    ];

    private static readonly List<HaloHandle> ActiveHalos = [];
    private static readonly AttachedState<Player, HaloHandle> HandleByPlayer = new(() => new HaloHandle());
    private static SceneTree? _boundTree;
    private static Action? _tickCallback;

    private sealed class HaloHandle
    {
        public Player? Player;
        public Node2D? Root;
        public Node2D? OuterRingSquash;
        public Sprite2D? OuterRing;
        public Line2D? ConstellationLink;
        public readonly Sprite2D[] SlotOrbs = new Sprite2D[MeixuGrimoire.Capacity];
        public readonly Sprite2D[] SlotSparks = new Sprite2D[MeixuGrimoire.Capacity];
        public readonly float[] SlotPop = new float[MeixuGrimoire.Capacity];
        public float Elapsed;
        public float FullGlowMix;
        public float InvertSpinTimer;
        public int LastRuneCount;

        public bool IsAlive => Root is not null && GodotObject.IsInstanceValid(Root);

        public void FreeNodes()
        {
            if (Root is not null && GodotObject.IsInstanceValid(Root))
                Root.QueueFree();
            Root = null;
            OuterRingSquash = null;
            OuterRing = null;
            ConstellationLink = null;
            Array.Clear(SlotOrbs);
            Array.Clear(SlotSparks);
        }
    }

    public static void Refresh(Player? player)
    {
        if (player is null || player.PlayerCombatState is null || !player.Creature.IsAlive)
            return;

        if (Engine.GetMainLoop() is not SceneTree tree)
            return;

        var handle = HandleByPlayer.GetOrCreate(player);
        handle.Player = player;

        if (!handle.IsAlive)
        {
            if (!TryAttach(player, handle))
                return;
            if (!ActiveHalos.Contains(handle))
                ActiveHalos.Add(handle);
        }

        int count = MeixuGrimoire.GetRunes(player).Count;
        if (count > handle.LastRuneCount)
        {
            int idx = Math.Clamp(count - 1, 0, MeixuGrimoire.Capacity - 1);
            handle.SlotPop[idx] = 1.0f;
        }
        handle.LastRuneCount = count;

        EnsureTickBound(tree);
    }

    public static void TriggerInvertVisual(Player? player)
    {
        if (player is null)
            return;
        Refresh(player);
        var handle = HandleByPlayer.GetOrCreate(player);
        if (!handle.IsAlive)
            return;
        handle.InvertSpinTimer = 0.42f;
        for (int i = 0; i < MeixuGrimoire.Capacity; i++)
            handle.SlotPop[i] = 0.85f;
    }

    public static Vector2[]? GetSlotGlobalPositions(Player? player)
    {
        if (player is null)
            return null;
        var handle = HandleByPlayer.GetOrCreate(player);
        if (!handle.IsAlive || handle.Root is null)
            return null;

        var result = new Vector2[MeixuGrimoire.Capacity];
        for (int i = 0; i < MeixuGrimoire.Capacity; i++)
        {
            var orb = handle.SlotOrbs[i];
            result[i] = orb is not null && GodotObject.IsInstanceValid(orb)
                ? orb.GlobalPosition
                : handle.Root.ToGlobal(SlotOffsets[i]);
        }
        return result;
    }

    public static Vector2? GetCenterGlobalPosition(Player? player)
    {
        if (player is null)
            return null;
        var handle = HandleByPlayer.GetOrCreate(player);
        if (!handle.IsAlive || handle.Root is null)
            return null;
        return handle.Root.GlobalPosition;
    }

    public static void CleanupCombat()
    {
        for (int i = ActiveHalos.Count - 1; i >= 0; i--)
        {
            ActiveHalos[i].FreeNodes();
            ActiveHalos[i].LastRuneCount = 0;
            ActiveHalos[i].FullGlowMix = 0f;
            ActiveHalos[i].InvertSpinTimer = 0f;
        }
        ActiveHalos.Clear();
        UnbindTick();
    }

    private static bool TryAttach(Player player, HaloHandle handle)
    {
        var room = NCombatRoom.Instance;
        if (room is null || !GodotObject.IsInstanceValid(room))
            return false;

        var creatureNode = room.GetCreatureNode(player.Creature);
        var visuals = creatureNode?.Visuals;
        if (creatureNode is null || visuals is null
            || !GodotObject.IsInstanceValid(creatureNode)
            || !GodotObject.IsInstanceValid(visuals))
        {
            return false;
        }

        // Remove any stale halo node
        if (visuals.GetNodeOrNull<Node>(HaloNodeName) is { } oldNode && GodotObject.IsInstanceValid(oldNode))
        {
            visuals.RemoveChild(oldNode);
            oldNode.QueueFree();
        }

        MeixuVfxTextures.EnsureBuilt();

        // Anchor strictly in the overhead clearance zone ABOVE %Bounds (well clear of HP bar below body)
        Vector2 anchor;
        if (visuals.Bounds is not null && GodotObject.IsInstanceValid(visuals.Bounds) && visuals.Bounds.Size.Y > 8f)
        {
            var b = visuals.Bounds;
            anchor = new Vector2(b.Position.X + b.Size.X * 0.5f, b.Position.Y - 34f);
        }
        else
        {
            anchor = new Vector2(0f, -330f);
        }

        var root = new Node2D
        {
            Name = HaloNodeName,
            Position = anchor,
            ZIndex = 0,
        };

        var outerRingSquash = new Node2D
        {
            Name = "GrimoireReadyRingSquash",
            Scale = new Vector2(1f, 0.41f),
        };
        root.AddChild(outerRingSquash);

        var outerRing = new Sprite2D
        {
            Name = "GrimoireReadyRing",
            Texture = MeixuVfxTextures.MagicCircle,
            Material = MeixuVfxTextures.CreateArcaneCircleMaterial(sweepSpeed: 2.2f, pulseSpeed: 3.6f, phase: 0.4f),
            Scale = Vector2.One * 0.56f,
            Modulate = new Color(1f, 0.86f, 0.46f, 0f),
        };
        outerRingSquash.AddChild(outerRing);

        var addMat = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        var constellationLink = new Line2D
        {
            Name = "GrimoireConstellationLink",
            Width = 2.6f,
            Material = addMat,
            DefaultColor = new Color(1.00f, 0.86f, 0.46f, 0f),
            Antialiased = true,
            JointMode = Line2D.LineJointMode.Round,
            BeginCapMode = Line2D.LineCapMode.Round,
            EndCapMode = Line2D.LineCapMode.Round,
        };
        root.AddChild(constellationLink);

        for (int i = 0; i < MeixuGrimoire.Capacity; i++)
        {
            var orb = new Sprite2D
            {
                Name = $"RuneSlot{i}",
                Texture = MeixuVfxTextures.RuneOrb,
                Material = addMat,
                Position = SlotOffsets[i],
                Scale = Vector2.One * 0.34f,
                Modulate = EmptySlotTint,
            };
            root.AddChild(orb);
            handle.SlotOrbs[i] = orb;

            var spark = new Sprite2D
            {
                Name = $"RuneSpark{i}",
                Texture = MeixuVfxTextures.FourPointStar,
                Material = addMat,
                Position = SlotOffsets[i],
                Scale = Vector2.One * 0.28f,
                Modulate = new Color(1f, 1f, 1f, 0f),
            };
            root.AddChild(spark);
            handle.SlotSparks[i] = spark;
        }

        visuals.AddChild(root);
        handle.Root = root;
        handle.OuterRingSquash = outerRingSquash;
        handle.OuterRing = outerRing;
        handle.ConstellationLink = constellationLink;
        handle.Elapsed = 0f;
        handle.FullGlowMix = 0f;
        handle.InvertSpinTimer = 0f;
        return true;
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
        var room = NCombatRoom.Instance;
        if (_boundTree is null || !GodotObject.IsInstanceValid(_boundTree)
            || room is null || !GodotObject.IsInstanceValid(room))
        {
            CleanupCombat();
            return;
        }

        float dt = (float)Math.Clamp(_boundTree.Root.GetProcessDeltaTime(), 0.001, 0.05);
        for (int i = ActiveHalos.Count - 1; i >= 0; i--)
        {
            var h = ActiveHalos[i];
            if (!h.IsAlive || h.Player is null || h.Player.PlayerCombatState is null || !h.Player.Creature.IsAlive)
            {
                h.FreeNodes();
                ActiveHalos.RemoveAt(i);
                continue;
            }

            StepHalo(h, dt);
        }

        if (ActiveHalos.Count == 0)
            UnbindTick();
    }

    private static void StepHalo(HaloHandle h, float dt)
    {
        h.Elapsed += dt;
        var runes = MeixuGrimoire.GetRunes(h.Player!);
        int count = runes.Count;
        bool isFull = count >= MeixuGrimoire.Capacity;

        if (h.InvertSpinTimer > 0f)
            h.InvertSpinTimer = MathF.Max(0f, h.InvertSpinTimer - dt);

        float targetFull = isFull ? 1f : (count > 0 ? 0.18f : 0f);
        h.FullGlowMix += (targetFull - h.FullGlowMix) * MathF.Min(1f, dt * 8f);

        // Outer breathing shader filigree astrolabe (subtle hint at 1..2 runes, luminous halo at 3/3 full)
        if (h.OuterRing is not null && GodotObject.IsInstanceValid(h.OuterRing))
        {
            float breathe = 1f + 0.06f * MathF.Sin(h.Elapsed * (isFull ? 4.8f : 2.2f));
            float invertAngle = h.InvertSpinTimer > 0f ? (1f - h.InvertSpinTimer / 0.42f) * MathF.PI : 0f;
            if (h.OuterRingSquash is not null && GodotObject.IsInstanceValid(h.OuterRingSquash))
                h.OuterRingSquash.Scale = new Vector2(1f, 0.41f);
            h.OuterRing.Rotation = h.Elapsed * (isFull ? 1.15f : 0.55f) + invertAngle;
            h.OuterRing.Scale = Vector2.One * (0.64f * breathe);

            Color ringTint = isFull && count == MeixuGrimoire.Capacity
                ? RuneColor(runes[^1]).Lerp(GleamColor, 0.55f)
                : GleamColor;
            h.OuterRing.Modulate = new Color(ringTint.R, ringTint.G, ringTint.B, h.FullGlowMix * (isFull ? 0.85f : 0.45f));
        }

        // 3 ordered rune orbs with gentle float & InvertVerse swap swirl
        float invertT = h.InvertSpinTimer > 0f ? 1f - h.InvertSpinTimer / 0.42f : 0f;
        Span<Vector2> livePositions = stackalloc Vector2[MeixuGrimoire.Capacity];
        for (int i = 0; i < MeixuGrimoire.Capacity; i++)
        {
            var orb = h.SlotOrbs[i];
            var spark = h.SlotSparks[i];
            if (orb is null || !GodotObject.IsInstanceValid(orb))
                continue;

            h.SlotPop[i] = MathF.Max(0f, h.SlotPop[i] - dt * 3.4f);
            float bob = MathF.Sin(h.Elapsed * 3.2f + i * 1.35f) * 3.5f;
            Vector2 pos = SlotOffsets[i] + new Vector2(0f, bob);

            if (h.InvertSpinTimer > 0f && i != 1)
            {
                // Slot 0 and Slot 2 orbit cleanly around center during InvertVerse
                float side = i == 0 ? -1f : 1f;
                float arcAng = invertT * MathF.PI;
                pos = new Vector2(
                    side * MathF.Cos(arcAng) * 46f,
                    8f - side * MathF.Sin(arcAng) * 26f + bob);
            }

            livePositions[i] = pos;
            orb.Position = pos;
            bool filled = i < count;
            if (filled)
            {
                Color c = RuneColor(runes[i]);
                bool isFinale = isFull && i == MeixuGrimoire.Capacity - 1;
                float popBoost = 1f + h.SlotPop[i] * 0.55f;
                float finaleBoost = isFinale ? (1.14f + 0.10f * MathF.Sin(h.Elapsed * 6.5f)) : 1.0f;
                orb.Scale = Vector2.One * (0.44f * popBoost * finaleBoost);
                orb.Rotation = MathF.Sin(h.Elapsed * 2.4f + i) * 0.12f;
                orb.Modulate = new Color(c.R, c.G, c.B, 0.96f);

                if (spark is not null && GodotObject.IsInstanceValid(spark))
                {
                    spark.Position = pos;
                    spark.Rotation = h.Elapsed * (isFinale ? 3.2f : 1.6f) + i;
                    spark.Scale = Vector2.One * ((isFinale ? 0.44f : 0.28f) * popBoost);
                    float sparkA = isFinale ? (0.72f + 0.26f * MathF.Sin(h.Elapsed * 7f)) : (0.38f + h.SlotPop[i] * 0.55f);
                    spark.Modulate = new Color(1f, 0.97f, 0.88f, Math.Clamp(sparkA, 0f, 1f));
                }
            }
            else
            {
                // Empty slot: faint classical outline dot when 1..2 runes are present, invisible at 0 runes
                float emptyA = count > 0 ? 0.22f : 0f;
                orb.Scale = Vector2.One * 0.24f;
                orb.Modulate = new Color(EmptySlotTint.R, EmptySlotTint.G, EmptySlotTint.B, emptyA);
                if (spark is not null && GodotObject.IsInstanceValid(spark))
                    spark.Modulate = new Color(1f, 1f, 1f, 0f);
            }
        }

        if (h.ConstellationLink is not null && GodotObject.IsInstanceValid(h.ConstellationLink))
        {
            if (count >= 2)
            {
                var pts = new Vector2[count];
                for (int i = 0; i < count; i++)
                    pts[i] = livePositions[i];
                h.ConstellationLink.Points = pts;
                float linkA = isFull ? (0.62f + 0.22f * MathF.Sin(h.Elapsed * 5.2f)) : 0.40f;
                Color linkCol = isFull ? GleamColor.Lerp(RuneColor(runes[^1]), 0.35f) : GleamColor;
                h.ConstellationLink.DefaultColor = new Color(linkCol.R, linkCol.G, linkCol.B, linkA);
            }
            else
            {
                h.ConstellationLink.Points = [];
            }
        }
    }

    private static Color RuneColor(MeixuRune rune) => rune switch
    {
        MeixuRune.Rose => RoseColor,
        MeixuRune.Gleam => GleamColor,
        MeixuRune.Aether => AetherColor,
        _ => GleamColor,
    };
}
