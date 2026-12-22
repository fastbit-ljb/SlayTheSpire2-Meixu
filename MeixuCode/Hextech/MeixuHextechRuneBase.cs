using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;

namespace Meixu.Hextech;

/// <summary>
/// Shared base class for Meixu's optional HextechRunes (ARAM: Mayhem) augments.
/// Derives directly from vanilla RelicModel with Rarity == Starter per HextechRunes
/// external-interop contract so natural STS2 relic pools never roll these runes and
/// they are only injected into SharedRelicPool when HextechRunes is installed.
/// </summary>
public abstract class MeixuHextechRuneBase : RelicModel
{
    protected abstract string IconSlug { get; }

    public sealed override RelicRarity Rarity => RelicRarity.Starter;

    public sealed override string PackedIconPath =>
        $"res://Meixu/images/relics/{IconSlug}.png";

    protected sealed override string PackedIconOutlinePath =>
        $"res://Meixu/images/relics/{IconSlug}_outline.png";

    protected sealed override string BigIconPath =>
        $"res://Meixu/images/relics/big/{IconSlug}.png";
}
