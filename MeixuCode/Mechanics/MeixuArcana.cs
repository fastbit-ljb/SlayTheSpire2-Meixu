using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Meixu.Character;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2RitsuLib;
using STS2RitsuLib.Combat.SecondaryResources;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;

namespace Meixu.Mechanics;

internal static class MeixuArcana
{
    public const string LocalId = "arcana";
    public const string CounterAttachmentId = "arcana-counter";
    public const string CardCostAttachmentId = "arcana-card-cost";
    public const int BaseMaxArcana = 6;
    public const int HardMaxArcana = 12;
    public const int MaxArcana = BaseMaxArcana;

    private const string BoundPlayerKeyMeta = "meixu_arcana_bound_key";

    private static readonly ModSecondaryResourceRegistry Resources =
        RitsuLibFramework.GetSecondaryResourceRegistry(MainFile.ModId);
    private static readonly ModNodeAttachmentRegistry Attachments =
        RitsuLibFramework.GetNodeAttachmentRegistry(MainFile.ModId);

    public const string SmallIconPath = "res://Meixu/images/charui/arcana_icon_small.png";
    public const string LargeIconPath = "res://Meixu/images/charui/arcana_icon_large.png";

    public static string Id => ModSecondaryResourceRegistry.GetResourceId(MainFile.ModId, LocalId);
    public static SecondaryResourceDefinition Definition { get; private set; } = null!;

