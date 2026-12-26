using System;
using System.Collections;
using Unity.Netcode;
using Unity.Sync.Relay;
using Unity.Sync.Relay.Lobby;
using Unity.Sync.Relay.Transport.Netcode;
using UnityEngine;

/// <summary>与 NetworkManager 同生命周期。仅房主保留可用于关房的 RoomUuid。</summary>
[DisallowMultipleComponent]
public sealed class UosRoomService : MonoBehaviour
{
    public const int Capacity = 4;
    private const string Profile = "01a2b17e-3cf1-7ebd-be09-588a0ef21920";
    private const string RoomNamespace = "ToyRoom-v1";
    private readonly string playerId = Guid.NewGuid().ToString("N");
    private NetworkManager network;
    private RelayTransportNetcode transport;
    private string ownedRoom;
    private int attempt;
    private float deadline;
    private bool relayConnected;
    private bool started;
    private string failure;
    public bool Connecting { get; private set; }
    public bool Joined { get; private set; }
    public string RoomCode { get; private set; }
    public string Progress { get; private set; }

    // SDK 将房间码直接拼到 URL 路径中。保留大小写和前导零。
    public static bool ValidCode(string code)
    {
        if (string.IsNullOrEmpty(code) || code.Length > 64) return false;
        foreach (char c in code)
            if (!(c >= '0' && c <= '9' || c >= 'A' && c <= 'Z' ||
                  c >= 'a' && c <= 'z' || c == '-' || c == '_')) return false;
        return true;
    }

    public void Connect(NetworkManager manager, RelayTransportNetcode relay,
        bool host, string code)
    {
        if (Connecting || Joined || GameRoot.IsLeaving) return;
        network = manager;
        transport = relay;
        Connecting = true;
        int ticket = ++attempt;
        string name = WardrobeProfile.DisplayId;
        transport.SetPlayerData(playerId, string.IsNullOrWhiteSpace(name) ? "小玩家" : name);
        var callbacks = new RelayCallbacks();
        callbacks.RegisterConnectToRelayServer((result, room) =>
        {
            if (ticket != attempt) return;
            relayConnected = result == 0 && room != null;
            if (!relayConnected) failure = $"中继连接失败（{result}）";
        });
        callbacks.RegisterHeartbeatTimout(() => { if (ticket == attempt) failure = "中继心跳超时"; });
        callbacks.RegisterHostDisconnected(_ => { if (ticket == attempt) failure = "中继连接已断开"; });
        transport.SetCallbacks(callbacks);
        Progress = host ? "正在创建广域网房间" : "正在查找房间";
        deadline = Time.realtimeSinceStartup + (host ? 45f : 12f);
        StartCoroutine(host ? Create(ticket) : Join(ticket, code));
    }

    private IEnumerator Create(int ticket)
    {
        CreateRoomResponse result = null;
        yield return LobbyService.AsyncCreateRoom(new CreateRoomRequest
        {
            RoomProfileUUID = Profile, Namespace = RoomNamespace, Name = "ToyRoom",
            OwnerId = playerId, Visibility = LobbyRoomVisibility.Public, MaxPlayers = Capacity
        }, response => result = response);

        // 已取消的请求仍可能创建成功。只回收这个请求自己的房间。
        if (ticket != attempt)
        {
            if (result != null && result.Code == 0 && !string.IsNullOrEmpty(result.RoomUuid))
                yield return Close(result.RoomUuid);
            yield break;
        }
        if (result == null || result.Code != 0 || string.IsNullOrEmpty(result.RoomUuid))
        {
            failure = $"创建房间失败（{result?.Code}）";
            yield break;
        }
        ownedRoom = result.RoomUuid;
        if (result.Status != LobbyRoomStatus.ServerAllocated || result.ServerInfo == null)
        {
            failure = "中继服务器尚未分配";
            yield break;
        }
        transport.SetRoomData(result);
        if (!StartNetwork(true)) yield break;
        while (ticket == attempt && !relayConnected && failure == null) yield return null;
        if (ticket != attempt || failure != null) yield break;

        // SDK 1.2.9 延迟分配时可能未返回 RoomCode。通过 UUID 回查确认已可加入。
        Progress = "正在确认房间状态";
        deadline = Time.realtimeSinceStartup + 15f;
        for (int i = 0; i < 5; i++)
        {
            QueryRoomResponse room = null;
            yield return LobbyService.AsyncQueryRoom(ownedRoom, response => room = response);
            if (ticket != attempt) yield break;
            if (room != null && room.Code == 0 && room.Status == LobbyRoomStatus.Ready)
            {
                string code = string.IsNullOrEmpty(room.RoomCode) ? result.RoomCode : room.RoomCode;
                if (ValidCode(code)) RoomCode = code;
                else failure = "未获取到房间码";
                yield break;
            }
            yield return new WaitForSecondsRealtime(0.6f);
        }
        failure = "房间尚未就绪，请重试";
    }

