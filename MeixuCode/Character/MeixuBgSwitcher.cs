using System;
using Godot;
using Meixu.Audio;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using STS2RitsuLib;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;
using STS2RitsuLib.Utils.Persistence;

namespace Meixu.Character;

public sealed class MeixuSelectPrefsData
{
    public string SelectBgVariant { get; set; } = "workshop";
    public string CombatModelVariant { get; set; } = "chibi";
}

internal static class MeixuBgSwitcher
{
    public const string AttachmentId = "meixu_bg_switcher";
    private const string PrefsKey = "select_prefs";
    private const string VariantWorkshop = "workshop";
    private const string VariantRailway = "railway";
    private const string ModelChibi = "chibi";
    private const string ModelSpine = "spine";

    private static bool _registered;
    private static bool _lastKnownUseWorkshop = true;
    private static bool _lastKnownUseSpine;

    private const float HandleSize = 64f;
    private const float DrawerWidth = 420f;
    private const float DrawerHeight = 520f;
    private const float PreviewGap = 14f;
    private const float PreviewWidth = 316f;
    private const float PreviewHeight = 392f;
    private const int MenuZIndex = 0;

    private static readonly Color PanelBg = new(0.11f, 0.08f, 0.11f, 0.94f);
    private static readonly Color PreviewStageBg = new(0.08f, 0.05f, 0.09f, 0.88f);
    private static readonly Color SurfaceRaised = new(0.17f, 0.12f, 0.16f, 0.96f);
    private static readonly Color SurfaceHover = new(0.26f, 0.14f, 0.20f, 0.98f);
    private static readonly Color SurfaceSelected = new(0.32f, 0.13f, 0.20f, 0.98f);
    private static readonly Color BorderGold = new(0.95f, 0.80f, 0.39f, 0.85f);
    private static readonly Color BorderSubtle = new(0.75f, 0.56f, 0.62f, 0.45f);
    private static readonly Color DividerColor = new(0.84f, 0.64f, 0.42f, 0.34f);
    private static readonly Color AccentRose = new(0.84f, 0.27f, 0.42f, 1f);
    private static readonly Color TextPrimary = new(1f, 0.95f, 0.84f, 1f);
    private static readonly Color TextMuted = new(0.84f, 0.76f, 0.74f, 0.92f);

    private static readonly string[] SpineDemoSequence =
    [
        "touch_head",
        "attack",
        "cast",
        "defend",
        "cast_ultimate",
        "familiar_command",
        "victory",
    ];

    /// <summary>
    /// Returns true when the player selected Meixu's V3 Spine 4.2 Witch skeleton for combat.
    /// </summary>
    public static bool UseSpineCombatModel => LoadUseSpineModel();

    /// <summary>
    /// Programmatically switches and persists Meixu's combat model variant (used by UI and self-tests).
    /// </summary>
    internal static void SetCombatModelPreference(bool useSpine) => SaveUseSpineModel(useSpine);

    public static void Register()
    {
        if (_registered)
            return;
        _registered = true;

        try
        {
            var store = RitsuLibFramework.GetDataStore(MainFile.ModId);
            using (store.BeginRegistrationScope())
            {
                store.Register<MeixuSelectPrefsData>(
                    PrefsKey,
                    "select_prefs.json",
                    SaveScope.Global,
                    defaultFactory: static () => new MeixuSelectPrefsData(),
                    autoCreateIfMissing: true);
            }
            _lastKnownUseWorkshop = LoadUseWorkshop();
            _lastKnownUseSpine = LoadUseSpineModel();
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[MeixuBgSwitcher] Failed to register select_prefs store: {ex.Message}");
        }

        ModNodeAttachmentRegistry.For(MainFile.ModId)
            .RegisterReadyChild<NCharacterSelectScreen, Control>(
                AttachmentId,
                _ => new Control(),
                (screen, root) => BindController(screen, root),
                new NodeAttachmentOptions
                {
                    Name = "MeixuCharacterSelectMenu",
                    Order = 25,
                    DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName,
                    SetupTiming = NodeAttachmentSetupTiming.AfterAdd,
                });
    }

    private static bool LoadUseWorkshop()
    {
        try
        {
            var data = RitsuLibFramework.GetDataStore(MainFile.ModId).Get<MeixuSelectPrefsData>(PrefsKey);
            bool useWorkshop = !string.Equals(data?.SelectBgVariant, VariantRailway, StringComparison.OrdinalIgnoreCase);
            _lastKnownUseWorkshop = useWorkshop;
            return useWorkshop;
        }
        catch
        {
            return _lastKnownUseWorkshop;
        }
    }

