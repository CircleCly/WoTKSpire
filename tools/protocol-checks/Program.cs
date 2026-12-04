using System.Buffers.Binary;
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using WotkEffects.WotkEffectsCode;

static void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException($"FAILED: {label}");
    Console.WriteLine($"PASS: {label}");
}

var senderSession = Guid.NewGuid();
var targetSession = Guid.NewGuid();
var screenGift = new GiftMessage(GiftAction.Wine, 217, GiftTargetKind.ScreenPosition, 0,
    new Vector2(0.37f, 0.89f), NetScreenType.Room);
var screenPacket = GiftProtocol.EncodeGift(screenGift, senderSession, 7);
Check(GiftProtocol.TryReadHeader(screenPacket, out var packetKind, out var session, out var sequence) &&
      packetKind == GiftPacketKind.Gift && session == senderSession && sequence == 7,
    "gift header includes magic, version, session, and sequence");
Check(GiftProtocol.TryDecodeGift(screenPacket, out var decodedScreen) && decodedScreen == screenGift,
    "screen gift round-trips all fields");

var playerGift = new GiftMessage(GiftAction.Shoe, 4, GiftTargetKind.Player, 7654321, default, NetScreenType.Room);
Check(GiftProtocol.TryDecodeGift(GiftProtocol.EncodeGift(playerGift, senderSession, 8), out var decodedPlayer) &&
      decodedPlayer == playerGift,
    "player-target gift round-trips all fields");

var hello = GiftProtocol.EncodeControl(GiftPacketKind.Hello, senderSession);
Check(hello.Length == GiftProtocol.HeaderLength &&
      GiftProtocol.TryReadHeader(hello, out var helloKind, out var helloSession, out var helloSequence) &&
      helloKind == GiftPacketKind.Hello && helloSession == senderSession && helloSequence == 0,
    "hello packet has a valid control header");
var ack = GiftProtocol.EncodeControl(GiftPacketKind.HelloAck, targetSession, senderSession);
Check(ack.Length == GiftProtocol.HelloAckPacketLength && ack.AsSpan(GiftProtocol.HeaderLength, 16).SequenceEqual(senderSession.ToByteArray()),
    "hello ack echoes the initiating session");

var wrongVersion = (byte[])screenPacket.Clone();
wrongVersion[4]++;
Check(!GiftProtocol.TryReadHeader(wrongVersion, out _, out _, out _), "rejects an incompatible protocol version");
Check(!GiftProtocol.TryDecodeGift(screenPacket[..^1], out _), "rejects a truncated packet");
var badKind = (byte[])screenPacket.Clone();
badKind[32] = byte.MaxValue;
Check(!GiftProtocol.TryDecodeGift(badKind, out _), "rejects an invalid target enum");
var badScreen = (byte[])screenPacket.Clone();
badScreen[33] = byte.MaxValue;
Check(!GiftProtocol.TryDecodeGift(badScreen, out _), "rejects an invalid screen enum");
var badAction = (byte[])screenPacket.Clone();
badAction[30] = byte.MaxValue;
Check(!GiftProtocol.TryDecodeGift(badAction, out _), "rejects an invalid gift enum");
var badCoordinate = (byte[])screenPacket.Clone();
BinaryPrimitives.WriteInt32LittleEndian(badCoordinate.AsSpan(34, 4), BitConverter.SingleToInt32Bits(float.NaN));
Check(!GiftProtocol.TryDecodeGift(badCoordinate, out _), "rejects non-finite coordinates");
var outsideCoordinate = (byte[])screenPacket.Clone();
BinaryPrimitives.WriteInt32LittleEndian(outsideCoordinate.AsSpan(34, 4), BitConverter.SingleToInt32Bits(8f));
Check(!GiftProtocol.TryDecodeGift(outsideCoordinate, out _), "rejects out-of-range coordinates");
var invalidTarget = (byte[])GiftProtocol.EncodeGift(playerGift with { TargetPlayerId = 0 }, senderSession, 9).Clone();
Check(!GiftProtocol.TryDecodeGift(invalidTarget, out _), "rejects a zero player target");

var gate = new GiftSequenceGate();
gate.SetSession(senderSession);
Check(gate.TryAccept(senderSession, 1), "accepts first sequence in a session");
Check(!gate.TryAccept(senderSession, 1) && !gate.TryAccept(senderSession, 1), "drops duplicate event sequences");
Check(!gate.TryAccept(senderSession, 0), "rejects a zero sequence");
Check(gate.TryAccept(senderSession, 3), "accepts a forward sequence");
Check(!gate.TryAccept(senderSession, 2), "rejects an older out-of-order sequence");
Check(!gate.TryAccept(targetSession, 4), "rejects packets from a stale or foreign session");
gate.SetSession(targetSession);
Check(gate.TryAccept(targetSession, 1), "new session resets sequence deduplication");

Console.WriteLine("All independent gift protocol checks passed.");