    private IEnumerator Join(int ticket, string code)
    {
        QueryRoomResponse room = null;
        yield return LobbyService.AsyncQueryRoomByRoomCode(code, response => room = response);
        if (ticket != attempt) yield break;
        if (room == null || room.Code != 0)
            failure = "查找失败，请检查房间码或网络";
        else if (room.Namespace != RoomNamespace || room.Visibility != LobbyRoomVisibility.Public)
            failure = "房间或版本不匹配";
        else if (room.Status != LobbyRoomStatus.Ready || room.ServerInfo == null)
            failure = "房间未开放或已开局";
        else if (room.PlayerCount >= Capacity || (room.MaxPlayers > 0 && room.PlayerCount >= room.MaxPlayers))
            failure = "房间已满";
        else
        {
            transport.SetRoomData(room);
            RoomCode = code;
            StartNetwork(false);
        }
    }

    private bool StartNetwork(bool host)
    {
        if (GameRoot.IsLeaving || network.IsListening || network.ShutdownInProgress ||
            network.NetworkConfig.NetworkTransport != transport)
        {
            failure = "网络状态已改变";
            return false;
        }
        Progress = "正在连接中继服务器";
        deadline = Time.realtimeSinceStartup + 20f;
        started = host ? network.StartHost() : network.StartClient();
        if (!started) failure = "网络启动失败";
        return started;
    }

    private void Update()
    {
        if ((!Connecting && !Joined) || GameRoot.IsLeaving) return;
        if (failure == null && started && (!network.IsListening || network.ShutdownInProgress))
            failure = "房间连接已断开";
        if (failure == null && Connecting && Time.realtimeSinceStartup >= deadline)
            failure = "连接超时，请重试";
        if (failure != null)
        {
            var lobby = FindObjectOfType<LobbyManager>();
            if (lobby) lobby.RelayFailed(failure);
            else if (!GameOverWatcher.HasResult) GameRoot.BackToMenu(this);
            else BeginLeave();
            return;
        }
        if (!Connecting || !relayConnected || !network.IsConnectedClient || string.IsNullOrEmpty(RoomCode)) return;
        Connecting = false;
        Joined = true;
    }

    public void BeginLeave()
    {
        ++attempt;
        Connecting = Joined = started = relayConnected = false;
        failure = RoomCode = Progress = null;
        if (transport) transport.SetCallbacks(new RelayCallbacks());
    }

    public IEnumerator CloseOwnedRoom()
    {
        string id = ownedRoom;
        ownedRoom = null;
        if (!string.IsNullOrEmpty(id)) yield return Close(id);
    }

    private static IEnumerator Close(string id)
    {
        yield return LobbyService.AsyncCloseRoom(id, result =>
        {
            if (result == null || result.Code != 0)
                Debug.LogWarning($"[Relay] 关房失败，等待空房回收（{result?.Code}）");
        });
    }
}