    private static void SaveUseWorkshop(bool useWorkshop)
    {
        _lastKnownUseWorkshop = useWorkshop;
        string variant = useWorkshop ? VariantWorkshop : VariantRailway;
        try
        {
            var store = RitsuLibFramework.GetDataStore(MainFile.ModId);
            store.Modify<MeixuSelectPrefsData>(PrefsKey, data => data.SelectBgVariant = variant);
            store.Save(PrefsKey);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[MeixuBgSwitcher] Failed to persist select_prefs: {ex.Message}");
        }
    }

    private static bool LoadUseSpineModel()
    {
        try
        {
            var data = RitsuLibFramework.GetDataStore(MainFile.ModId).Get<MeixuSelectPrefsData>(PrefsKey);
            bool useSpine = string.Equals(data?.CombatModelVariant, ModelSpine, StringComparison.OrdinalIgnoreCase);
            _lastKnownUseSpine = useSpine;
            return useSpine;
        }
        catch
        {
            return _lastKnownUseSpine;
        }
    }

    private static void SaveUseSpineModel(bool useSpine)
    {
        _lastKnownUseSpine = useSpine;
        string variant = useSpine ? ModelSpine : ModelChibi;
        try
        {
            var store = RitsuLibFramework.GetDataStore(MainFile.ModId);
            store.Modify<MeixuSelectPrefsData>(PrefsKey, data => data.CombatModelVariant = variant);
            store.Save(PrefsKey);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[MeixuBgSwitcher] Failed to persist combat model pref: {ex.Message}");
        }
    }

    private static void BindController(NCharacterSelectScreen screen, Control root)
    {
        if (root.HasMeta("meixu_bg_menu_bound"))
            return;
        root.SetMeta("meixu_bg_menu_bound", true);

        var controller = new MenuController(screen, root);
        controller.Initialize();
    }

    private sealed class MenuController
    {
        private readonly NCharacterSelectScreen _screen;
        private readonly Control _root;
        private readonly Control? _bgContainer;
        private readonly PanelContainer _drawer;
        private readonly PanelContainer _previewCard;
        private readonly Control _previewStage;
        private readonly Label _previewHeaderLabel;
        private readonly Label _previewHintLabel;
        private readonly Button _handle;
        private readonly Label _handleLabel;

        private readonly Button _optionWorkshop;
        private readonly Button _optionRailway;
        private readonly Label _workshopStateLabel;
        private readonly Label _railwayStateLabel;

        private readonly Button _optionChibi;
        private readonly Button _optionSpine;
        private readonly Label _chibiStateLabel;
        private readonly Label _spineStateLabel;

        private readonly Button _optionCombatBgm;
        private readonly Label _combatBgmStateLabel;

        private bool _useWorkshop;
        private bool _useSpine;
        private bool _isOpen;

        // Live preview state (driven via SceneTree.ProcessFrame only while drawer is open)
        private Node2D? _previewSpine;
        private TextureRect? _previewChibi;
        private Texture2D?[]? _chibiFrames;
        private bool _previewSpineReady;
        private int _previewSpineWaitFrames;
        private int _spineDemoIndex;
        private float _chibiFrameTimer;
        private int _chibiFrameIndex;
        private float _chibiBounceTimer;
        private SceneTree? _tickTree;
        private Action? _tickCallback;

