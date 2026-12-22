using System;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Reaction;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Runs;
using Meixu.Character;
using STS2RitsuLib;
using STS2RitsuLib.Lifecycle;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;

namespace Meixu.Multiplayer;

/// <summary>
/// Integrates 4 custom Meixu chibi multiplayer emotes directly INSIDE vanilla NReactionWheel
/// as an in-place second page (Plan A: Vanilla 8-wedge page <-> Meixu 4-wedge cardinal page).
/// Zero Harmony, zero reflection — uses Godot's public SetProcessInput(false) + GuiInput + ProcessFrame
/// and STS2's native INetMessage auto-discovery.
///
/// Controls while holding the vanilla Reaction Wheel hotkey (react_wheel, default V) in multiplayer:
/// - Move mouse & release react_wheel: fires the highlighted emote (native vanilla or Meixu chibi).
/// - Mouse Wheel / Right-Click / Tab while holding react_wheel: flips in-place between
///   Vanilla (8 wedges) and Meixu (4 cardinal wedges).
/// - Defaults to Meixu page when playing Meixu, and Vanilla page for other characters; remembers
///   manual flips within the current lobby/run.
/// </summary>
internal static class MeixuReactionWheel
{
    public const string OverlayNodeName = "MeixuEmoteWheelOverlay";

    private static readonly StringName ReactWheelAction = new("react_wheel");
    private const float CenterRadius = 70f;
    private const float DeadzoneSq = 16f;

    public static readonly string[] EmotePaths =
    [
        "res://Meixu/images/ui/emotes/meixu_emote_starry.png", // 0: UpWedge    (星星眼)
        "res://Meixu/images/ui/emotes/meixu_emote_broom.png",  // 1: RightWedge (扫帚出发)
        "res://Meixu/images/ui/emotes/meixu_emote_kitty.png",  // 2: DownWedge  (猫狐卖萌)
        "res://Meixu/images/ui/emotes/meixu_emote_melon.png",  // 3: LeftWedge  (吃瓜看戏)
    ];

    // Exact vanilla NReactionWheel wedge order (angles 0, pi/4, pi/2, 3pi/4, pi, 5pi/4, 3pi/2, 7pi/4)
    private static readonly string[] WedgeNames =
    [
        "RightWedge",     // 0
        "DownRightWedge", // 1
        "DownWedge",      // 2
        "DownLeftWedge",  // 3
        "LeftWedge",      // 4
        "UpLeftWedge",    // 5
        "UpWedge",        // 6
        "UpRightWedge",   // 7
    ];

    // Maps EmoteIndex (0=Up, 1=Right, 2=Down, 3=Left) -> WedgeIndex in WedgeNames
    private static readonly int[] EmoteToWedgeIndex = [6, 0, 2, 4];

    private static readonly Color VanillaPillBg = new(0.08f, 0.11f, 0.16f, 0.86f);
    private static readonly Color VanillaPillBorder = new(0.76f, 0.94f, 1.00f, 0.68f);
    private static readonly Color MeixuPillBg = new(0.20f, 0.08f, 0.14f, 0.90f);
    private static readonly Color MeixuPillBorder = new(1.00f, 0.80f, 0.50f, 0.88f);

    private static bool _registered;
    private static bool _frameHooked;
    private static INetGameService? _boundNetService;
    private static StartRunLobby? _activeLobby;
    private static Player? _localPlayer;

    private static NReactionWheel? _wheel;
    private static TextureRect? _marker;
    private static Control? _overlay;
    private static Control? _inputCatcher;
    private static readonly NReactionWheelWedge?[] Wedges = new NReactionWheelWedge?[8];
    private static readonly TextureRect?[] VanillaIcons = new TextureRect?[8];
    private static readonly TextureRect?[] MeixuIcons = new TextureRect?[4];
    private static readonly Texture2D?[] CachedTextures = new Texture2D?[4];
    private static StyleBoxFlat? _pillStyle;
    private static Label? _pillLabel;
    private static CenterContainer? _pillWrap;

    private static bool _isMeixuPage;
    private static bool _userChosePage;
    private static bool _wheelOpen;
    private static bool _reactActionWasDown;
    private static bool _tabWasDown;
    private static bool _ignoreNextMouseMotion;
    private static Vector2 _centerPosition;
    private static int _selectedWedgeIndex = -1;