    public static void Register()
    {
        string? smallIcon = ResourceLoader.Exists(SmallIconPath) ? SmallIconPath : null;
        string? largeIcon = ResourceLoader.Exists(LargeIconPath) ? LargeIconPath : null;
        var definition = new SecondaryResourceDefinition(
            defaultAmount: 0,
            baseMaxAmount: BaseMaxArcana,
            minAmount: 0,
            hardMaxAmount: HardMaxArcana,
            turnStartPolicy: SecondaryResourceTurnStartPolicy.None,
            persistencePolicy: SecondaryResourcePersistencePolicy.Combat,
            locTable: "static_hover_tips",
            titleKey: "MEIXU_ARCANA.title",
            descriptionKey: "MEIXU_ARCANA.description",
            smallIconPath: smallIcon,
            largeIconPath: largeIcon)
        {
            ClampToMaxAmount = true,
        };

        Definition = Resources.Register(LocalId, definition);
        Resources.AlwaysShowInCombatUiForCharacter<MeixuCharacter>(LocalId);

        var counterStyle = new SecondaryResourceCounterStyle
        {
            CounterSize = new Vector2(96f, 96f),
            IconSize = new Vector2(92f, 92f),
            FontSize = 26,
            OutlineSize = 11,
            PositiveColor = new Color(1f, 0.9647f, 0.8863f, 1f),
            ZeroColor = new Color(1f, 0.44f, 0.48f, 1f),
            OutlineColor = new Color(0.30f, 0.04f, 0.11f, 1f),
            AnimateAmountGain = true,
            GainFeedback = SecondaryResourceCounterGainFeedback.StarCounterLike,
            FormatAmount = (amount, max) => max.HasValue ? $"{amount}/{max.Value}" : amount.ToString(),
            IconStyle = new SecondaryResourceIconStyle
            {
                Size = new Vector2(92f, 92f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                HoverTip = new SecondaryResourceHoverTipStyle
                {
                    Enabled = true,
                    ScreenOffset = new Vector2(0f, -14f),
                },
            },
        };

        Resources.RegisterCombatUi(
            CounterAttachmentId,
            _ =>
            {
                var counter = NSecondaryResourceCounter.Create(Definition, counterStyle);
                counter.Position = new Vector2(132f, 24f);
                counter.ZIndex = 0;
                return counter;
            },
            UpdateCounter,
            new NodeAttachmentOptions
            {
                Name = "MeixuResourceCounter",
                AttachParentSelector = node => ((NCombatUi)node).EnergyCounterContainer,
            });

        var cardCostStyle = new SecondaryResourceCardCostUiStyle
        {
            SlotSize = new Vector2(54f, 54f),
            IconSize = new Vector2(52f, 52f),
            FontSize = 26,
            OutlineSize = 8,
            ReserveVanillaStarCostSlot = true,
            AffordableOutlineColor = new Color(0.37f, 0.07f, 0.16f, 1f),
        };
        Resources.RegisterCardUi(
            CardCostAttachmentId,
            _ =>
            {
                var costUi = NSecondaryResourceCardCostUi.Create(Id, cardCostStyle);
                costUi.Position = new Vector2(-166f, -162f);
                costUi.MouseFilter = Control.MouseFilterEnum.Ignore;
                return costUi;
            },
            context =>
            {
                context.Node.Refresh(context);
                ApplyCardPortraitFilter(context.Parent, context.Card);
            });
    }

    public static int Get(Player player) =>
        SecondaryResourceCmd.Get(player, Id);

    public static int GetMax(Player player) =>
        SecondaryResourceCmd.GetMax(player, Id) ?? BaseMaxArcana;

    public static bool CanAfford(Player player, int cost)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cost);
        return Get(player) >= cost;
    }

    public static Task<int> Gain(Player player, int amount, AbstractModel? source = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        return SecondaryResourceCmd.Gain(player, Id, amount, source);
    }

    public static Task<bool> TrySpend(
        Player player, int cost, CardModel? card = null, AbstractModel? source = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cost);
        return SecondaryResourceCmd.Spend(player, Id, cost, card, source);
    }

    public static async Task<int> SpendAllAsync(
        Player player, CardModel? card = null, AbstractModel? source = null)
    {
        int current = Get(player);
        if (current <= 0)
            return 0;
        bool paid = await SecondaryResourceCmd.Spend(player, Id, current, card, source);
        return paid ? current : 0;
    }

    public static bool TryGetMounted(NCombatUi ui, out NSecondaryResourceCounter counter) =>
        Attachments.TryGetAttached(ui, CounterAttachmentId, out counter);

    public static void Refresh(Player player)
    {
        if (NCombatRoom.Instance?.Ui is { } ui)
            SecondaryResourceUiRuntime.UpdateCombatUi(ui, player);
        MeixuGrimoireBadge.Refresh(player);
    }

    public static string FormatHudText(Player player)
    {
        string arcanaLabel = ResolveText("MEIXU_ARCANA.title", "Arcana");
        string grimoireLabel = ResolveText("MEIXU_GRIMOIRE.title", "Grimoire");
        string runes = MeixuGrimoire.FormatRunes(player);
        return $"{arcanaLabel}: {Get(player)}/{GetMax(player)} | {grimoireLabel}: {runes}";
    }

    internal static string ResolveText(string key, string fallback)
    {
        var loc = new LocString("static_hover_tips", key);
        return loc.Exists() ? loc.GetFormattedText() : fallback;
    }

    private static void ApplyCardPortraitFilter(NCard cardNode, CardModel card)
    {
        var filter = card.Pool is MeixuCardPool
            ? CanvasItem.TextureFilterEnum.LinearWithMipmapsAnisotropic
            : CanvasItem.TextureFilterEnum.ParentNode;

        if (cardNode.GetNodeOrNull<TextureRect>("%Portrait") is { } portrait
            && portrait.TextureFilter != filter)
        {
            portrait.TextureFilter = filter;
        }

        if (cardNode.GetNodeOrNull<TextureRect>("%AncientPortrait") is { } ancientPortrait
            && ancientPortrait.TextureFilter != filter)
        {
            ancientPortrait.TextureFilter = filter;
        }
    }

    private static void UpdateCounter(
        SecondaryResourceCombatUiContext<NCombatUi, NSecondaryResourceCounter> context)
    {
        bool visible = context.Player != null &&
            context.VisibleDefinitions.Any(def => def.Id == Id);
        context.Node.Visible = visible;
        if (!visible)
            return;

        var player = context.Player!;
        string boundKey = $"{player.NetId}:{player.GetHashCode()}";
        if (!context.Node.HasMeta(BoundPlayerKeyMeta)
            || context.Node.GetMeta(BoundPlayerKeyMeta).AsString() != boundKey)
        {
            context.Node.SetMeta(BoundPlayerKeyMeta, boundKey);
            context.Node.Bind(player, autoRefresh: true);
        }

        context.Node.Refresh(player);
        MeixuGrimoireHalo.Refresh(player);
        MeixuGrimoireBadge.Refresh(player);
    }
}