        public MenuController(NCharacterSelectScreen screen, Control root)
        {
            _screen = screen;
            _root = root;
            _bgContainer = screen.GetNodeOrNull<Control>("AnimatedBg");
            _drawer = new PanelContainer { Name = "Drawer", Visible = false };
            _previewCard = new PanelContainer { Name = "ModelPreviewCard", Visible = false };
            _previewStage = new Control { Name = "PreviewStage", ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
            _previewHeaderLabel = CreateLabel(string.Empty, 17, BorderGold);
            _previewHintLabel = CreateLabel(string.Empty, 13, TextMuted);
            _handle = new Button { Name = "Handle", FocusMode = Control.FocusModeEnum.None };
            _handleLabel = CreateLabel("≡", 28, TextPrimary);

            _optionWorkshop = new Button { Name = "OptionWorkshop", FocusMode = Control.FocusModeEnum.None };
            _optionRailway = new Button { Name = "OptionRailway", FocusMode = Control.FocusModeEnum.None };
            _workshopStateLabel = CreateLabel(string.Empty, 15, TextMuted);
            _railwayStateLabel = CreateLabel(string.Empty, 15, TextMuted);

            _optionChibi = new Button { Name = "OptionChibi", FocusMode = Control.FocusModeEnum.None };
            _optionSpine = new Button { Name = "OptionSpine", FocusMode = Control.FocusModeEnum.None };
            _chibiStateLabel = CreateLabel(string.Empty, 15, TextMuted);
            _spineStateLabel = CreateLabel(string.Empty, 15, TextMuted);

            _optionCombatBgm = new Button { Name = "OptionCombatBgm", FocusMode = Control.FocusModeEnum.None };
            _combatBgmStateLabel = CreateLabel(string.Empty, 15, TextMuted);

            _useWorkshop = LoadUseWorkshop();
            _useSpine = LoadUseSpineModel();
        }

        public void Initialize()
        {
            _root.MouseFilter = Control.MouseFilterEnum.Ignore;
            _root.ZIndex = MenuZIndex;
            _root.Visible = false;

            // Left-center edge anchor (shifted slightly up so expanded drawer clears bottom-left Back button)
            _root.SetAnchorsPreset(Control.LayoutPreset.CenterLeft, false);
            _root.OffsetLeft = 0f;
            _root.OffsetRight = HandleSize + DrawerWidth + PreviewGap + PreviewWidth;
            _root.OffsetTop = -DrawerHeight / 2f - 48f;
            _root.OffsetBottom = DrawerHeight / 2f - 48f;

            BuildUi();

            if (_bgContainer is not null)
            {
                _bgContainer.ChildEnteredTree += OnBgChildEntered;
                _bgContainer.ChildExitingTree += OnBgChildExiting;
            }

            if (_screen.GetNodeOrNull<NClickableControl>("ConfirmButton") is { } confirmBtn)
            {
                confirmBtn.Connect(NClickableControl.SignalName.Released, Callable.From<NButton>(_ => SetOpen(false)));
            }

            _root.TreeExiting += OnTreeExiting;
            Callable.From(SyncWithCurrentBackground).CallDeferred();
        }

        private void BuildUi()
        {
            // Drawer panel next to the 64x64 left-edge handle
            _drawer.OffsetLeft = HandleSize;
            _drawer.OffsetTop = 0f;
            _drawer.OffsetRight = HandleSize + DrawerWidth;
            _drawer.OffsetBottom = DrawerHeight;
            _drawer.AddThemeStyleboxOverride("panel", MakeBox(PanelBg, BorderGold, 2, 10));

            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            foreach (string side in new[] { "left", "top", "right", "bottom" })
                margin.AddThemeConstantOverride("margin_" + side, 14);

            var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            column.AddThemeConstantOverride("separation", 8);

            // Header row: title + close button
            var header = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            var title = CreateLabel(ResolveText("MEIXU_BG_MENU.title", "玫叙外观"), 21, BorderGold);
            title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            title.VerticalAlignment = VerticalAlignment.Center;
            header.AddChild(title);

            var closeBtn = new Button
            {
                Name = "CloseButton",
                Text = "×",
                CustomMinimumSize = new Vector2(34f, 34f),
                FocusMode = Control.FocusModeEnum.None,
            };
            StyleActionButton(closeBtn, 20);
            closeBtn.Pressed += () => SetOpen(false);
            header.AddChild(closeBtn);
            column.AddChild(header);

            // Section 1: Character Select Artwork
            column.AddChild(CreateSectionHeader(ResolveText("MEIXU_BG_SECTION_ART.title", "选人立绘")));

            ConfigureOptionButton(
                _optionWorkshop,
                ResolveText("MEIXU_BG_OPT_PRIMARY.title", "炼金工坊（1/2）"),
                _workshopStateLabel,
                () => SelectVariant(useWorkshop: true));
            column.AddChild(_optionWorkshop);

            ConfigureOptionButton(
                _optionRailway,
                ResolveText("MEIXU_BG_OPT_ALT.title", "铁轨花草（2/2）"),
                _railwayStateLabel,
                () => SelectVariant(useWorkshop: false));
            column.AddChild(_optionRailway);

            // Subtle gold/rose divider between art and combat model sections
            var divider = new ColorRect
            {
                Color = DividerColor,
                CustomMinimumSize = new Vector2(0f, 1f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            column.AddChild(divider);

            // Section 2: Combat Model (Chibi Frames vs Witch Spine Rig)
            column.AddChild(CreateSectionHeader(ResolveText("MEIXU_BG_SECTION_MODEL.title", "战斗形象")));

            ConfigureOptionButton(
                _optionChibi,
                ResolveText("MEIXU_MODEL_OPT_CHIBI.title", "Q版帧动画（1/2）"),
                _chibiStateLabel,
                () => SelectCombatModel(useSpine: false));
            column.AddChild(_optionChibi);

            ConfigureOptionButton(
                _optionSpine,
                ResolveText("MEIXU_MODEL_OPT_SPINE.title", "魔女骨骼动画（2/2）"),
                _spineStateLabel,
                () => SelectCombatModel(useSpine: true));
            column.AddChild(_optionSpine);

            var divider2 = new ColorRect
            {
                Color = DividerColor,
                CustomMinimumSize = new Vector2(0f, 1f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            column.AddChild(divider2);

            // Section 3: Combat BGM Quick Toggle (synced with RitsuLib Mod Settings)
            column.AddChild(CreateSectionHeader(ResolveText("MEIXU_BG_SECTION_AUDIO.title", "音乐设置")));

            ConfigureOptionButton(
                _optionCombatBgm,
                ResolveText("MEIXU_SETTINGS_COMBAT_BGM.title", "战斗时播放玫叙专属音乐"),
                _combatBgmStateLabel,
                ToggleCombatBgm);
            column.AddChild(_optionCombatBgm);

            margin.AddChild(column);
            _drawer.AddChild(margin);
            _root.AddChild(_drawer);

            // Live combat-model preview card directly to the right of the open drawer
            BuildPreviewCard();
            _root.AddChild(_previewCard);

            // Left-edge 64x64 handle button (same silhouette as Chizuru's "≡" handle)
            _handle.OffsetLeft = 0f;
            _handle.OffsetRight = HandleSize;
            _handle.OffsetTop = (DrawerHeight - HandleSize) / 2f;
            _handle.OffsetBottom = (DrawerHeight + HandleSize) / 2f;
            StyleHandleButton(_handle);
            _handleLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _handleLabel.VerticalAlignment = VerticalAlignment.Center;
            _handleLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            _handle.AddChild(_handleLabel);
            _handle.Pressed += () => SetOpen(!_isOpen);
            _root.AddChild(_handle);

            RefreshOptionVisuals();
        }

        private void BuildPreviewCard()
        {
            float previewTop = (DrawerHeight - PreviewHeight) / 2f;
            _previewCard.OffsetLeft = HandleSize + DrawerWidth + PreviewGap;
            _previewCard.OffsetTop = previewTop;
            _previewCard.OffsetRight = HandleSize + DrawerWidth + PreviewGap + PreviewWidth;
            _previewCard.OffsetBottom = previewTop + PreviewHeight;
            _previewCard.AddThemeStyleboxOverride("panel", MakeBox(PanelBg, BorderGold, 2, 10));

            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            foreach (string side in new[] { "left", "top", "right", "bottom" })
                margin.AddThemeConstantOverride("margin_" + side, 12);

            var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            vbox.AddThemeConstantOverride("separation", 8);

            _previewHeaderLabel.HorizontalAlignment = HorizontalAlignment.Center;
            vbox.AddChild(_previewHeaderLabel);

            // Interactive stage box: click anywhere on the model preview to cycle sample animations
            var stageButton = new Button
            {
                Name = "PreviewStageButton",
                FocusMode = Control.FocusModeEnum.None,
                CustomMinimumSize = new Vector2(288f, 304f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            };
            var stageNormal = MakeBox(PreviewStageBg, BorderSubtle, 1, 8);
            var stageHover = (StyleBoxFlat)stageNormal.Duplicate();
            stageHover.BorderColor = BorderGold;
            stageButton.AddThemeStyleboxOverride("normal", stageNormal);
            stageButton.AddThemeStyleboxOverride("hover", stageHover);
            stageButton.AddThemeStyleboxOverride("pressed", stageHover);
            stageButton.Pressed += OnPreviewStageClicked;

            _previewStage.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            stageButton.AddChild(_previewStage);
            vbox.AddChild(stageButton);

            _previewHintLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _previewHintLabel.Text = ResolveText("MEIXU_MODEL_PREVIEW_HINT.title", "点击小人预览动作");
            vbox.AddChild(_previewHintLabel);

            margin.AddChild(vbox);
            _previewCard.AddChild(margin);
        }

        private static Label CreateSectionHeader(string text)
        {
            var label = CreateLabel(text, 14, TextMuted);
            label.VerticalAlignment = VerticalAlignment.Center;
            return label;
        }

        private void ConfigureOptionButton(Button button, string titleText, Label stateLabel, Action onClick)
        {
            button.CustomMinimumSize = new Vector2(0f, 50f);
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            row.OffsetLeft = 16f;
            row.OffsetRight = -16f;
            row.OffsetTop = 5f;
            row.OffsetBottom = -5f;
            row.AddThemeConstantOverride("separation", 10);

            var titleLabel = CreateLabel(titleText, 16, TextPrimary);
            titleLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            titleLabel.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(titleLabel);

            stateLabel.HorizontalAlignment = HorizontalAlignment.Right;
            stateLabel.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(stateLabel);

            button.AddChild(row);
            button.Pressed += onClick;
        }

        private void OnBgChildEntered(Node child)
        {
            Callable.From(SyncWithCurrentBackground).CallDeferred();
        }

        private void OnBgChildExiting(Node child)
        {
            Callable.From(SyncWithCurrentBackground).CallDeferred();
        }

        private void OnTreeExiting()
        {
            StopPreviewTick();
            ClearPreviewContent();
            MeixuSelectVfx.Detach();
            if (_bgContainer is not null && GodotObject.IsInstanceValid(_bgContainer))
            {
                _bgContainer.ChildEnteredTree -= OnBgChildEntered;
                _bgContainer.ChildExitingTree -= OnBgChildExiting;
            }
            _root.TreeExiting -= OnTreeExiting;
        }

        private void SyncWithCurrentBackground()
        {
            if (!GodotObject.IsInstanceValid(_root) || !GodotObject.IsInstanceValid(_screen))
                return;

            bool isMeixu = FindMeixuBgTextureRect() is not null
                || _screen.Lobby?.LocalPlayer.character is MeixuCharacter;

            _root.Visible = isMeixu;
            if (!isMeixu)
            {
                SetOpen(false);
                MeixuSelectVfx.Detach();
                return;
            }

            _useWorkshop = LoadUseWorkshop();
            _useSpine = LoadUseSpineModel();
            ApplyCurrentBackground();
            RefreshOptionVisuals();
        }

        private void SelectVariant(bool useWorkshop)
        {
            _useWorkshop = useWorkshop;
            SaveUseWorkshop(useWorkshop);
            bool applied = ApplyCurrentBackground();
            RefreshOptionVisuals();
            MainFile.Logger.Info(
                $"[T2MOD-SELFTEST] MeixuCharacterSelectMenu selected: workshop={_useWorkshop} applied={applied}");
        }

        private void SelectCombatModel(bool useSpine)
        {
            _useSpine = useSpine;
            SaveUseSpineModel(useSpine);
            RefreshOptionVisuals();
            if (_isOpen)
                RebuildPreviewContent();
            MainFile.Logger.Info(
                $"[T2MOD-SELFTEST] MeixuCharacterSelectMenu combatModel: spine={_useSpine}");
        }

        private void ToggleCombatBgm()
        {
            MeixuAudio.SetPlayCombatBgm(!MeixuAudio.PlayCombatBgm);
            RefreshOptionVisuals();
            MainFile.Logger.Info(
                $"[T2MOD-SELFTEST] MeixuCharacterSelectMenu combatBgm={MeixuAudio.PlayCombatBgm}");
        }

        private void SetOpen(bool open)
        {
            _isOpen = open;
            _drawer.Visible = open;
            _previewCard.Visible = open;
            _handleLabel.Text = open ? "×" : "≡";
            _handle.TooltipText = open
                ? ResolveText("MEIXU_BG_MENU_CLOSE.title", "收起外观选项")
                : ResolveText("MEIXU_BG_MENU_OPEN.title", "切换玫叙立绘与战斗形象");

            if (open && _root.Visible)
            {
                RefreshOptionVisuals();
                RebuildPreviewContent();
                StartPreviewTick();
            }
            else
            {
                StopPreviewTick();
                ClearPreviewContent();
            }
        }

        private void RebuildPreviewContent()
        {
            ClearPreviewContent();
            _previewHeaderLabel.Text = _useSpine
                ? ResolveText("MEIXU_MODEL_OPT_SPINE.title", "魔女骨骼动画（2/2）")
                : ResolveText("MEIXU_MODEL_OPT_CHIBI.title", "Q版帧动画（1/2）");
            _previewHintLabel.Text = ResolveText("MEIXU_MODEL_PREVIEW_HINT.title", "点击小人预览动作");

            if (_useSpine)
            {
                var sprite = MeixuSpineVisuals.CreateSpineSprite(scale: 0.48f);
                if (sprite is not null)
                {
                    sprite.Name = "SpinePreviewSprite";
                    sprite.Position = new Vector2(138f, 296f);
                    _previewStage.AddChild(sprite);
                    _previewSpine = sprite;
                    _previewSpineReady = false;
                    _previewSpineWaitFrames = 0;
                    _spineDemoIndex = 0;
                    Callable.From(TryInitSpinePreview).CallDeferred();
                    return;
                }
            }

            // Classic Chibi 16-frame animated preview (or fallback if Spine failed to load)
            EnsureChibiFramesLoaded();
            var texRect = new TextureRect
            {
                Name = "ChibiPreviewTexture",
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = new Vector2(14f, 24f),
                Size = new Vector2(240f, 260f),
                PivotOffset = new Vector2(120f, 180f),
                Texture = _chibiFrames?[0],
            };
            _previewStage.AddChild(texRect);
            _previewChibi = texRect;
            _chibiFrameIndex = 0;
            _chibiFrameTimer = 0f;
            _chibiBounceTimer = 0f;
        }

        private void ClearPreviewContent()
        {
            if (_previewSpine is not null && GodotObject.IsInstanceValid(_previewSpine))
                _previewSpine.QueueFree();
            _previewSpine = null;
            _previewSpineReady = false;

            if (_previewChibi is not null && GodotObject.IsInstanceValid(_previewChibi))
                _previewChibi.QueueFree();
            _previewChibi = null;
        }

        private void EnsureChibiFramesLoaded()
        {
            if (_chibiFrames is not null)
                return;
            _chibiFrames = new Texture2D?[MeixuCombatCues.IdleFrameCount];
            for (int i = 0; i < MeixuCombatCues.IdleFrameCount; i++)
            {
                string path = $"res://Meixu/images/charui/cues/idle/{i:D2}.png";
                if (ResourceLoader.Exists(path))
                    _chibiFrames[i] = ResourceLoader.Load<Texture2D>(path);
            }
        }

        private void TryInitSpinePreview()
        {
            if (_previewSpine is null || !GodotObject.IsInstanceValid(_previewSpine) || !_previewSpine.IsInsideTree())
                return;

            var mega = new MegaSprite(_previewSpine);
            var state = mega.TryGetAnimationState();
            if (state is null)
                return;

            state.SetAnimation("idle_loop", loop: true, trackId: 0);
            _previewSpineReady = true;
        }

        private void OnPreviewStageClicked()
        {
            if (_useSpine && _previewSpine is not null && GodotObject.IsInstanceValid(_previewSpine))
            {
                var mega = new MegaSprite(_previewSpine);
                var state = mega.TryGetAnimationState();
                if (state is null)
                    return;

                string clip = SpineDemoSequence[_spineDemoIndex % SpineDemoSequence.Length];
                _spineDemoIndex++;
                state.SetAnimation(clip, loop: false, trackId: 0);
                state.AddAnimation("idle_loop", delay: 0f, loop: true, trackId: 0);
                _previewHintLabel.Text = $"{ResolveText("MEIXU_MODEL_PREVIEW_HINT.title", "点击小人预览动作")} · {clip}";
                return;
            }

            if (_previewChibi is not null && GodotObject.IsInstanceValid(_previewChibi))
                _chibiBounceTimer = 0.36f;
        }

        private void StartPreviewTick()
        {
            if (_tickTree is not null && GodotObject.IsInstanceValid(_tickTree) && _tickCallback is not null)
                return;
            if (_root.GetTree() is not { } tree)
                return;
            _tickTree = tree;
            _tickCallback = OnPreviewTick;
            tree.ProcessFrame += _tickCallback;
        }

        private void StopPreviewTick()
        {
            if (_tickTree is not null && _tickCallback is not null && GodotObject.IsInstanceValid(_tickTree))
                _tickTree.ProcessFrame -= _tickCallback;
            _tickTree = null;
            _tickCallback = null;
        }

        private void OnPreviewTick()
        {
            if (!_isOpen || !GodotObject.IsInstanceValid(_root) || !_root.Visible)
            {
                StopPreviewTick();
                return;
            }

            float dt = _tickTree is not null && GodotObject.IsInstanceValid(_tickTree)
                ? (float)Math.Clamp(_tickTree.Root.GetProcessDeltaTime(), 0.001, 0.05)
                : 1f / 60f;

            if (_useSpine)
            {
                if (!_previewSpineReady && _previewSpine is not null && GodotObject.IsInstanceValid(_previewSpine))
                {
                    if (++_previewSpineWaitFrames <= 30)
                        TryInitSpinePreview();
                }
                return;
            }

            if (_previewChibi is null || !GodotObject.IsInstanceValid(_previewChibi) || _chibiFrames is null)
                return;

            _chibiFrameTimer += dt;
            if (_chibiFrameTimer >= MeixuCombatCues.IdleFrameDuration)
            {
                _chibiFrameTimer -= MeixuCombatCues.IdleFrameDuration;
                _chibiFrameIndex = (_chibiFrameIndex + 1) % MeixuCombatCues.IdleFrameCount;
                if (_chibiFrames[_chibiFrameIndex] is { } tex)
                    _previewChibi.Texture = tex;
            }

            if (_chibiBounceTimer > 0f)
            {
                _chibiBounceTimer = MathF.Max(0f, _chibiBounceTimer - dt);
                float t = 1f - (_chibiBounceTimer / 0.36f);
                float lunge = MathF.Sin(t * MathF.PI);
                _previewChibi.Position = new Vector2(14f + lunge * 22f, 24f - lunge * 12f);
                _previewChibi.RotationDegrees = lunge * 10f;
            }
            else
            {
                _previewChibi.Position = new Vector2(14f, 24f);
                _previewChibi.RotationDegrees = 0f;
            }
        }

        private bool ApplyCurrentBackground()
        {
            string path = _useWorkshop
                ? MeixuCharacter.WorkshopSelectBgPath
                : MeixuCharacter.RailwaySelectBgPath;
            if (!ResourceLoader.Exists(path))
                return false;

            TextureRect? bgRect = FindMeixuBgTextureRect();
            if (bgRect is null)
                return false;

            bgRect.Texture = ResourceLoader.Load<Texture2D>(path);
            MeixuSelectVfx.AttachOrSwitch(bgRect, isWorkshop: _useWorkshop);
            return true;
        }

        private TextureRect? FindMeixuBgTextureRect()
        {
            if (_bgContainer is null || !GodotObject.IsInstanceValid(_bgContainer))
                return null;

            foreach (Node child in _bgContainer.GetChildren())
            {
                if (!GodotObject.IsInstanceValid(child) || child.IsQueuedForDeletion())
                    continue;

                string name = child.Name.ToString();
                if (name.Contains("MEIXU", StringComparison.OrdinalIgnoreCase) && child is TextureRect direct)
                    return direct;

                if (child.FindChild("CharacterSelectBackground", recursive: true, owned: false) is TextureRect nested
                    && !nested.IsQueuedForDeletion())
                {
                    return nested;
                }
            }

            return null;
        }

        private void RefreshOptionVisuals()
        {
            string activeTag = ResolveText("MEIXU_BG_ACTIVE.title", "使用中");
            string switchTag = ResolveText("MEIXU_BG_SWITCH.title", "切换 ›");

            _workshopStateLabel.Text = _useWorkshop ? activeTag : switchTag;
            _railwayStateLabel.Text = _useWorkshop ? switchTag : activeTag;
            _workshopStateLabel.AddThemeColorOverride("font_color", _useWorkshop ? BorderGold : TextMuted);
            _railwayStateLabel.AddThemeColorOverride("font_color", _useWorkshop ? TextMuted : BorderGold);
            StyleOptionButton(_optionWorkshop, selected: _useWorkshop);
            StyleOptionButton(_optionRailway, selected: !_useWorkshop);

            _chibiStateLabel.Text = !_useSpine ? activeTag : switchTag;
            _spineStateLabel.Text = _useSpine ? activeTag : switchTag;
            _chibiStateLabel.AddThemeColorOverride("font_color", !_useSpine ? BorderGold : TextMuted);
            _spineStateLabel.AddThemeColorOverride("font_color", _useSpine ? BorderGold : TextMuted);
            StyleOptionButton(_optionChibi, selected: !_useSpine);
            StyleOptionButton(_optionSpine, selected: _useSpine);

            bool combatBgmOn = MeixuAudio.PlayCombatBgm;
            string onTag = ResolveText("MEIXU_TOGGLE_ON.title", "开启");
            string offTag = ResolveText("MEIXU_TOGGLE_OFF.title", "关闭");
            _combatBgmStateLabel.Text = combatBgmOn ? onTag : offTag;
            _combatBgmStateLabel.AddThemeColorOverride("font_color", combatBgmOn ? BorderGold : TextMuted);
            StyleOptionButton(_optionCombatBgm, selected: combatBgmOn);

            _drawer.Visible = _isOpen;
            _previewCard.Visible = _isOpen;
            _handleLabel.Text = _isOpen ? "×" : "≡";
            _handle.TooltipText = _isOpen
                ? ResolveText("MEIXU_BG_MENU_CLOSE.title", "收起外观选项")
                : ResolveText("MEIXU_BG_MENU_OPEN.title", "切换玫叙立绘与战斗形象");
        }

        private static void StyleHandleButton(Button button)
        {
            var normal = MakeBox(PanelBg, BorderGold, 2, 10);
            normal.CornerRadiusTopLeft = 0;
            normal.CornerRadiusBottomLeft = 0;
            normal.BorderWidthLeft = 0;

            var hover = (StyleBoxFlat)normal.Duplicate();
            hover.BgColor = SurfaceHover;

            var pressed = (StyleBoxFlat)normal.Duplicate();
            pressed.BgColor = SurfaceSelected;

            button.AddThemeStyleboxOverride("normal", normal);
            button.AddThemeStyleboxOverride("hover", hover);
            button.AddThemeStyleboxOverride("pressed", pressed);
        }

        private static void StyleOptionButton(Button button, bool selected)
        {
            var normal = MakeBox(
                selected ? SurfaceSelected : SurfaceRaised,
                selected ? BorderGold : BorderSubtle,
                selected ? 2 : 1,
                8);
            normal.BorderWidthLeft = 4;
            normal.BorderColor = selected ? BorderGold : AccentRose;

            var hover = (StyleBoxFlat)normal.Duplicate();
            hover.BgColor = SurfaceHover;
            hover.BorderColor = BorderGold;

            var pressed = (StyleBoxFlat)normal.Duplicate();
            pressed.BgColor = SurfaceSelected;
            pressed.BorderColor = BorderGold;

            button.AddThemeStyleboxOverride("normal", normal);
            button.AddThemeStyleboxOverride("hover", hover);
            button.AddThemeStyleboxOverride("pressed", pressed);
        }

        private static void StyleActionButton(Button button, int fontSize)
        {
            var normal = MakeBox(Colors.Transparent, Colors.Transparent, 0, 6);
            var hover = MakeBox(SurfaceHover, BorderGold, 1, 6);
            button.AddThemeStyleboxOverride("normal", normal);
            button.AddThemeStyleboxOverride("hover", hover);
            button.AddThemeStyleboxOverride("pressed", hover);
            button.AddThemeColorOverride("font_color", TextPrimary);
            button.AddThemeColorOverride("font_hover_color", BorderGold);
            button.AddThemeFontSizeOverride("font_size", fontSize);
        }

        private static StyleBoxFlat MakeBox(Color bg, Color border, int borderWidth, int radius)
        {
            var box = new StyleBoxFlat
            {
                BgColor = bg,
                BorderColor = border,
                AntiAliasing = true,
                AntiAliasingSize = 0.75f,
            };
            box.SetBorderWidthAll(borderWidth);
            box.SetCornerRadiusAll(radius);
            return box;
        }

        private static Label CreateLabel(string text, int fontSize, Color color)
        {
            var label = new Label
            {
                Text = text,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            label.AddThemeFontSizeOverride("font_size", fontSize);
            label.AddThemeColorOverride("font_color", color);
            return label;
        }

        private static string ResolveText(string key, string fallback)
        {
            var loc = new LocString("static_hover_tips", key);
            return loc.Exists() ? loc.GetFormattedText() : fallback;
        }
    }
}
