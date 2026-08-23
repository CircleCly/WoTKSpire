using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace WotkEffects.WotkEffectsCode;

internal enum GiftAction : byte
{
    Flower,
    Egg
}

internal enum GiftTargetKind : byte
{
    ScreenPosition,
    Player
}

internal struct GiftMessage : INetMessage, IPacketSerializable
{
    private static readonly QuantizeParams PositionQuantization = new(-3f, 3f, 16);

    internal GiftAction Action;
    internal byte AudioVariant;
    internal GiftTargetKind TargetKind;
    internal ulong TargetPlayerId;
    internal Vector2 NormalizedPosition;
    internal NetScreenType SourceScreen;

    public bool ShouldBroadcast => true;

    public NetTransferMode Mode => NetTransferMode.Unreliable;

    public LogLevel LogLevel => LogLevel.VeryDebug;

    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteByte((byte)Action, 1);
        writer.WriteByte(AudioVariant, 1);
        writer.WriteByte((byte)TargetKind, 1);
        writer.WriteByte((byte)SourceScreen, 8);

        if (TargetKind == GiftTargetKind.Player)
        {
            writer.WriteULong(TargetPlayerId);
        }
        else
        {
            writer.WriteVector2(NormalizedPosition, PositionQuantization, PositionQuantization);
        }
    }

    public void Deserialize(PacketReader reader)
    {
        Action = (GiftAction)reader.ReadByte(1);
        AudioVariant = reader.ReadByte(1);
        TargetKind = (GiftTargetKind)reader.ReadByte(1);
        SourceScreen = (NetScreenType)reader.ReadByte();

        if (TargetKind == GiftTargetKind.Player)
        {
            TargetPlayerId = reader.ReadULong();
            NormalizedPosition = default;
        }
        else
        {
            TargetPlayerId = 0;
            NormalizedPosition = reader.ReadVector2(PositionQuantization, PositionQuantization);
        }
    }
}
