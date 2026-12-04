using System.Buffers.Binary;
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;

namespace WotkEffects.WotkEffectsCode;

internal enum GiftPacketKind : byte { Hello = 1, HelloAck = 2, Gift = 3 }

internal static class GiftProtocol
{
    internal const uint Magic = 0x574F544B; // WOTK
    internal const byte Version = 2;
    internal const int HeaderLength = 30;
    internal const int GiftPacketLength = 42;
    internal const int CreatureGiftPacketLength = 46;
    internal const int HelloAckPacketLength = 46;
    internal const int MaxPacketLength = 64;

    internal static byte[] EncodeControl(GiftPacketKind kind, Guid senderSession, Guid echoedSession = default)
    {
        var hasEcho = echoedSession != Guid.Empty;
        var packet = CreateHeader(kind, senderSession, 0, hasEcho ? 16 : 0);
        if (hasEcho) echoedSession.TryWriteBytes(packet.AsSpan(HeaderLength, 16));
        return packet;
    }

    internal static byte[] EncodeGift(GiftMessage gift, Guid senderSession, ulong sequence)
    {
        var packetLength = gift.TargetKind == GiftTargetKind.Creature ? CreatureGiftPacketLength : GiftPacketLength;
        var packet = CreateHeader(GiftPacketKind.Gift, senderSession, sequence, packetLength - HeaderLength);
        packet[30] = (byte)gift.Action;
        packet[31] = gift.EffectSeed;
        packet[32] = (byte)gift.TargetKind;
        packet[33] = (byte)gift.SourceScreen;
        if (gift.TargetKind == GiftTargetKind.Player)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(packet.AsSpan(34, 8), gift.TargetPlayerId);
        }
        else if (gift.TargetKind == GiftTargetKind.Creature)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(34, 4), gift.TargetCombatId);
            BinaryPrimitives.WriteUInt64LittleEndian(packet.AsSpan(38, 8), gift.TargetCombatScope);
        }
        else
        {
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(34, 4), BitConverter.SingleToInt32Bits(gift.NormalizedPosition.X));
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(38, 4), BitConverter.SingleToInt32Bits(gift.NormalizedPosition.Y));
        }
        return packet;
    }

    internal static bool TryReadHeader(byte[] packet, out GiftPacketKind kind, out Guid senderSession, out ulong sequence)
    {
        kind = default;
        senderSession = default;
        sequence = 0;
        if (packet.Length < HeaderLength || packet.Length > MaxPacketLength ||
            BinaryPrimitives.ReadUInt32LittleEndian(packet) != Magic || packet[4] != Version ||
            packet[5] is < (byte)GiftPacketKind.Hello or > (byte)GiftPacketKind.Gift)
            return false;

        kind = (GiftPacketKind)packet[5];
        senderSession = new Guid(packet.AsSpan(6, 16));
        sequence = BinaryPrimitives.ReadUInt64LittleEndian(packet.AsSpan(22, 8));
        return senderSession != Guid.Empty;
    }

    internal static bool TryDecodeGift(byte[] packet, out GiftMessage gift)
    {
        gift = default;
        if ((packet.Length != GiftPacketLength && packet.Length != CreatureGiftPacketLength) ||
            !TryReadHeader(packet, out var kind, out _, out var sequence) ||
            kind != GiftPacketKind.Gift || sequence == 0)
            return false;

        var action = (GiftAction)packet[30];
        var targetKind = (GiftTargetKind)packet[32];
        var screen = (NetScreenType)packet[33];
        if (action is < GiftAction.Flower or > GiftAction.Shoe ||
            targetKind is < GiftTargetKind.ScreenPosition or > GiftTargetKind.Creature ||
            !Enum.IsDefined(screen)) return false;

        if (targetKind == GiftTargetKind.Player)
        {
            if (packet.Length != GiftPacketLength) return false;
            var targetId = BinaryPrimitives.ReadUInt64LittleEndian(packet.AsSpan(34, 8));
            if (targetId == 0) return false;
            gift = new GiftMessage(action, packet[31], targetKind, targetId, default, screen);
            return true;
        }

        if (targetKind == GiftTargetKind.Creature)
        {
            if (packet.Length != CreatureGiftPacketLength) return false;
            var combatId = BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(34, 4));
            var combatScope = BinaryPrimitives.ReadUInt64LittleEndian(packet.AsSpan(38, 8));
            if (combatScope == 0) return false;
            gift = new GiftMessage(action, packet[31], targetKind, 0, default, screen, combatId, combatScope);
            return true;
        }

        if (packet.Length != GiftPacketLength) return false;
        var x = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(34, 4)));
        var y = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(38, 4)));
        if (!float.IsFinite(x) || !float.IsFinite(y) || x < -0.25f || x > 1.25f || y < -0.25f || y > 1.25f)
            return false;
        gift = new GiftMessage(action, packet[31], targetKind, 0, new Vector2(x, y), screen);
        return true;
    }

    private static byte[] CreateHeader(GiftPacketKind kind, Guid senderSession, ulong sequence, int payloadLength)
    {
        var packet = new byte[HeaderLength + payloadLength];
        BinaryPrimitives.WriteUInt32LittleEndian(packet, Magic);
        packet[4] = Version;
        packet[5] = (byte)kind;
        senderSession.TryWriteBytes(packet.AsSpan(6, 16));
        BinaryPrimitives.WriteUInt64LittleEndian(packet.AsSpan(22, 8), sequence);
        return packet;
    }
}

internal sealed class GiftSequenceGate
{
    private Guid _session;
    private ulong _lastSequence;

    internal void SetSession(Guid session)
    {
        _session = session;
        _lastSequence = 0;
    }

    internal bool TryAccept(Guid session, ulong sequence)
    {
        if (session == Guid.Empty || session != _session || sequence == 0 || sequence <= _lastSequence)
            return false;
        _lastSequence = sequence;
        return true;
    }
}
