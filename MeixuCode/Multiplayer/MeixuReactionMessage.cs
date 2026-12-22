using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace Meixu.Multiplayer;

/// <summary>
/// Network message broadcasting one of Meixu's 4 custom chibi emotes across multiplayer peers.
/// Auto-discovered by vanilla MessageTypes.Initialize() via ReflectionHelper.GetSubtypesInMods&lt;INetMessage&gt;().
/// </summary>
public struct MeixuReactionMessage : INetMessage, IPacketSerializable
{
    private static readonly QuantizeParams PositionQuantize = new(-3f, 3f, 16);

    public byte EmoteIndex;
    public Vector2 NormalizedPosition;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Unreliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteByte(EmoteIndex);
        writer.WriteVector2(NormalizedPosition, PositionQuantize, PositionQuantize);
    }

    public void Deserialize(PacketReader reader)
    {
        EmoteIndex = reader.ReadByte();
        NormalizedPosition = reader.ReadVector2(PositionQuantize, PositionQuantize);
    }
}