    public static bool IsMeixuPage => _isMeixuPage;

    public static bool IsAttached =>
        _wheel is not null
        && GodotObject.IsInstanceValid(_wheel)
        && _overlay is not null
        && GodotObject.IsInstanceValid(_overlay)
        && !_wheel.IsProcessingInput();

    public static void Register()
    {
        if (_registered)
            return;
        _registered = true;

        ModNodeAttachmentRegistry.For(MainFile.ModId)
            .RegisterReadyChild<NReactionWheel, Control>(
                "meixu_reaction_wheel_emotes",
                _ => new Control(),
                AttachToWheel,
                new NodeAttachmentOptions
                {
                    Name = OverlayNodeName,
                    Order = 95,
                    DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName,
                    SetupTiming = NodeAttachmentSetupTiming.AfterAdd,
                });

        ModNodeAttachmentRegistry.For(MainFile.ModId)
            .RegisterReadyChild<NCharacterSelectScreen, Node>(
                "meixu_reaction_lobby_net",
                _ => new Node(),
                (screen, _) =>
                {
                    _activeLobby = screen.Lobby;
                    _localPlayer = null;
                    _userChosePage = false;
                    EnsureAttachedToLiveWheel();
                    BindNetService(screen.Lobby?.NetService);
                    SyncDefaultPageIfUnchosen();
                },
                new NodeAttachmentOptions
                {
                    Name = "MeixuReactionLobbyNet",
                    Order = 96,
                    DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName,
                    SetupTiming = NodeAttachmentSetupTiming.AfterAdd,
                });

        RitsuLibFramework.SubscribeLifecycle<RunStartedEvent>(e => OnRunEntered(e.RunState));
        RitsuLibFramework.SubscribeLifecycle<RunLoadedEvent>(e => OnRunEntered(e.RunState));
        RitsuLibFramework.SubscribeLifecycle<RoomEnteredEvent>(e =>
        {
            _activeLobby = null;
            EnsureAttachedToLiveWheel();
            BindNetService(RunManager.Instance?.NetService);
            if (_localPlayer is null)
                _localPlayer = ResolveLocalPlayer(e.RunState);
            SyncDefaultPageIfUnchosen();
        });
        RitsuLibFramework.SubscribeLifecycle<RunEndedEvent>(_ => OnRunExited());
        RitsuLibFramework.SubscribeLifecycle<RunCleaningUpEvent>(_ => OnRunExited());
    }

    private static void OnRunEntered(IRunState runState)
    {
        _activeLobby = null;
        _localPlayer = ResolveLocalPlayer(runState);
        _userChosePage = false;
        EnsureAttachedToLiveWheel();
        BindNetService(RunManager.Instance?.NetService);
        SetPage(_localPlayer?.Character is MeixuCharacter, markUserChoice: false);
    }

    private static void OnRunExited()
    {
        _localPlayer = null;
        _userChosePage = false;
    }

    private static Player? ResolveLocalPlayer(IRunState? runState)
    {
        if (runState is null)
            return null;
        var me = LocalContext.GetMe(runState.Players);
        if (me is not null)
            return me;
        return runState.Players.Count == 1 ? runState.Players[0] : null;
    }

    public static void EnsureAttachedToLiveWheel()
    {
        var wheel = NGame.Instance?.ReactionWheel;
        if (wheel is null || !GodotObject.IsInstanceValid(wheel))
            return;

        if (wheel.GetNodeOrNull<Control>(OverlayNodeName) is { } existing && GodotObject.IsInstanceValid(existing))
        {
            AttachToWheel(wheel, existing);
            return;
        }

        var overlay = new Control { Name = OverlayNodeName };
        wheel.AddChild(overlay);
        AttachToWheel(wheel, overlay);
    }

