using System.Collections.Generic;
using System.Linq;
using Godot;
using Meixu.Mechanics;
using Meixu.Powers;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2RitsuLib.Utils;

namespace Meixu.Visuals;

/// <summary>
/// Compact icon-only Grimoire status badge anchored directly below Meixu's HP bar on the
/// status-icon row immediately left of PowerContainer. Zero permanent text; displays the
/// current ordered runes, alternating-rhythm status, live WovenSpell preview, and rule
/// text strictly inside a native NHoverTipSet tooltip on mouse hover.
/// Zero custom Godot Node subclasses.
/// </summary>
internal static class MeixuGrimoireBadge
{
    public const string BadgeNodeName = "MeixuGrimoireStatusBadge";
    private const string BookIconPath = "res://Meixu/images/powers/grimoire_resonance.png";

    private static readonly Color EmptySocketColor = new(0.28f, 0.20f, 0.24f, 0.65f);
    private static readonly Color RoseColor = new(0.96f, 0.22f, 0.42f, 1f);
    private static readonly Color GleamColor = new(1.00f, 0.82f, 0.34f, 1f);
    private static readonly Color AetherColor = new(0.36f, 0.84f, 1f, 1f);
    private static readonly Color IdleGlowColor = new(0.65f, 0.16f, 0.28f, 0f);
    private static readonly Color FullGlowColor = new(1.00f, 0.84f, 0.42f, 0.58f);

    private static readonly Vector2[] SlotPositions =
    [
        new Vector2(5f, 33f),
        new Vector2(15f, 33f),
        new Vector2(25f, 33f),
    ];

    private static readonly List<BadgeHandle> ActiveBadges = [];
    private static readonly AttachedState<Player, BadgeHandle> HandleByPlayer = new(() => new BadgeHandle());

    private sealed class BadgeHandle
    {
        public Player? Player;
        public Control? StateDisplay;
        public Control? HpBarContainer;
        public Control? Root;
        public TextureRect? Glow;
        public readonly TextureRect[] Gems = new TextureRect[MeixuGrimoire.Capacity];
        public bool IsHovered;

        public bool IsAlive => Root is not null && GodotObject.IsInstanceValid(Root);

        public void FreeNode()
        {
            if (IsAlive)
            {
                if (IsHovered)
                {
                    NHoverTipSet.Remove(Root!);
                    IsHovered = false;
                }
                Root!.QueueFree();
            }
            StateDisplay = null;
            HpBarContainer = null;
            Root = null;
            Glow = null;
            Array.Clear(Gems);
        }
    }

    public static void Refresh(Player? player)
    {
        if (player is null || player.PlayerCombatState is null || !player.Creature.IsAlive)
            return;

        var handle = HandleByPlayer.GetOrCreate(player);
        handle.Player = player;

        if (!handle.IsAlive)
        {
            if (!TryAttach(player, handle))
                return;
            if (!ActiveBadges.Contains(handle))
                ActiveBadges.Add(handle);
        }

        UpdateVisuals(handle);
        if (handle.IsHovered && handle.IsAlive)
            ShowHoverTip(handle);
    }

    public static bool TryGetMounted(Player? player, out Control badge)
    {
        badge = null!;
        if (player is null)
            return false;
        var handle = HandleByPlayer.GetOrCreate(player);
        if (!handle.IsAlive || handle.Root is null)
            return false;
        badge = handle.Root;
        return true;
    }

    public static void CleanupCombat()
    {
        for (int i = ActiveBadges.Count - 1; i >= 0; i--)
            ActiveBadges[i].FreeNode();
        ActiveBadges.Clear();
    }

