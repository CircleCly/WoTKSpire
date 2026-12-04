using System.Runtime.InteropServices;
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Transport.Steam;
using MegaCrit.Sts2.Core.Runs;
using Steamworks;

namespace WotkEffects.WotkEffectsCode;

/// <summary>Direct SteamNetworkingMessages transport, independent of the game's host relay.</summary>
internal sealed class SteamGiftTransport : IDisposable
{
    private const string MemberDataKey = "WotkEffects.Protocol";
    private const int Channel = 0x574F;
    private const int MaxReceivePerFrame = 32;
    private const int MaxEventsPerSecond = 20;
    private const int ReliableSendFlag = 8;

    private sealed class PeerState
    {
        public Guid Session;
        public bool HasSession;
        public bool Compatible;
        public readonly GiftSequenceGate SequenceGate = new();
        public double WindowStarted;
        public int EventsInWindow;
        public double PacketWindowStarted;
        public int PacketsInWindow;
        public ulong LastHelloAt;
    }

    private readonly Dictionary<ulong, PeerState> _peers = [];
    private Callback<SteamNetworkingMessagesSessionRequest_t>? _sessionRequestCallback;
    private Action<GiftMessage, ulong>? _onGift;
    private CSteamID? _lobby;
    private Guid _sessionId;
    private ulong _eventSequence;
    private ulong _lastDiscoveryAt;
    private ulong _localNetId;
    private bool _advertised;
    private bool _disposed;

    internal SteamGiftTransport() { }

