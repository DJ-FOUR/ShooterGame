using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using Unity.Netcode;

public class LanDiscoveryServer : MonoBehaviour
{
    // UDP 搜房端口
    private const int DiscoveryPort = 47777;

    // 客户端搜房请求标识
    private const string DiscoveryMessage = "TOYROOM_DISCOVER";

    // UDP 通信对象，监听本机47777端口
    private UdpClient udpServer;
    public bool IsAdvertising => udpServer != null;

    // 当前房间信息
    private RoomInfo roomInfo;

    /// <summary>
    /// 开启UDP监听
    /// </summary>
    public void StartDiscovery(RoomInfo info)
    {
        // 防止重复开启
        if (udpServer != null || info == null)
            return;

        try
        {
            roomInfo = info;

            // 监听本机所有IPv4网卡的47777端口
            udpServer = new UdpClient(DiscoveryPort);

            Debug.Log("[LAN] UDP搜房服务已启动");
        }
        catch (SocketException e)
        {
            roomInfo = null;
            Debug.LogWarning("[LAN] UDP启动失败，可使用 IP 直连：" + e.Message);
        }
    }

    private void Update()
    {
        if (udpServer == null)
            return;

        try
        {
            // 限制每帧处理数量，避免影响游戏帧率
            int remaining = 10;

            while (udpServer.Available > 0 && remaining-- > 0)
            {
                // 存储发送请求的客户端地址和端口
                IPEndPoint remoteEndPoint =
                    new IPEndPoint(IPAddress.Any, 0);

                // 接收客户端发送的数据
                byte[] data = udpServer.Receive(ref remoteEndPoint);

                // 字节数组转换成字符串
                string message = Encoding.UTF8.GetString(data);

                // 只处理本游戏的搜房请求
                if (message == DiscoveryMessage)
                {
                    SendRoomInfo(remoteEndPoint);
                }
            }
        }
        catch (SocketException e)
        {
            Debug.LogWarning("[LAN] UDP接收失败：" + e.Message);
        }
    }

    /// <summary>
    /// 回复房间信息给指定客户端
    /// </summary>
    private void SendRoomInfo(IPEndPoint target)
    {
        NetworkManager network = NetworkManager.Singleton;

        // 只有房主可以回复房间信息
        if (network == null || !network.IsHost || network.ShutdownInProgress)
            return;

        roomInfo.hostName = WardrobeProfile.DisplayId;
        roomInfo.roomName = roomInfo.hostName + "的房间";
        // 获取实时人数
        roomInfo.currentPlayers = network.ConnectedClients.Count;

        // 判断房间是否可以加入
        roomInfo.canJoin = !roomInfo.isPlaying &&
            (roomInfo.maxPlayers <= 0 ||
             roomInfo.currentPlayers < roomInfo.maxPlayers);

        // 房间信息转换成JSON
        string json = JsonUtility.ToJson(roomInfo);

        // JSON转换成字节数组
        byte[] data = Encoding.UTF8.GetBytes(json);

        // 回复给发送请求的客户端
        udpServer.Send(data, data.Length, target);

        Debug.Log("[LAN] 已回复房间信息给：" + target);
    }

    /// <summary>
    /// 停止UDP监听
    /// </summary>
    public void StopDiscovery()
    {
        if (udpServer == null)
            return;

        udpServer.Close();
        udpServer = null;
        roomInfo = null;

        Debug.Log("[LAN] UDP搜房服务已关闭");
    }

    private void OnDisable()
    {
        StopDiscovery();
    }
}
