using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;

namespace Meixu.Character;

/// <summary>
/// Native Spine 4.2 loader and combat lifecycle bridge for Meixu's V3 Route-A Witch skeleton
/// (res://Meixu/spine/meixu_witch.atlas + meixu_witch.spine-json + meixu_witch.png).
/// Also attaches MeixuDeathRoseVfx (dissolve into falling rose petals on death) to every Meixu
/// NCreature regardless of whether Chibi or Spine mode is selected.
/// Zero Harmony, zero reflection, zero custom Godot Node subclasses.
/// </summary>
internal static class MeixuSpineVisuals
{
    public const string AtlasPath = "res://Meixu/spine/meixu_witch.atlas";
    public const string SkelJsonPath = "res://Meixu/spine/meixu_witch.spine-json";
    public const float CombatSpineScale = 0.62f;

    public const string DefendTrigger = "Defend";
    public const string CastUltimateTrigger = "CastUltimate";
    public const string FamiliarCommandTrigger = "FamiliarCommand";
    public const string VictoryTrigger = "Victory";

    private static bool _registered;
    private static GodotObject? _cachedSkelDataRes;
    private static bool _loadAttempted;

    private static readonly HashSet<NCreature> LiveMeixuCreatures = [];

    public static void Register()
    {
        if (_registered)
            return;
        _registered = true;

        ModNodeAttachmentRegistry.For(MainFile.ModId)
            .RegisterReadyChild<NCreature, Node>(
                "meixu_creature_lifecycle_vfx",
                _ => new Node(),
                BindCreature,
                new NodeAttachmentOptions
                {
                    Name = "MeixuCreatureLifecycleVfx",
                    Order = 45,
                    DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName,
                    SetupTiming = NodeAttachmentSetupTiming.AfterAdd,
                });

        CombatManager.Instance.CombatWon += OnCombatWon;
    }

    public static bool AreAssetsPresent() =>
        Godot.FileAccess.FileExists(AtlasPath) && Godot.FileAccess.FileExists(SkelJsonPath);

    /// <summary>
    /// Loads and caches the SpineSkeletonDataResource once per session with smooth animation mixes.
    /// </summary>
    public static GodotObject? GetOrLoadSkeletonData()
    {
        if (_cachedSkelDataRes is not null && GodotObject.IsInstanceValid(_cachedSkelDataRes))
            return _cachedSkelDataRes;
        if (_loadAttempted)
            return null;
        _loadAttempted = true;

        try
        {
            var atlasRes = ClassDB.Instantiate("SpineAtlasResource").AsGodotObject();
            var skelFileRes = ClassDB.Instantiate("SpineSkeletonFileResource").AsGodotObject();
            var skelDataRes = ClassDB.Instantiate("SpineSkeletonDataResource").AsGodotObject();
            if (atlasRes is null || skelFileRes is null || skelDataRes is null)
            {
                MainFile.Logger.Warn("[MeixuSpine] Failed to instantiate spine-godot resource classes.");
                return null;
            }

            int atlasErr = atlasRes.Call("load_from_atlas_file", AtlasPath).AsInt32();
            int skelErr = skelFileRes.Call("load_from_file", SkelJsonPath).AsInt32();
            if (atlasErr != 0 || skelErr != 0)
            {
                MainFile.Logger.Warn($"[MeixuSpine] Failed to load Spine assets: atlasErr={atlasErr}, skelErr={skelErr}");
                return null;
            }

            skelDataRes.Set("atlas_res", Variant.From(atlasRes));
            skelDataRes.Set("skeleton_file_res", Variant.From(skelFileRes));
            skelDataRes.Set("default_mix", 0.08f);

            // Configure snappy combat transition mixes matching vanilla Ironclad conventions
            var mixes = new Godot.Collections.Array();
            AddMix(mixes, "idle_loop", "attack", 0.06f);
            AddMix(mixes, "idle_loop", "cast", 0.06f);
            AddMix(mixes, "idle_loop", "defend", 0.06f);
            AddMix(mixes, "idle_loop", "cast_ultimate", 0.05f);
            AddMix(mixes, "idle_loop", "familiar_command", 0.06f);
            AddMix(mixes, "idle_loop", "hurt", 0.03f);
            AddMix(mixes, "hurt", "idle_loop", 0.10f);
            AddMix(mixes, "attack", "idle_loop", 0.12f);
            AddMix(mixes, "cast", "idle_loop", 0.12f);
            AddMix(mixes, "defend", "idle_loop", 0.12f);
            AddMix(mixes, "cast_ultimate", "idle_loop", 0.14f);
            AddMix(mixes, "familiar_command", "idle_loop", 0.12f);
            if (mixes.Count > 0)
                skelDataRes.Set("animation_mixes", mixes);

            _cachedSkelDataRes = skelDataRes;
            MainFile.Logger.Info("[MeixuSpine] Loaded V3 Route-A Meixu Spine 4.2 skeleton successfully.");
            return _cachedSkelDataRes;
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[MeixuSpine] Exception loading Spine skeleton: {ex.Message}");
            return null;
        }
    }

    private static void AddMix(Godot.Collections.Array list, string from, string to, float mix)
    {
        var item = ClassDB.Instantiate("SpineAnimationMix").AsGodotObject();
        if (item is null)
            return;
        item.Set("from", from);
        item.Set("to", to);
        item.Set("mix", mix);
        list.Add(Variant.From(item));
    }

