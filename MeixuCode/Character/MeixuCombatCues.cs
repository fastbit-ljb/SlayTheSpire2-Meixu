using System.Linq;
using Godot;
using STS2RitsuLib.Scaffolding.Visuals.Definition;

namespace Meixu.Character;

internal static class MeixuCombatCues
{
    public const int IdleFrameCount = 16;
    public const float IdleFrameDuration = 0.1167f;

    public static VisualNodeStyle BaseStyle => VisualNodeStyle.Empty
        .WithScale(0.80f)
        .WithPosition(new Vector2(0f, -184f));

    private static string IdleFramePath(int index) =>
        $"res://Meixu/images/charui/cues/idle/{index:D2}.png";

    private static bool AreAllFramesValid()
    {
        for (int i = 0; i < IdleFrameCount; i++)
        {
            string path = IdleFramePath(i);
            if (!ResourceLoader.Exists(path))
                return false;
            var tex = ResourceLoader.Load<Texture2D>(path);
            if (tex is null || tex.GetWidth() != 512 || tex.GetHeight() != 512)
                return false;
        }
        return true;
    }

    public static string? TryGetInitialTexturePath() =>
        AreAllFramesValid() ? IdleFramePath(0) : null;

    public static VisualCueSet? TryBuild()
    {
        if (!AreAllFramesValid())
            return null;

        var baseStyle = BaseStyle;

        return VisualCueSetBuilder.Create()
            .Sequence("Idle", seq =>
            {
                seq.DefaultStyle(baseStyle).Loop(true);
                foreach (int i in Enumerable.Range(0, IdleFrameCount))
                    seq.Frame(IdleFramePath(i), IdleFrameDuration);
            })
            .Sequence("Attack", seq =>
            {
                seq.DefaultStyle(baseStyle).Loop(false)
                    .Frame(IdleFramePath(0), 0.050f,
                        baseStyle.WithPosition(new Vector2(-12f, -180f))
                            .WithScale(new Vector2(0.82f, 0.77f))
                            .WithRotationDegrees(-6f))
                    .Frame(IdleFramePath(4), 0.055f,
                        baseStyle.WithPosition(new Vector2(36f, -198f))
                            .WithScale(new Vector2(0.84f, 0.78f))
                            .WithRotationDegrees(10f))
                    .Frame(IdleFramePath(7), 0.095f,
                        baseStyle.WithPosition(new Vector2(56f, -202f))
                            .WithScale(new Vector2(0.86f, 0.76f))
                            .WithRotationDegrees(14f))
                    .Frame(IdleFramePath(10), 0.065f,
                        baseStyle.WithPosition(new Vector2(34f, -194f))
                            .WithRotationDegrees(7f))
                    .Frame(IdleFramePath(13), 0.055f,
                        baseStyle.WithPosition(new Vector2(12f, -187f))
                            .WithRotationDegrees(2f))
                    .Frame(IdleFramePath(0), 0.045f, baseStyle);
            })
            .Sequence("Hit", seq =>
            {
                seq.DefaultStyle(baseStyle).Loop(false)
                    .Frame(IdleFramePath(0), 0.060f,
                        baseStyle.WithPosition(new Vector2(-24f, -184f))
                            .WithRotationDegrees(-10f)
                            .WithModulate(new Color(1f, 0.62f, 0.62f, 1f)))
                    .Frame(IdleFramePath(4), 0.090f,
                        baseStyle.WithPosition(new Vector2(-38f, -192f))
                            .WithRotationDegrees(-15f)
                            .WithModulate(new Color(1f, 0.54f, 0.54f, 1f)))
                    .Frame(IdleFramePath(8), 0.070f,
                        baseStyle.WithPosition(new Vector2(-20f, -186f))
                            .WithRotationDegrees(-7f)
                            .WithModulate(new Color(1f, 0.82f, 0.82f, 1f)))
                    .Frame(IdleFramePath(12), 0.060f,
                        baseStyle.WithPosition(new Vector2(-6f, -184f))
                            .WithRotationDegrees(-2f)
                            .WithModulate(Colors.White))
                    .Frame(IdleFramePath(0), 0.045f, baseStyle.WithModulate(Colors.White));
            })
            .Sequence("Dead", seq =>
            {
                seq.DefaultStyle(baseStyle).Loop(false)
                    .Frame(IdleFramePath(0), 0.140f,
                        baseStyle.WithPosition(new Vector2(-4f, -174f))
                            .WithRotationDegrees(-16f)
                            .WithModulate(new Color(0.88f, 0.84f, 0.86f, 1f)))
                    .Frame(IdleFramePath(4), 0.150f,
                        baseStyle.WithPosition(new Vector2(-12f, -150f))
                            .WithRotationDegrees(-46f)
                            .WithModulate(new Color(0.74f, 0.70f, 0.74f, 1f)))
                    .Frame(IdleFramePath(8), 0.160f,
                        baseStyle.WithPosition(new Vector2(-20f, -120f))
                            .WithRotationDegrees(-76f)
                            .WithModulate(new Color(0.62f, 0.58f, 0.64f, 1f)))
                    .Frame(IdleFramePath(0), 0.200f,
                        baseStyle.WithPosition(new Vector2(-24f, -108f))
                            .WithRotationDegrees(-86f)
                            .WithModulate(new Color(0.55f, 0.52f, 0.58f, 1f)));
            })
            .Build();
    }
}
