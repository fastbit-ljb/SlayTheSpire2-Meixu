using Godot;
using STS2RitsuLib.Utils;

namespace Meixu.Character;

internal static class MeixuTheme
{
    public static Color NameColor => new("#F4C96B");
    public static Color EnergyLabelOutlineColor => new("#783A47");
    public static Color DeckEntryCardColor => new("#C93B5B");
    public static Color EnergyOutlineColor => new("#9C1635");

    public const float FrameRed = 0.72f;
    public const float FrameGreen = 0.19f;
    public const float FrameBlue = 0.31f;
    public const float FrameBrightness = 0.95f;

    private static ShaderMaterial? _cardFrameMaterial;

    public static Material CardFrameMaterial => _cardFrameMaterial ??=
        MaterialUtils.CreateReplaceHueShaderMaterial(
            FrameRed, FrameGreen, FrameBlue, FrameBrightness);

    public const string EnergyPrefix = "meixu_arcana";

    public static string LargeEnergyIconPath =>
        "res://Meixu/images/charui/energy_large.png";
    public static string TextEnergyIconPath =>
        "res://Meixu/images/charui/energy_text.png";

    public const string PlaceholderLargeEnergyIconPath =
        "res://images/atlases/ui_atlas.sprites/card/energy_ironclad.tres";
    public const string PlaceholderTextEnergyIconPath =
        "res://images/packed/sprite_fonts/ironclad_energy_icon.png";

    public static string? ExistingLargeEnergyIconPath =>
        ResourceLoader.Exists(LargeEnergyIconPath)
            ? LargeEnergyIconPath
            : PlaceholderLargeEnergyIconPath;

    public static string? ExistingTextEnergyIconPath =>
        ResourceLoader.Exists(TextEnergyIconPath)
            ? TextEnergyIconPath
            : PlaceholderTextEnergyIconPath;
}
