using Godot;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Character;

public sealed class MeixuCardPool : TypeListCardPoolModel
{
    public override string Title => "Meixu Cards";
    public override string EnergyColorName => MeixuTheme.EnergyPrefix;
    public override Color DeckEntryCardColor => MeixuTheme.DeckEntryCardColor;
    public override Color EnergyOutlineColor => MeixuTheme.EnergyOutlineColor;
    public override Material? PoolFrameMaterial => MeixuTheme.CardFrameMaterial;
    public override string? BigEnergyIconPath => MeixuTheme.ExistingLargeEnergyIconPath;
    public override string? TextEnergyIconPath => MeixuTheme.ExistingTextEnergyIconPath;
    public override bool IsColorless => false;
}

public sealed class MeixuRelicPool : TypeListRelicPoolModel
{
    public override string EnergyColorName => MeixuTheme.EnergyPrefix;
}

public sealed class MeixuPotionPool : TypeListPotionPoolModel
{
    public override string EnergyColorName => MeixuTheme.EnergyPrefix;
}