    public static string BuildTooltipDescription(Player player)
    {
        var runes = MeixuGrimoire.GetRunes(player);
        string baseRule = MeixuArcana.ResolveText(
            "MEIXU_GRIMOIRE.description",
            "Holds up to [blue]3[/blue] ordered Runes. The third Rune doubles its effect, and alternating Runes add bonus damage and [gold]Block[/gold].");

        if (runes.Count == 0)
        {
            string emptyLine = MeixuArcana.ResolveText(
                "MEIXU_GRIMOIRE_EMPTY.description",
                "Current Runes: None ([blue]0[/blue]/[blue]3[/blue]).");
            return $"{emptyLine}\n{baseRule}";
        }

        string currentLabel = MeixuArcana.ResolveText("MEIXU_GRIMOIRE_CURRENT.title", "Current Runes");
        string previewLabel = MeixuArcana.ResolveText("MEIXU_GRIMOIRE_PREVIEW.title", "Recite Preview");
        string damageLabel = MeixuArcana.ResolveText("MEIXU_GRIMOIRE_DAMAGE.title", "damage");
        string blockLabel = MeixuArcana.ResolveText("MEIXU_GRIMOIRE_BLOCK.title", "Block");
        string altLabel = MeixuArcana.ResolveText("MEIXU_GRIMOIRE_ALT_TAG.title", "Alternating Rhythm");

        var (damage, block) = MeixuGrimoire.ComputeSpellStats(runes);
        bool doubled = player.Creature.GetPower<AstralGrimoirePower>() is { Amount: > 0 };
        if (doubled)
        {
            damage *= 2;
            block *= 2;
        }

        string runeText = MeixuGrimoire.FormatRunes(player);
        string altSuffix = MeixuGrimoire.IsAlternatingRhythm(runes) ? $" ([gold]{altLabel}[/gold])" : string.Empty;
        string currentLine = $"{currentLabel}: {runeText} ([blue]{runes.Count}[/blue]/[blue]{MeixuGrimoire.Capacity}[/blue]){altSuffix}";
        string previewLine = $"{previewLabel}: [blue]{damage}[/blue] {damageLabel}, [blue]{block}[/blue] [gold]{blockLabel}[/gold]";
        return $"{currentLine}\n{previewLine}\n{baseRule}";
    }

