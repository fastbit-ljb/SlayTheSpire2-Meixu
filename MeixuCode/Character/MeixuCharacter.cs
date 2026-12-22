using System.Collections.Generic;
using Godot;
using Meixu.Audio;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Godot;
using STS2RitsuLib.Scaffolding.Visuals.Definition;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;

namespace Meixu.Character;

public sealed class MeixuCharacter
    : ModCharacterTemplate<MeixuCardPool, MeixuRelicPool, MeixuPotionPool>
{
    public const int InitialHp = 80;
    public const int InitialGold = 99;
    public const int InitialMaxEnergy = 3;
    public const int InitialOrbSlots = 0;

    public static string CharacterUi(string fileName) =>
        "res://Meixu/images/charui/" + fileName;

    public static string CharacterScene(string fileName) =>
        "res://Meixu/scenes/charui/" + fileName;

    public const string SelectTransitionMatPath = "res://Meixu/materials/meixu_transition_mat.tres";

    public static string WorkshopSelectBgPath => CharacterUi("background_alt.png");
    public static string RailwaySelectBgPath => CharacterUi("background.png");
    public static string PrimarySelectBgPath => WorkshopSelectBgPath;
    public static string AltSelectBgPath => RailwaySelectBgPath;
    private static string CombatVisualPath => CharacterUi("combat.png");

    public override CharacterGender Gender => CharacterGender.Feminine;
    public override int StartingHp => InitialHp;
    public override int StartingGold => InitialGold;
    public override int MaxEnergy => InitialMaxEnergy;
    public override int BaseOrbSlotCount => InitialOrbSlots;
    public override string? PlaceholderCharacterId => "ironclad";
    public override Color NameColor => MeixuTheme.NameColor;
    public override Color EnergyLabelOutlineColor => MeixuTheme.EnergyLabelOutlineColor;
    public override float AttackAnimDelay => 0.20f;
    public override float CastAnimDelay => 0.25f;
    public override bool RequiresEpochAndTimeline => false;

    public override CharacterAssetProfile AssetProfile => new()
    {
        Scenes = new()
        {
            EnergyCounterPath = CharacterScene("energy.tscn"),
            MerchantAnimPath = CharacterScene("merchant.tscn"),
            RestSiteAnimPath = CharacterScene("rest.tscn"),
        },
        Ui = new()
        {
            IconTexturePath = CharacterUi("icon.png"),
            IconOutlineTexturePath = CharacterUi("icon_outline.png"),
            IconPath = CharacterScene("icon.tscn"),
            CharacterSelectBgPath = CharacterScene("background.tscn"),
            CharacterSelectIconPath = CharacterUi("select.png"),
            CharacterSelectLockedIconPath = CharacterUi("select_locked.png"),
            CharacterSelectTransitionPath = SelectTransitionMatPath,
            MapMarkerPath = CharacterUi("map_marker.png"),
        },
        Audio = new()
        {
            CharacterSelectSfx = MeixuAudio.SelectSfxEvent,
            CharacterTransitionSfx = MeixuAudio.TransitionSfxEvent,
        },
        Vfx = new(
            TrailStyle: new CharacterTrailStyle(
                OuterTrailModulate: new Color("#D93860"),
                OuterTrailWidth: 1.15f,
                InnerTrailModulate: new Color("#FFE49E"),
                InnerTrailWidth: 0.90f,
                BigSparksColor: new Color("#F4C96B"),
                LittleSparksColor: new Color("#FF7CA3"),
                PrimarySpriteModulate: new Color("#F4C96B"),
                SecondarySpriteModulate: new Color("#D93860"))),
    };

    protected override List<(AnimState, string)> AnimationStates =>
    [
        (new AnimState("cast"), "Cast"),
        (new AnimState("attack"), "Attack"),
        (new AnimState("hurt"), "Hit"),
        (new AnimState("cast"), "PowerUp"),
        (new AnimState("defend"), MeixuSpineVisuals.DefendTrigger),
        (new AnimState("cast_ultimate"), MeixuSpineVisuals.CastUltimateTrigger),
        (new AnimState("familiar_command"), MeixuSpineVisuals.FamiliarCommandTrigger),
        (new AnimState("victory"), MeixuSpineVisuals.VictoryTrigger),
    ];

    protected override NCreatureVisuals? TryCreateCreatureVisuals()
    {
        if (MeixuBgSwitcher.UseSpineCombatModel)
        {
            if (MeixuSpineVisuals.CreateCreatureVisuals() is { } spineVisuals)
                return spineVisuals;
        }

        string? texturePath = MeixuCombatCues.TryGetInitialTexturePath();
        if (texturePath is null && ResourceLoader.Exists(CombatVisualPath))
            texturePath = CombatVisualPath;
        if (texturePath is null)
            return null;

        Texture2D texture = ResourceLoader.Load<Texture2D>(texturePath);
        var visuals = RitsuGodotNodeFactories.CreateFromResource<NCreatureVisuals>(
            texture, MeixuCombatCues.BaseStyle);
        FitBoundsToBody(visuals, texture);
        return visuals;
    }

    protected override ModAnimStateMachine? SetupCustomCombatAnimationStateMachine(
        Node visualsRoot,
        CharacterModel character)
    {
        // When using the native Spine 4.2 rig, let vanilla NCreature use CharacterModel.GenerateAnimator
        if (visualsRoot is NCreatureVisuals { HasSpineAnimation: true })
            return null;

        VisualCueSet? cues = MeixuCombatCues.TryBuild();
        return cues is null
            ? null
            : ModAnimStateMachines.StandardCue(
                visualsRoot,
                character,
                idleName: "Idle",
                deadName: "Dead",
                hitName: "Hit",
                attackName: "Attack",
                cueSet: cues);
    }

    private static void FitBoundsToBody(NCreatureVisuals visuals, Texture2D texture)
    {
        const float scale = 0.80f;
        const float offsetY = -184f;
        Rect2I used = texture.GetImage().GetUsedRect();
        float half = texture.GetWidth() / 2f;
        float left = (used.Position.X - half) * scale;
        float right = (used.End.X - half) * scale;
        float top = offsetY + (used.Position.Y - texture.GetHeight() / 2f) * scale;
        float bottom = offsetY + (used.End.Y - texture.GetHeight() / 2f) * scale;

        if (visuals.GetNodeOrNull<Control>("%Bounds") is { } bounds)
        {
            bounds.Position = new Vector2(left, top);
            bounds.Size = new Vector2(right - left, bottom - top);
        }
        if (visuals.GetNodeOrNull<Marker2D>("%IntentPos") is { } intent)
            intent.Position = new Vector2((left + right) / 2f, top - 70f);
        if (visuals.GetNodeOrNull<Marker2D>("%CenterPos") is { } center)
            center.Position = new Vector2((left + right) / 2f, top + (bottom - top) * 0.6f);
    }

    public override List<string> GetArchitectAttackVfx() =>
    [
        "vfx/vfx_attack_blunt",
        "vfx/vfx_heavy_blunt",
        "vfx/vfx_attack_slash",
        "vfx/vfx_bloody_impact",
        "vfx/vfx_rock_shatter",
    ];
}