    /// <summary>
    /// Creates a bare SpineSprite Node2D configured with Meixu's V3 skeleton data (for combat or UI preview).
    /// </summary>
    public static Node2D? CreateSpineSprite(float scale = CombatSpineScale)
    {
        var data = GetOrLoadSkeletonData();
        if (data is null)
            return null;

        if (ClassDB.Instantiate("SpineSprite").AsGodotObject() is not Node2D sprite)
            return null;

        sprite.Name = "Visuals";
        sprite.Set("skeleton_data_res", Variant.From(data));
        sprite.Scale = new Vector2(scale, scale);
        sprite.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmapsAnisotropic;
        return sprite;
    }

    /// <summary>
    /// Builds a native STS2 NCreatureVisuals scene matching vanilla Ironclad/Regent node contracts
    /// (%FormVfx, %Visuals [SpineSprite], %Bounds, %CenterPos, %IntentPos, %OrbPos, %TalkPos).
    /// </summary>
    public static NCreatureVisuals? CreateCreatureVisuals()
    {
        var spineSprite = CreateSpineSprite(CombatSpineScale);
        if (spineSprite is null)
            return null;

        var visuals = new NCreatureVisuals { Name = "MeixuSpineVisuals" };

        var formVfx = new Control
        {
            Name = "FormVfx",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddOwnedUniqueChild(visuals, formVfx);

        // Feet/shadow sit at y=0 in Spine; tiny upward lift keeps shadow crisp on floor plane
        spineSprite.Position = new Vector2(0f, -6f);
        AddOwnedUniqueChild(visuals, spineSprite);

        // Skeleton dimensions: 580x620 * 0.62 ≈ 360x384 (feet y=0, hat tip y≈-348)
        var bounds = new Control
        {
            Name = "Bounds",
            Position = new Vector2(-142f, -348f),
            Size = new Vector2(284f, 348f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddOwnedUniqueChild(visuals, bounds);

        var centerPos = new Marker2D
        {
            Name = "CenterPos",
            Position = new Vector2(0f, -182f),
        };
        AddOwnedUniqueChild(visuals, centerPos);

        var intentPos = new Marker2D
        {
            Name = "IntentPos",
            Position = new Vector2(0f, -378f),
        };
        AddOwnedUniqueChild(visuals, intentPos);

        var orbPos = new Marker2D
        {
            Name = "OrbPos",
            Position = new Vector2(0f, -378f),
        };
        AddOwnedUniqueChild(visuals, orbPos);

        var talkPos = new Marker2D
        {
            Name = "TalkPos",
            Position = new Vector2(64f, -280f),
        };
        AddOwnedUniqueChild(visuals, talkPos);

        return visuals;
    }

    private static void AddOwnedUniqueChild(Node owner, Node child)
    {
        owner.AddChild(child);
        child.Owner = owner;
        child.UniqueNameInOwner = true;
    }

    /// <summary>
    /// Fires one of Meixu's bonus V3 Spine animations ("Defend", "CastUltimate", "FamiliarCommand", "Victory")
    /// when the player is using the Spine combat model. Safe no-op in Chibi mode.
    /// </summary>
    public static void TryTriggerSpecialAnim(Player? player, string triggerName)
    {
        if (player?.Creature is null || player.Character is not MeixuCharacter)
            return;
        if (NCombatRoom.Instance?.GetCreatureNode(player.Creature) is not { } node
            || !GodotObject.IsInstanceValid(node)
            || !node.HasSpineAnimation
            || player.Creature.IsDead)
        {
            return;
        }
        node.SetAnimationTrigger(triggerName);
    }

    private static void BindCreature(NCreature creatureNode, Node hook)
    {
        if (hook.HasMeta("meixu_creature_bound"))
            return;
        if (creatureNode.Entity?.Player?.Character is not MeixuCharacter)
            return;
        hook.SetMeta("meixu_creature_bound", true);

        var entity = creatureNode.Entity;
        LiveMeixuCreatures.Add(creatureNode);

        void OnDied(Creature _)
        {
            if (GodotObject.IsInstanceValid(creatureNode))
                MeixuDeathRoseVfx.Play(creatureNode, instantSettled: false);
        }

        void OnRevived(Creature _)
        {
            if (GodotObject.IsInstanceValid(creatureNode))
                MeixuDeathRoseVfx.ReverseForRevive(creatureNode);
        }

        entity.Died += OnDied;
        entity.Revived += OnRevived;

        // If entering combat room while already dead (e.g. multiplayer reconnect), show settled petal bed
        if (entity.IsDead)
            Callable.From(() => MeixuDeathRoseVfx.Play(creatureNode, instantSettled: true)).CallDeferred();

        hook.TreeExiting += () =>
        {
            LiveMeixuCreatures.Remove(creatureNode);
            entity.Died -= OnDied;
            entity.Revived -= OnRevived;
        };
    }

    private static void OnCombatWon(CombatRoom _)
    {
        foreach (var node in LiveMeixuCreatures.ToList())
        {
            if (!GodotObject.IsInstanceValid(node) || !node.IsInsideTree())
            {
                LiveMeixuCreatures.Remove(node);
                continue;
            }
            if (node.HasSpineAnimation && node.Entity is { IsAlive: true })
                node.SetAnimationTrigger(VictoryTrigger);
        }
    }
}