    public static void BindNetService(INetGameService? netService)
    {
        if (ReferenceEquals(_boundNetService, netService))
            return;

        if (_boundNetService is not null)
        {
            try
            {
                _boundNetService.UnregisterMessageHandler<MeixuReactionMessage>(HandleRemoteReaction);
                _boundNetService.Disconnected -= OnNetDisconnected;
            }
            catch (Exception ex)
            {
                MainFile.Logger.Warn($"[Meixu][Emotes] Unregister old NetService failed: {ex.Message}");
            }
            _boundNetService = null;
        }

        if (netService is null || netService.Type == NetGameType.Singleplayer)
            return;

        try
        {
            netService.RegisterMessageHandler<MeixuReactionMessage>(HandleRemoteReaction);
            netService.Disconnected += OnNetDisconnected;
            _boundNetService = netService;
            MainFile.Logger.Info($"[Meixu][Emotes] Bound MeixuReactionMessage handler ({netService.Type}).");
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[Meixu][Emotes] Failed to bind NetService: {ex.Message}");
        }
    }

    private static void OnNetDisconnected(NetErrorInfo _)
    {
        BindNetService(null);
    }

    private static void AttachToWheel(NReactionWheel wheel, Control overlay)
    {
        _wheel = wheel;
        _overlay = overlay;
        _marker = wheel.GetNodeOrNull<TextureRect>("Marker");

        // Disable vanilla NReactionWheel._Input so releasing react_wheel on a Meixu wedge
        // never triggers NReaction.TextureToType(customTex) -> ArgumentOutOfRangeException.
        wheel.SetProcessInput(false);

        if (overlay.HasMeta("meixu_inwheel_built"))
        {
            ApplyPageVisuals(_isMeixuPage);
            EnsureFrameHooked(wheel);
            return;
        }
        overlay.SetMeta("meixu_inwheel_built", true);

        overlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        overlay.MouseFilter = Control.MouseFilterEnum.Ignore;

        // Preload custom chibi textures
        for (int i = 0; i < EmotePaths.Length; i++)
            CachedTextures[i] = ResourceLoader.Load<Texture2D>(EmotePaths[i]);

        // Cache all 8 vanilla wedges & their untouched vanilla TextureRect icons
        for (int w = 0; w < 8; w++)
        {
            var wedge = wheel.GetNodeOrNull<NReactionWheelWedge>(WedgeNames[w]);
            Wedges[w] = wedge;
            VanillaIcons[w] = wedge?.GetNodeOrNull<TextureRect>("TextureRect");
        }

        // Add upright Meixu chibi TextureRects directly inside the 4 cardinal vanilla wedges
        Vector2 iconSize = new(108f, 108f);
        for (int emoteIdx = 0; emoteIdx < 4; emoteIdx++)
        {
            int w = EmoteToWedgeIndex[emoteIdx];
            var wedge = Wedges[w];
            if (wedge is null)
                continue;

            var existingIcon = wedge.GetNodeOrNull<TextureRect>("MeixuEmoteIcon");
            if (existingIcon is not null && GodotObject.IsInstanceValid(existingIcon))
            {
                MeixuIcons[emoteIdx] = existingIcon;
                continue;
            }

            Vector2 wedgeSize = wedge.Size.X > 1f && wedge.Size.Y > 1f
                ? wedge.Size
                : new Vector2(182f, 188f);

            // wedge_2.png points along local +X (narrow inner edge on left, wide outer arc on right).
            // Shifting +12px along local +X centers the icon inside the widest area of every rotated wedge.
            var meixuIcon = new TextureRect
            {
                Name = "MeixuEmoteIcon",
                Texture = CachedTextures[emoteIdx],
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmapsAnisotropic,
                Size = iconSize,
                PivotOffset = iconSize * 0.5f,
                Position = wedgeSize * 0.5f - iconSize * 0.5f + new Vector2(12f, 0f),
                Rotation = -wedge.Rotation,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Visible = false,
            };
            wedge.AddChild(meixuIcon);
            MeixuIcons[emoteIdx] = meixuIcon;
        }

        // Fullscreen transparent input catcher active ONLY while wheel is open:
        // receives InputEventMouseMotion (.Relative) + Scroll Wheel / RMB page flips
        // and prevents clicks/scrolls from leaking to cards or buttons underneath.
        var catcher = new Control
        {
            Name = "MeixuWheelInputCatcher",
            TopLevel = true,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        catcher.GuiInput += OnCatcherGuiInput;
        overlay.AddChild(catcher);
        _inputCatcher = catcher;

        // Compact auto-centered page indicator pill cleanly below the bottom wedge
        Vector2 wheelCenter = wheel.Size * 0.5f;
        var pillWrap = new CenterContainer
        {
            Name = "PagePillWrap",
            Position = wheelCenter + new Vector2(-340f, 306f),
            Size = new Vector2(680f, 48f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _pillWrap = pillWrap;
        overlay.AddChild(pillWrap);

        var pillStyle = new StyleBoxFlat
        {
            BgColor = VanillaPillBg,
            BorderColor = VanillaPillBorder,
            BorderWidthTop = 2,
            BorderWidthBottom = 2,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            CornerRadiusTopLeft = 14,
            CornerRadiusTopRight = 14,
            CornerRadiusBottomLeft = 14,
            CornerRadiusBottomRight = 14,
            ContentMarginLeft = 18,
            ContentMarginRight = 18,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        };
        _pillStyle = pillStyle;

        var pillPanel = new PanelContainer
        {
            Name = "PagePill",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        pillPanel.AddThemeStyleboxOverride("panel", pillStyle);
        pillWrap.AddChild(pillPanel);

        var pillLabel = new Label
        {
            Name = "PagePillLabel",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        pillLabel.AddThemeFontSizeOverride("font_size", 22);
        pillLabel.AddThemeColorOverride("font_color", new Color(1f, 0.96f, 0.88f));
        pillLabel.AddThemeColorOverride("font_outline_color", new Color(0.10f, 0.04f, 0.08f));
        pillLabel.AddThemeConstantOverride("outline_size", 5);
        _pillLabel = pillLabel;
        pillPanel.AddChild(pillLabel);

        ApplyPageVisuals(_isMeixuPage);
        EnsureFrameHooked(wheel);
    }

    public static void SetPage(bool isMeixuPage, bool markUserChoice = true)
    {
        if (markUserChoice)
            _userChosePage = true;

        bool changed = _isMeixuPage != isMeixuPage;
        _isMeixuPage = isMeixuPage;

        if (changed)
            DeselectCurrentWedge();

        ApplyPageVisuals(_isMeixuPage);

        if (_wheelOpen && _wheel is not null && _marker is not null
            && GodotObject.IsInstanceValid(_wheel) && GodotObject.IsInstanceValid(_marker))
        {
            Vector2 center = (_wheel.Size - _marker.Size) * 0.5f;
            Vector2 offset = _marker.Position - center;
            if (offset.LengthSquared() >= DeadzoneSq)
            {
                float angle = Mathf.Atan2(offset.Y, offset.X);
                UpdateSelectionForAngle(angle);
            }
        }
    }

    public static void TogglePage()
    {
        SetPage(!_isMeixuPage, markUserChoice: true);
    }

    private static void SyncDefaultPageIfUnchosen()
    {
        if (_userChosePage)
            return;
        SetPage(IsLocalPlayerMeixu(), markUserChoice: false);
    }

    private static bool IsLocalPlayerMeixu()
    {
        if (_localPlayer is not null)
            return _localPlayer.Character is MeixuCharacter;

        if (RunManager.Instance is { IsInProgress: true } rm)
        {
            var runState = rm.DebugOnlyGetState();
            var me = ResolveLocalPlayer(runState);
            if (me is not null)
            {
                _localPlayer = me;
                return me.Character is MeixuCharacter;
            }
        }

        if (_activeLobby is { NetService: not null } lobby)
        {
            ulong netId = lobby.NetService.NetId;
            if (lobby.Players.Any(p => p.id == netId && p.character is MeixuCharacter))
                return true;
        }

        return false;
    }

    private static void ApplyPageVisuals(bool isMeixuPage)
    {
        // Show all 8 wedges on Vanilla page; show only the 4 cardinal wedges on Meixu page
        for (int w = 0; w < 8; w++)
        {
            var wedge = Wedges[w];
            if (wedge is null || !GodotObject.IsInstanceValid(wedge))
                continue;

            bool isCardinal = (w & 1) == 0;
            wedge.Visible = !isMeixuPage || isCardinal;

            if (VanillaIcons[w] is { } vIcon && GodotObject.IsInstanceValid(vIcon))
                vIcon.Visible = !isMeixuPage;
        }

        for (int i = 0; i < 4; i++)
        {
            if (MeixuIcons[i] is { } mIcon && GodotObject.IsInstanceValid(mIcon))
                mIcon.Visible = isMeixuPage;
        }

        if (_pillStyle is not null)
        {
            _pillStyle.BgColor = isMeixuPage ? MeixuPillBg : VanillaPillBg;
            _pillStyle.BorderColor = isMeixuPage ? MeixuPillBorder : VanillaPillBorder;
        }

        if (_pillLabel is not null && GodotObject.IsInstanceValid(_pillLabel))
            _pillLabel.Text = ResolvePageHintText(isMeixuPage);

        if (_pillWrap is not null && _wheel is not null
            && GodotObject.IsInstanceValid(_pillWrap) && GodotObject.IsInstanceValid(_wheel))
        {
            _pillWrap.Position = _wheel.Size * 0.5f + new Vector2(-340f, 306f);
        }
    }

    private static string ResolvePageHintText(bool isMeixuPage)
    {
        string key = isMeixuPage
            ? "MEIXU_EMOTE_PAGE_MEIXU.title"
            : "MEIXU_EMOTE_PAGE_VANILLA.title";
        try
        {
            if (LocManager.Instance is not null)
            {
                var loc = new LocString("static_hover_tips", key);
                if (loc.Exists())
                    return loc.GetFormattedText();
            }
        }
        catch
        {
            // Fallback below if localization tables are not ready yet
        }

        return isMeixuPage
            ? "Meixu (2/2) · Scroll / RMB: Vanilla"
            : "Vanilla (1/2) · Scroll / RMB: Meixu";
    }

    private static void EnsureFrameHooked(Node host)
    {
        if (_frameHooked)
            return;
        if (host.GetTree() is not { } tree)
            return;
        _frameHooked = true;
        tree.ProcessFrame += OnProcessFrame;
    }

    private static void OnProcessFrame()
    {
        if (_wheel is null || !GodotObject.IsInstanceValid(_wheel))
            return;

        // Keep NetService bound when transitioning into a multiplayer run
        if (RunManager.Instance?.NetService is { Type: not NetGameType.Singleplayer } runNet
            && !ReferenceEquals(_boundNetService, runNet))
        {
            BindNetService(runNet);
        }

        bool inMultiplayer = NGame.Instance?.ReactionContainer?.InMultiplayer == true;

        // Guard against disconnect, focus loss, or external close
        if (_wheelOpen && (!inMultiplayer || !_wheel.Visible || !DisplayServer.WindowIsFocused()))
        {
            HideWheel(warpCursor: false);
            _reactActionWasDown = false;
            _tabWasDown = false;
            return;
        }

        bool actionDown = Input.IsActionPressed(ReactWheelAction);
        bool justPressed = actionDown && !_reactActionWasDown;
        bool justReleased = !actionDown && _reactActionWasDown;
        _reactActionWasDown = actionDown;

        if (!inMultiplayer)
            return;

        if (justPressed && !_wheelOpen)
        {
            var focus = _wheel.GetViewport()?.GuiGetFocusOwner();
            if (focus is not (TextEdit or LineEdit))
                OpenWheel();
            return;
        }

        if (justReleased && _wheelOpen)
        {
            int chosenWedge = _selectedWedgeIndex;
            bool chosenIsMeixu = _isMeixuPage;
            Vector2 pos = _centerPosition;
            HideWheel(warpCursor: true);
            FireSelection(chosenIsMeixu, chosenWedge, pos);
            return;
        }

        if (_wheelOpen)
        {
            bool tabDown = Input.IsKeyPressed(Key.Tab);
            if (tabDown && !_tabWasDown)
                TogglePage();
            _tabWasDown = tabDown;
        }
    }

    private static void OpenWheel()
    {
        if (_wheel is null || _marker is null
            || !GodotObject.IsInstanceValid(_wheel) || !GodotObject.IsInstanceValid(_marker))
            return;

        SyncDefaultPageIfUnchosen();
        ApplyPageVisuals(_isMeixuPage);
        DeselectCurrentWedge();

        if (_localPlayer is null && RunManager.Instance is { IsInProgress: true } rm)
            _localPlayer = ResolveLocalPlayer(rm.DebugOnlyGetState());

        if (_localPlayer is not null)
            _marker.Texture = _localPlayer.Character.MapMarker;

        var viewport = _wheel.GetViewport();
        _centerPosition = viewport.GetMousePosition();
        _marker.Position = (_wheel.Size - _marker.Size) * 0.5f;
        _marker.Rotation = 0f;
        _wheel.GlobalPosition = _centerPosition - _wheel.Size * _wheel.Scale * 0.5f;
        _wheel.Visible = true;
        _wheelOpen = true;
        _ignoreNextMouseMotion = false;
        _tabWasDown = Input.IsKeyPressed(Key.Tab);

        if (_inputCatcher is not null && GodotObject.IsInstanceValid(_inputCatcher))
        {
            var vpRect = _wheel.GetViewportRect();
            _inputCatcher.Position = Vector2.Zero;
            _inputCatcher.Size = vpRect.Size;
            _inputCatcher.Visible = true;
            _inputCatcher.MouseFilter = Control.MouseFilterEnum.Stop;
        }

        Input.MouseMode = Input.MouseModeEnum.Hidden;
    }

    private static void HideWheel(bool warpCursor)
    {
        DeselectCurrentWedge();
        _wheelOpen = false;
        _ignoreNextMouseMotion = false;
        _tabWasDown = false;

        if (_inputCatcher is not null && GodotObject.IsInstanceValid(_inputCatcher))
        {
            _inputCatcher.Visible = false;
            _inputCatcher.MouseFilter = Control.MouseFilterEnum.Ignore;
        }

        Input.MouseMode = Input.MouseModeEnum.Visible;

        if (_wheel is not null && GodotObject.IsInstanceValid(_wheel))
        {
            if (warpCursor)
                WarpMouseToCenter();
            _wheel.Visible = false;
        }
    }

    private static void WarpMouseToCenter()
    {
        if (_wheel is null || !GodotObject.IsInstanceValid(_wheel))
            return;
        Input.WarpMouse(_wheel.GetViewportTransform() * _centerPosition);
    }

    private static void OnCatcherGuiInput(InputEvent inputEvent)
    {
        if (!_wheelOpen || _wheel is null || !GodotObject.IsInstanceValid(_wheel) || !_wheel.Visible)
            return;

        if (inputEvent is InputEventMouseMotion motion)
        {
            if (_ignoreNextMouseMotion)
            {
                _ignoreNextMouseMotion = false;
            }
            else
            {
                MoveMarker(motion.Relative);
                _ignoreNextMouseMotion = true;
                WarpMouseToCenter();
            }
            _inputCatcher?.GetViewport()?.SetInputAsHandled();
            return;
        }

        if (inputEvent is InputEventMouseButton { Pressed: true } mb)
        {
            if (mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.Right)
            {
                TogglePage();
                _inputCatcher?.GetViewport()?.SetInputAsHandled();
            }
            else if (mb.ButtonIndex == MouseButton.Left)
            {
                // Swallow stray left-clicks while holding react_wheel so nothing underneath activates
                _inputCatcher?.GetViewport()?.SetInputAsHandled();
            }
        }
    }

    private static void MoveMarker(Vector2 relative)
    {
        if (_wheel is null || _marker is null
            || !GodotObject.IsInstanceValid(_wheel) || !GodotObject.IsInstanceValid(_marker))
            return;

        Vector2 center = (_wheel.Size - _marker.Size) * 0.5f;
        Vector2 offset = (_marker.Position - center + relative).LimitLength(CenterRadius);
        _marker.Position = center + offset;

        if (offset.LengthSquared() < DeadzoneSq)
            return;

        float angle = Mathf.Atan2(offset.Y, offset.X);
        _marker.Rotation = angle - MathF.PI * 0.5f;
        UpdateSelectionForAngle(angle);
    }

    private static void UpdateSelectionForAngle(float angle)
    {
        int wedgeIndex;
        if (_isMeixuPage)
        {
            // Full 360 deg divided into 4 crisp 90-degree cardinal wedges:
            // 0=Right (wedge 0), 1=Down (wedge 2), 2=Left (wedge 4), 3=Up (wedge 6)
            float wrapped = Mathf.Wrap(angle + MathF.PI * 0.25f, 0f, MathF.PI * 2f);
            int sector = (int)(wrapped / (MathF.PI * 0.5f)) & 3;
            wedgeIndex = sector * 2;
        }
        else
        {
            // Exact vanilla 8-wedge angle partition
            float wrapped = Mathf.Wrap(angle + MathF.PI / 8f, 0f, MathF.PI * 2f);
            wedgeIndex = (int)(wrapped / (MathF.PI / 4f)) & 7;
        }

        if (wedgeIndex == _selectedWedgeIndex)
            return;

        DeselectCurrentWedge();
        _selectedWedgeIndex = wedgeIndex;
        if (Wedges[wedgeIndex] is { } next && GodotObject.IsInstanceValid(next))
            next.OnSelected();
    }

    private static void DeselectCurrentWedge()
    {
        if (_selectedWedgeIndex >= 0 && _selectedWedgeIndex < 8)
        {
            var prev = Wedges[_selectedWedgeIndex];
            if (prev is not null && GodotObject.IsInstanceValid(prev))
                prev.OnDeselected();
        }
        _selectedWedgeIndex = -1;
    }

    private static void FireSelection(bool isMeixuPage, int wedgeIndex, Vector2 screenPos)
    {
        if (wedgeIndex < 0 || wedgeIndex >= 8)
            return;

        if (!isMeixuPage)
        {
            var wedge = Wedges[wedgeIndex];
            if (wedge is not null && GodotObject.IsInstanceValid(wedge))
                NGame.Instance?.ReactionContainer?.DoLocalReaction(wedge.Reaction, screenPos);
            return;
        }

        int emoteIndex = WedgeIndexToEmoteIndex(wedgeIndex);
        if (emoteIndex >= 0)
            SendLocalEmote(emoteIndex, screenPos);
    }

    private static int WedgeIndexToEmoteIndex(int wedgeIndex) => wedgeIndex switch
    {
        6 => 0, // UpWedge    -> starry
        0 => 1, // RightWedge -> broom
        2 => 2, // DownWedge  -> kitty
        4 => 3, // LeftWedge  -> melon
        _ => -1,
    };

    public static void SendLocalEmote(int emoteIndex, Vector2 screenPos)
    {
        if ((uint)emoteIndex >= (uint)EmotePaths.Length)
            return;

        var container = NGame.Instance?.ReactionContainer;
        if (container is null || !GodotObject.IsInstanceValid(container))
            return;

        SpawnEmote(container, emoteIndex, screenPos);

        if (_boundNetService is { Type: not NetGameType.Singleplayer } net)
        {
            var msg = new MeixuReactionMessage
            {
                EmoteIndex = (byte)emoteIndex,
                NormalizedPosition = NetCursorHelper.GetNormalizedPosition(screenPos, container),
            };
            net.SendMessage(msg);
        }
    }

    private static void HandleRemoteReaction(MeixuReactionMessage message, ulong senderId)
    {
        if ((uint)message.EmoteIndex >= (uint)EmotePaths.Length)
            return;

        var container = NGame.Instance?.ReactionContainer;
        if (container is null || !GodotObject.IsInstanceValid(container))
            return;

        Vector2 pos = NetCursorHelper.GetControlSpacePosition(message.NormalizedPosition, container);
        SpawnEmote(container, message.EmoteIndex, pos);
    }

    public static NReaction? SpawnEmote(NReactionContainer container, int emoteIndex, Vector2 screenPos)
    {
        if ((uint)emoteIndex >= (uint)EmotePaths.Length)
            return null;

        var tex = CachedTextures[emoteIndex] ?? ResourceLoader.Load<Texture2D>(EmotePaths[emoteIndex]);
        if (tex is null)
            return null;
        CachedTextures[emoteIndex] = tex;

        var reaction = NReaction.Create(tex);
        reaction.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmapsAnisotropic;
        container.AddChildSafely(reaction);
        // reaction.tscn uses FullRect anchors (anchor_right=1, anchor_bottom=1) with negative offsets;
        // reset to TopLeft AFTER AddChild so Size=(96,96) never inflates to viewport+96!
        reaction.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        reaction.Size = new Vector2(96f, 96f);
        reaction.PivotOffset = new Vector2(48f, 48f);
        reaction.GlobalPosition = screenPos - reaction.Size * 0.5f;
        reaction.BeginAnim();
        return reaction;
    }
}
