using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LanDiscoveryClient))]
public class LanRoomManager : MonoBehaviour
{
    // 超过7秒没有收到回复，认为房间失效
    private const float RoomTimeout = 7f;

    // 每隔1秒检查过期房间
    private const float CheckInterval = 1f;

    // UDP搜房客户端
    private LanDiscoveryClient discoveryClient;

    // 保存所有发现的房间
    private readonly Dictionary<string, RoomInfo> rooms =
        new Dictionary<string, RoomInfo>();

    // 临时保存需要删除的房间
    private readonly List<string> expiredKeys =
        new List<string>();

    // 下次检查时间
    private float nextCheckTime;

    // 对外提供只读房间列表
    public IReadOnlyDictionary<string, RoomInfo> Rooms => rooms;

    // 房间列表发生变化时通知UI
    public event Action OnRoomListChanged;

    private void Awake()
    {
        discoveryClient = GetComponent<LanDiscoveryClient>();
    }

    private void OnEnable()
    {
        // 订阅发现房间事件
        discoveryClient.OnRoomFound += HandleRoomFound;
    }

    private void OnDisable()
    {
        // 取消订阅
        discoveryClient.OnRoomFound -= HandleRoomFound;

        StopSearch();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextCheckTime)
            return;

        nextCheckTime = Time.unscaledTime + CheckInterval;

        RemoveExpiredRooms();
    }

    /// <summary>
    /// 开始搜索局域网房间
    /// </summary>
    public void StartSearch()
    {
        discoveryClient.StartDiscovery();
    }

    /// <summary>
    /// 停止搜索并清空房间列表
    /// </summary>
    public void StopSearch()
    {
        discoveryClient.StopDiscovery();

        if (rooms.Count == 0)
            return;

        rooms.Clear();

        OnRoomListChanged?.Invoke();
    }

    /// <summary>
    /// 收到房间信息
    /// </summary>
    private void HandleRoomFound(RoomInfo room)
    {
        // 使用IP和端口作为房间唯一标识
        string key = $"{room.hostIP}:{room.gamePort}";

        // 判断房间是否已经存在
        if (rooms.TryGetValue(key, out RoomInfo oldRoom))
        {
            // 判断房间显示信息是否发生变化
            bool changed =
                oldRoom.roomName != room.roomName ||
                oldRoom.hostName != room.hostName ||
                oldRoom.currentPlayers != room.currentPlayers ||
                oldRoom.maxPlayers != room.maxPlayers ||
                oldRoom.isPlaying != room.isPlaying ||
                oldRoom.canJoin != room.canJoin;

            // 更新房间信息，包括最后收到消息的时间
            rooms[key] = room;

            // 信息发生变化时才刷新UI
            if (changed)
            {
                Debug.Log("[LAN] 更新房间：" + room.roomName);

                OnRoomListChanged?.Invoke();
            }
        }
        else
        {
            // 新发现的房间
            rooms.Add(key, room);

            Debug.Log("[LAN] 新增房间：" + room.roomName);

            OnRoomListChanged?.Invoke();
        }
    }

    /// <summary>
    /// 移除长时间没有回复的房间
    /// </summary>
    private void RemoveExpiredRooms()
    {
        expiredKeys.Clear();

        foreach (var pair in rooms)
        {
            RoomInfo room = pair.Value;

            if (Time.unscaledTime - room.lastSeenTime > RoomTimeout)
            {
                expiredKeys.Add(pair.Key);
            }
        }

        // 没有过期房间
        if (expiredKeys.Count == 0)
            return;

        // 统一删除过期房间
        foreach (string key in expiredKeys)
        {
            Debug.Log("[LAN] 移除失效房间：" + key);

            rooms.Remove(key);
        }

        // 通知UI刷新
        OnRoomListChanged?.Invoke();
    }
}