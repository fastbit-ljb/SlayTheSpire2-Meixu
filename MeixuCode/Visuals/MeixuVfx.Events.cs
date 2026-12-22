using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;

namespace Meixu.Visuals;

/// <summary>
/// Dedicated combat VFX entry points for Meixu's 3 Event cards and Event Power.
/// Reuses existing ZIndex=0 archetype emitters with romantic rose/starlight palettes.
/// </summary>
internal static partial class MeixuVfx
{
    public static void PlayPetalVow(Player? player)
    {
        PlayArcaneChannel(player, ChannelStyle.AstralSurge);
        PlayPowerTriggerPing(player?.Creature, MagicElement.Rose);
        PlayRelicPulse(player, MagicElement.Starlight);
    }

    public static void PlayHeartflutterEmbraceCast(Player? player)
    {
        PlayAllyBlessing(player, player?.Creature, MagicElement.Rose);
        PlayRelicPulse(player, MagicElement.Rose);
    }

    public static void PlayHeartflutterEmbraceProc(Player? player)
    {
        PlayPowerTriggerPing(player?.Creature, MagicElement.Rose);
    }

    public static void PlayBunnyEarMischief(Player? player, Creature? target)
    {
        PlayRoseBladeSlash(player, target);
        PlayElementalBolt(player, target, MagicElement.Rose, heavy: false);
    }

    public static void PlayCheekPinchSmile(Player? player)
    {
        PlayAllyBlessing(player, player?.Creature, MagicElement.Starlight);
        PlayPowerTriggerPing(player?.Creature, MagicElement.Aether);
    }
}