    private static bool TryAttach(Player player, BadgeHandle handle)
    {
        var room = NCombatRoom.Instance;
        if (room is null || !GodotObject.IsInstanceValid(room))
            return false;

        var creatureNode = room.GetCreatureNode(player.Creature);
        if (creatureNode is null || !GodotObject.IsInstanceValid(creatureNode))
            return false;

        var healthBar = creatureNode.GetNodeOrNull<Control>("%HealthBar");
        if (healthBar is null || !GodotObject.IsInstanceValid(healthBar))
            return false;

        var innerHealthBar = healthBar.GetNodeOrNull<Control>("HealthBar");
        var hpBarContainer = innerHealthBar?.GetNodeOrNull<Control>("%HpBarContainer");

        if (healthBar.GetNodeOrNull<Node>(BadgeNodeName) is { } stale && GodotObject.IsInstanceValid(stale))
        {
            healthBar.RemoveChild(stale);
            stale.QueueFree();
        }

        MeixuVfxTextures.EnsureBuilt();

        var root = new Control
        {
            Name = BadgeNodeName,
            Position = new Vector2(140f, -24f),
            CustomMinimumSize = new Vector2(38f, 42f),
            Size = new Vector2(38f, 42f),
            PivotOffset = new Vector2(19f, 21f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            ZIndex = 0,
        };

        var glow = new TextureRect
        {
            Name = "GrimoireGlow",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            Position = new Vector2(0f, -2f),
            Modulate = IdleGlowColor,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        glow.Texture = MeixuVfxTextures.RuneOrb;
        glow.CustomMinimumSize = new Vector2(38f, 38f);
        glow.Size = new Vector2(38f, 38f);
        root.AddChild(glow);

        var bookIcon = new TextureRect
        {
            Name = "BookIcon",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            Position = new Vector2(3f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        bookIcon.Texture = ResourceLoader.Exists(BookIconPath)
            ? ResourceLoader.Load<Texture2D>(BookIconPath)
            : MeixuVfxTextures.MagicCircle;
        bookIcon.CustomMinimumSize = new Vector2(32f, 32f);
        bookIcon.Size = new Vector2(32f, 32f);
        root.AddChild(bookIcon);

        for (int i = 0; i < MeixuGrimoire.Capacity; i++)
        {
            var gem = new TextureRect
            {
                Name = $"RuneGem{i}",
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Position = SlotPositions[i],
                Modulate = EmptySocketColor,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            gem.Texture = MeixuVfxTextures.RuneOrb;
            gem.CustomMinimumSize = new Vector2(8f, 8f);
            gem.Size = new Vector2(8f, 8f);
            root.AddChild(gem);
            handle.Gems[i] = gem;
        }

        root.MouseEntered += () => OnHovered(handle);
        root.MouseExited += () => OnUnhovered(handle);
        root.TreeExited += () => OnUnhovered(handle);

        healthBar.AddChild(root);
        handle.StateDisplay = healthBar;
        handle.HpBarContainer = hpBarContainer;
        handle.Root = root;
        handle.Glow = glow;
        handle.IsHovered = false;

        Reposition(handle);
        Callable.From(() => Reposition(handle)).CallDeferred();
        if (hpBarContainer is not null && GodotObject.IsInstanceValid(hpBarContainer))
            hpBarContainer.ItemRectChanged += () => Reposition(handle);
        return true;
    }

    private static void Reposition(BadgeHandle handle)
    {
        if (!handle.IsAlive || handle.StateDisplay is null || !GodotObject.IsInstanceValid(handle.StateDisplay))
            return;

        float rightEdgeX = 130f;
        if (handle.HpBarContainer is not null && GodotObject.IsInstanceValid(handle.HpBarContainer))
        {
            rightEdgeX = handle.HpBarContainer.GlobalPosition.X
                + handle.HpBarContainer.Size.X
                - handle.StateDisplay.GlobalPosition.X;
        }

        handle.Root!.Position = new Vector2(rightEdgeX + 10f, -24f);
    }

    private static void UpdateVisuals(BadgeHandle handle)
    {
        if (handle.Player is null || !handle.IsAlive)
            return;

        Reposition(handle);

        var runes = MeixuGrimoire.GetRunes(handle.Player);
        bool isFull = runes.Count >= MeixuGrimoire.Capacity;

        if (handle.Glow is not null && GodotObject.IsInstanceValid(handle.Glow))
            handle.Glow.Modulate = isFull ? FullGlowColor : IdleGlowColor;

        for (int i = 0; i < MeixuGrimoire.Capacity; i++)
        {
            var gem = handle.Gems[i];
            if (gem is null || !GodotObject.IsInstanceValid(gem))
                continue;
            gem.Modulate = i < runes.Count ? RuneColor(runes[i]) : EmptySocketColor;
        }
    }

    private static void OnHovered(BadgeHandle handle)
    {
        if (!handle.IsAlive || handle.Player is null)
            return;
        handle.IsHovered = true;
        handle.Root!.Scale = new Vector2(1.12f, 1.12f);
        ShowHoverTip(handle);
    }

    private static void OnUnhovered(BadgeHandle handle)
    {
        handle.IsHovered = false;
        if (handle.IsAlive)
        {
            handle.Root!.Scale = Vector2.One;
            NHoverTipSet.Remove(handle.Root!);
        }
    }

    private static void ShowHoverTip(BadgeHandle handle)
    {
        if (!handle.IsAlive || handle.Player is null)
            return;

        NHoverTipSet.Remove(handle.Root!);
        var title = new LocString("static_hover_tips", "MEIXU_GRIMOIRE.title");
        var icon = ResourceLoader.Exists(BookIconPath)
            ? ResourceLoader.Load<Texture2D>(BookIconPath)
            : MeixuVfxTextures.MagicCircle;
        var tip = new HoverTip(title, BuildTooltipDescription(handle.Player), icon);
        NHoverTipSet.CreateAndShow(handle.Root!, tip, HoverTipAlignment.Right);
    }

    private static Color RuneColor(MeixuRune rune) => rune switch
    {
        MeixuRune.Rose => RoseColor,
        MeixuRune.Gleam => GleamColor,
        MeixuRune.Aether => AetherColor,
        _ => GleamColor,
    };
}