    internal void Update(INetGameService? service, Action<GiftMessage, ulong> onGift)
    {
        if (_disposed) return;
        _onGift = onGift;
        var lobby = GetSteamLobby(service);
        if (lobby is null || service is not { IsConnected: true } || !RunManager.Instance.IsInProgress)
        {
            Reset();
            return;
        }

        var localId = service.NetId;
        if (_lobby != lobby || _localNetId != localId)
        {
            Reset();
            _lobby = lobby;
            _localNetId = localId;
            _sessionId = Guid.NewGuid();
            _eventSequence = 0;
        }

        try
        {
            _sessionRequestCallback ??= Callback<SteamNetworkingMessagesSessionRequest_t>.Create(OnSessionRequest);
            if (!_advertised)
            {
                SteamMatchmaking.SetLobbyMemberData(lobby.Value, MemberDataKey, GiftProtocol.Version.ToString());
                _advertised = true;
            }
            DiscoverPeers();
            ReceivePackets();
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"Independent Steam gift transport is unavailable: {exception.Message}");
            Reset();
        }
    }

    internal void Send(GiftMessage gift)
    {
        if (_disposed || _lobby is null || _sessionId == Guid.Empty) return;
        var packet = GiftProtocol.EncodeGift(gift, _sessionId, ++_eventSequence);
        foreach (var (peerId, peer) in _peers)
        {
            if (peer.Compatible && IsCurrentRunMember(peerId))
            {
                TrySend(peerId, packet);
            }
        }
    }

    private static CSteamID? GetSteamLobby(INetGameService? service) => service switch
    {
        NetHostGameService { NetHost: SteamHost host } => host.LobbyId,
        NetClientGameService { NetClient: MegaCrit.Sts2.Core.Multiplayer.Transport.Steam.SteamClient client } => client.LobbyId,
        _ => null
    };

    private void DiscoverPeers()
    {
        var now = Time.GetTicksMsec();
        if (now - _lastDiscoveryAt < 1000) return;
        _lastDiscoveryAt = now;
        if (_lobby is not { } lobby) return;

        var currentMembers = new HashSet<ulong>();
        var memberCount = SteamMatchmaking.GetNumLobbyMembers(lobby);
        for (var index = 0; index < memberCount; index++)
        {
            var memberId = SteamMatchmaking.GetLobbyMemberByIndex(lobby, index).m_SteamID;
            if (memberId == _localNetId || !IsCurrentRunMember(memberId)) continue;
            currentMembers.Add(memberId);
            if (SteamMatchmaking.GetLobbyMemberData(lobby, new CSteamID(memberId), MemberDataKey) != GiftProtocol.Version.ToString())
            {
                RemovePeer(memberId);
                continue;
            }

            if (!_peers.TryGetValue(memberId, out var peer))
            {
                peer = new PeerState();
                _peers.Add(memberId, peer);
            }
            if (!peer.Compatible && now - peer.LastHelloAt >= 1000)
            {
                peer.LastHelloAt = now;
                TrySend(memberId, GiftProtocol.EncodeControl(GiftPacketKind.Hello, _sessionId));
            }
        }

        foreach (var peerId in _peers.Keys.Where(peerId => !currentMembers.Contains(peerId)).ToArray())
        {
            RemovePeer(peerId);
        }
    }

    private void OnSessionRequest(SteamNetworkingMessagesSessionRequest_t request)
    {
        // Steam invokes this callback through its existing callback pump. It only touches
        // transport state; all scene/UI work is deferred to ReceivePackets in _Process.
        var peerId = request.m_identityRemote.GetSteamID64();
        if (_lobby is not { } lobby || peerId == 0 || !IsCurrentRunMember(peerId) ||
            SteamMatchmaking.GetLobbyMemberData(lobby, new CSteamID(peerId), MemberDataKey) != GiftProtocol.Version.ToString())
        {
            return;
        }
        SteamNetworkingMessages.AcceptSessionWithUser(ref request.m_identityRemote);
    }

    private void ReceivePackets()
    {
        var handles = new nint[MaxReceivePerFrame];
        var count = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, handles, handles.Length);
        if (count < 0) return;
        for (var index = 0; index < count; index++)
        {
            var handle = handles[index];
            if (handle == 0) continue;
            try
            {
                var nativeMessage = SteamNetworkingMessage_t.FromIntPtr(handle);
                if (nativeMessage.m_cbSize <= 0 || nativeMessage.m_cbSize > GiftProtocol.MaxPacketLength || nativeMessage.m_pData == 0)
                    continue;
                var packet = new byte[nativeMessage.m_cbSize];
                Marshal.Copy(nativeMessage.m_pData, packet, 0, packet.Length);
                HandlePacket(nativeMessage.m_identityPeer.GetSteamID64(), packet);
            }
            catch (Exception exception)
            {
                MainFile.Logger.Warn($"Rejected an invalid independent gift packet: {exception.Message}");
            }
            finally
            {
                SteamNetworkingMessage_t.Release(handle);
            }
        }
    }

    private void HandlePacket(ulong senderId, byte[] packet)
    {
        if (_lobby is not { } lobby || senderId == 0 || senderId == _localNetId ||
            !IsCurrentRunMember(senderId) ||
            SteamMatchmaking.GetLobbyMemberData(lobby, new CSteamID(senderId), MemberDataKey) != GiftProtocol.Version.ToString() ||
            !GiftProtocol.TryReadHeader(packet, out var kind, out var remoteSession, out var sequence))
        {
            return;
        }

        var peerForLimit = GetPeer(senderId);
        var nowSeconds = Time.GetTicksMsec() / 1000d;
        if (nowSeconds - peerForLimit.PacketWindowStarted >= 1)
        {
            peerForLimit.PacketWindowStarted = nowSeconds;
            peerForLimit.PacketsInWindow = 0;
        }
        if (++peerForLimit.PacketsInWindow > 40) return;

        if (kind == GiftPacketKind.Hello)
        {
            if (packet.Length != GiftProtocol.HeaderLength || sequence != 0) return;
            var peer = GetPeer(senderId);
            if (!peer.HasSession || peer.Session != remoteSession)
            {
                peer.Session = remoteSession;
                peer.HasSession = true;
                peer.Compatible = false;
                peer.SequenceGate.SetSession(remoteSession);
                peer.EventsInWindow = 0;
            }
            TrySend(senderId, GiftProtocol.EncodeControl(GiftPacketKind.HelloAck, _sessionId, remoteSession));
            return;
        }

        if (kind == GiftPacketKind.HelloAck)
        {
            if (packet.Length != GiftProtocol.HelloAckPacketLength || sequence != 0 ||
                new Guid(packet.AsSpan(GiftProtocol.HeaderLength, 16)) != _sessionId) return;
            var peer = GetPeer(senderId);
            if (peer.HasSession && peer.Session == remoteSession) peer.Compatible = true;
            return;
        }

        if (kind != GiftPacketKind.Gift) return;
        var sender = GetPeer(senderId);
        if (!sender.Compatible || !sender.HasSession || sender.Session != remoteSession)
            return;

        var now = Time.GetTicksMsec() / 1000d;
        if (now - sender.WindowStarted >= 1)
        {
            sender.WindowStarted = now;
            sender.EventsInWindow = 0;
        }
        if (++sender.EventsInWindow > MaxEventsPerSecond) return;

        if (!GiftProtocol.TryDecodeGift(packet, out var gift) ||
            (gift.TargetKind == GiftTargetKind.Player && !IsCurrentRunMember(gift.TargetPlayerId)))
        {
            return;
        }
        if (!sender.SequenceGate.TryAccept(remoteSession, sequence)) return;
        _onGift?.Invoke(gift, senderId);
    }

    private bool TrySend(ulong peerId, byte[] packet)
    {
        try
        {
            var identity = default(SteamNetworkingIdentity);
            identity.SetSteamID64(peerId);
            var handle = GCHandle.Alloc(packet, GCHandleType.Pinned);
            try
            {
                return SteamNetworkingMessages.SendMessageToUser(ref identity, handle.AddrOfPinnedObject(),
                    (uint)packet.Length, ReliableSendFlag, Channel) == EResult.k_EResultOK;
            }
            finally { handle.Free(); }
        }
        catch (Exception exception)
        {
            MainFile.Logger.Debug($"Could not send independent gift packet to {peerId}: {exception.Message}");
            return false;
        }
    }

    private bool IsCurrentRunMember(ulong peerId) =>
        RunManager.Instance.RunLobby?.PlayerIds.Contains(peerId) == true;

    private PeerState GetPeer(ulong peerId)
    {
        if (!_peers.TryGetValue(peerId, out var peer)) _peers.Add(peerId, peer = new PeerState());
        return peer;
    }

    private void RemovePeer(ulong peerId)
    {
        _peers.Remove(peerId);
        try
        {
            var identity = default(SteamNetworkingIdentity);
            identity.SetSteamID64(peerId);
            SteamNetworkingMessages.CloseChannelWithUser(ref identity, Channel);
        }
        catch { }
    }

    private void Reset()
    {
        if (_lobby is { } lobby && _advertised)
        {
            try { SteamMatchmaking.SetLobbyMemberData(lobby, MemberDataKey, string.Empty); } catch { }
        }
        foreach (var peerId in _peers.Keys.ToArray()) RemovePeer(peerId);
        _peers.Clear();
        _sessionRequestCallback?.Dispose();
        _sessionRequestCallback = null;
        _advertised = false;
        _lobby = null;
        _sessionId = Guid.Empty;
        _localNetId = 0;
        _lastDiscoveryAt = 0;
    }

    public void Dispose()
    {
        if (_disposed) return;
        Reset();
        _sessionRequestCallback?.Dispose();
        _sessionRequestCallback = null;
        _onGift = null;
        _disposed = true;
    }
}
