using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

public class LanDiscoveryClient : MonoBehaviour
{
    // 必须和房主监听端口一致
    private const int DiscoveryPort = 47777;

    // 必须和房主识别的消息一致
    private const string DiscoveryMessage = "TOYROOM_DISCOVER";

    // 搜房间隔
    private const float SearchInterval = 2f;

    // UDP客户端
    private UdpClient udpClient;

    // 下次搜房时间
    private float nextSearchTime;

    public bool IsSearching => udpClient != null;

    public void RefreshNow()
    {
        if (!IsSearching) StartDiscovery();
        nextSearchTime = 0f;
    }

    // 发现房间时触发事件
    public event Action<RoomInfo> OnRoomFound;

    /// <summary>
    /// 开始搜房
    /// </summary>
    public void StartDiscovery()
    {
        if (udpClient != null)
            return;

        try
        {
            // 传入0，由操作系统分配可用端口
            udpClient = new UdpClient(0);

            // 允许发送广播
            udpClient.EnableBroadcast = true;

            // 下一帧立即搜房
            nextSearchTime = 0f;

            Debug.Log("[LAN] 客户端开始搜房");
        }
        catch (SocketException e)
        {
            StopDiscovery();
            Debug.LogError("[LAN] 搜房启动失败：" + e.Message);
        }
    }

    private void Update()
    {
        if (udpClient == null)
            return;

        // 每隔2秒发送一次广播
        if (Time.unscaledTime >= nextSearchTime)
        {
            SendBroadcast();

            nextSearchTime = Time.unscaledTime + SearchInterval;
        }

        // 每帧检查是否收到房主回复
        ReceiveRoomInfo();
    }

    /// <summary>
    /// 向局域网发送搜房广播
    /// </summary>
    private void SendBroadcast()
    {
        try
        {
            byte[] data = Encoding.UTF8.GetBytes(DiscoveryMessage);

            IPEndPoint target = new IPEndPoint(
                IPAddress.Broadcast,
                DiscoveryPort
            );

            udpClient.Send(data, data.Length, target);

            Debug.Log("[LAN] 已发送搜房广播");
        }
        catch (SocketException e)
        {
            Debug.LogWarning("[LAN] 广播发送失败：" + e.Message);
        }
    }

    /// <summary>
    /// 接收房主回复的房间信息
    /// </summary>
    private void ReceiveRoomInfo()
    {
        try
        {
            // 限制每帧处理数量
            int remaining = 10;

            while (udpClient != null &&
                   udpClient.Available > 0 &&
                   remaining-- > 0)
            {
                IPEndPoint remoteEndPoint =
                    new IPEndPoint(IPAddress.Any, 0);

                byte[] data = udpClient.Receive(ref remoteEndPoint);

                // 忽略过大的消息
                if (data.Length > 4096)
                    continue;

                string json = Encoding.UTF8.GetString(data);

                RoomInfo room;

                try
                {
                    room = JsonUtility.FromJson<RoomInfo>(json);
                }
                catch (ArgumentException)
                {
                    continue;
                }

                // 检查游戏标识和协议版本
                if (room == null ||
                    room.gameId != "ToyRoom" ||
                    room.protocolVersion != 1 ||
                    room.gamePort < 1 ||
                    room.gamePort > 65535)
                    continue;

                // 从发送方获取真实IP
                room.hostIP = remoteEndPoint.Address.ToString();

                // 记录最后收到消息的时间
                room.lastSeenTime = Time.unscaledTime;

                Debug.Log(
                    $"[LAN] 发现房间：{room.roomName}，" +
                    $"IP：{room.hostIP}，" +
                    $"人数：{room.currentPlayers}/{room.maxPlayers}"
                );

                // 通知其他模块发现房间
                OnRoomFound?.Invoke(room);
            }
        }
        catch (SocketException e)
        {
            Debug.LogWarning("[LAN] 接收失败：" + e.Message);
        }
    }

    /// <summary>
    /// 停止搜房
    /// </summary>
    public void StopDiscovery()
    {
        if (udpClient == null)
            return;

        udpClient.Close();
        udpClient = null;

        Debug.Log("[LAN] 客户端停止搜房");
    }

    private void OnDisable()
    {
        StopDiscovery();
    }
}
