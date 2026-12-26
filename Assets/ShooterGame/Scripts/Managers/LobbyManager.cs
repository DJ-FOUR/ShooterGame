using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.Netcode.Transports.UTP;
using System.Net;
using Unity.Sync.Relay.Transport.Netcode;

public class LobbyManager : MonoBehaviour
{
    private const ushort GamePort = 7777;
    private LanDiscoveryServer discovery;
    public bool IsAdvertising => discovery && discovery.IsAdvertising;

    public Button createRoomButton;
    public Button joinRoomButton;
    public Button leaveRoomButton;
    public InputField addressInput;
    public bool UseRelay { get; private set; }
    public UosRoomService Relay { get; private set; }
    public string RelayError { get; private set; }

    private bool CanConnect(NetworkManager network) =>
        !GameRoot.IsLeaving && network != null && !network.IsListening &&
        !network.ShutdownInProgress && !(Relay && Relay.Connecting);

    public void SetMode(bool useRelay)
    {
        if (!CanConnect(NetworkManager.Singleton)) return;
        UseRelay = useRelay;
        RelayError = null;
    }

    // 只负责大厅的初始位置。每批九个位置随机抽取，用完后换到下一排区域。
    private sealed class LobbySpawns
    {
        private readonly System.Collections.Generic.List<Vector3> free = new System.Collections.Generic.List<Vector3>();
        private int batch;
        public bool Loading;
        public bool IsRelay;

        public void Approve(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            if (GameOverWatcher.HasResult || MatchLoading.IsLoading ||
                (Loading && (IsRelay || SceneManager.GetActiveScene().name == "LobbyScene")))
            {
                response.Approved = false;
                response.Reason = GameOverWatcher.HasResult ? "本局已结束" : "地图加载中，请稍后重试";
                response.Pending = false;
                return;
            }
            if (IsRelay && NetworkManager.Singleton.ConnectedClients.Count >= UosRoomService.Capacity)
            {
                response.Approved = false;
                response.Reason = "房间已满";
                response.Pending = false;
                return;
            }
            if (free.Count == 0)
            {
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                        free.Add(new Vector3(x * 2.5f + batch * 7.5f, -5f, z * 2.5f));
                batch++;
            }
            int index = Random.Range(0, free.Count);
            response.Position = free[index];
            free.RemoveAt(index);
            response.Approved = true;
            response.CreatePlayerObject = true;
            response.Pending = false;
        }
    }

    private LobbySpawns spawns = new LobbySpawns();
    public bool IsStarting => spawns.Loading;

    private void Start()
    {
        // 场景里必须有 NetworkManager，否则后面的订阅没有意义
        if (NetworkManager.Singleton == null)
        {
            Debug.LogError("[Lobby] 场景中没有 NetworkManager");
            return;
        }
       
        discovery = GetComponent<LanDiscoveryServer>();
        //本机作为服务器开始监听时触发事件
        NetworkManager.Singleton.OnServerStarted += HandleServerStarted;
        NetworkManager.Singleton.OnServerStopped += HandleServerStopped;
        //客户端连接成功时触发事件
        NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
        //有客户端断开时触发事件
        NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
    }
    // 退订
    private void OnDestroy()
    {
        // 本组件销毁时取消订阅，防止下次进入大厅时重复注册
        if (NetworkManager.Singleton == null) return;

        NetworkManager.Singleton.OnServerStarted -= HandleServerStarted;
        NetworkManager.Singleton.OnServerStopped -= HandleServerStopped;
        NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
        NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
    }
    // 服务器启动时调用
    private void HandleServerStarted()
    {
        Debug.Log("[Lobby] 服务器已启动");

        var network = NetworkManager.Singleton;

        if (!discovery || network == null || !network.IsHost)
            return;

        // 只有局域网房主才启动 UDP 搜房服务
        if (!(network.NetworkConfig.NetworkTransport is UnityTransport))
            return;

        discovery.StartDiscovery(new RoomInfo
        {
            gamePort = GamePort,
            maxPlayers = 0
        });
    }

    private void HandleServerStopped(bool wasHost)
    {
        if (discovery) discovery.StopDiscovery();
    }

    // 有客户端连接成功
    private void HandleClientConnected(ulong clientId)
    {
        // 只监听成功进房的本地客户端。监听随 NetworkManager 跨场景保留。
        var network = NetworkManager.Singleton;
        if (!network.IsServer && clientId == network.LocalClientId)
        {
            network.OnClientStopped -= GameRoot.OnClientStopped;
            network.OnClientStopped += GameRoot.OnClientStopped;
        }

        // 房主启动 Host 时，id=0 是房主自己的本地客户端
        Debug.Log("[Lobby] 客户端已连接，id=" + clientId);
    }

    // 有客户端断开
    private void HandleClientDisconnected(ulong clientId)
    {
        // 原来这里错写成“A new client connected”，已经改成“断开”
        Debug.Log("[Lobby] 客户端已断开，id=" + clientId);
    }

    /// <summary>
    /// 准备广域网 Relay 传输组件
    /// </summary>
    private RelayTransportNetcode PrepareRelay()
    {
        var network = NetworkManager.Singleton;

        // 网络尚未关闭或正在退出时，不允许切换
        if (!CanConnect(network)) return null;

        // 尝试获取已有的 Relay 组件
        var relay = network.GetComponent<RelayTransportNetcode>();

        // 第一次使用广域网时才创建
        if (relay == null)
        {
            relay = network.gameObject.AddComponent<RelayTransportNetcode>();
        }

        // 将 NGO 的传输组件切换到 Relay
        network.NetworkConfig.NetworkTransport = relay;

        return relay;
    }

    private void ConfigureHost(NetworkManager network, bool relay)
    {
        network.NetworkConfig.ConnectionApproval = true;
        spawns = new LobbySpawns { IsRelay = relay };
        network.ConnectionApprovalCallback = spawns.Approve;
    }

    private void ConnectRelay(NetworkManager network, bool host, string code)
    {
        var transport = PrepareRelay();
        if (!transport) return;
        RelayError = null;
        if (discovery) discovery.StopDiscovery();
        if (host) ConfigureHost(network, true);
        else network.NetworkConfig.ConnectionApproval = true;
        if (!network.TryGetComponent(out UosRoomService service))
            service = network.gameObject.AddComponent<UosRoomService>();
        Relay = service;
        service.Connect(network, transport, host, code);
    }

    public void RelayFailed(string message)
    {
        RelayError = message;
        GameRoot.LeaveRoom(this);
    }

    /// <summary>
    /// 创建局域网房间
    /// </summary>
    public void OnCreateRoomClick()
    {
        // 取得当前场景里的 NetworkManager
        NetworkManager networkManager = NetworkManager.Singleton;

        // 为空说明场景没有 NetworkManager；
        // IsListening 为 true 说明已经在当 Host 或正在连接，不要重复启动
        if (!CanConnect(networkManager)) return;
        if (UseRelay)
        {
            ConnectRelay(networkManager, true, null);
            return;
        }

        // UnityTransport 和 NetworkManager 在同一个物体上
        UnityTransport transport = networkManager.GetComponent<UnityTransport>();
        if (transport == null)
        {
            Debug.LogError("[Lobby] NetworkManager 上没有 UnityTransport");
            return;
        }

        // 明确切换到局域网传输组件
        networkManager.NetworkConfig.NetworkTransport = transport;

        // 恢复原本的连接重试次数
        transport.MaxConnectAttempts = 60;

        // 第一个参数：房主自己的本地客户端回连本机的地址
        // 第二个参数：端口，和项目里一直使用的 7777 对应
        // 第三个参数：服务器实际监听的地址。
        // 写 0.0.0.0 表示监听本机所有网卡，局域网其他电脑才能连进来
        // 配置局域网监听地址和端口
        transport.SetConnectionData("127.0.0.1", GamePort, "0.0.0.0");

        // StartHost() 会把本机同时启动为“服务器 + 本地客户端”
        // 返回 false 说明启动失败，比如 7777 端口已经被占用
        ConfigureHost(networkManager, false);
        if (!networkManager.StartHost())
        {
            Debug.LogError("[Lobby] 创建房间失败：StartHost 返回 false");
        }
    }
    /// <summary>
    /// 加入局域网房间
    /// </summary>
    public void OnJoinRoomClick()
    {
        // 取得当前 NetworkManager
        NetworkManager networkManager = NetworkManager.Singleton;

        // 为空，或已经在监听/连接中，就不重复启动客户端
        if (!CanConnect(networkManager)) return;

        // Inspector 里没有绑定输入框，访问 text 会报空引用
        if (addressInput == null)
        {
            Debug.LogError("[Lobby] Inspector 里没有绑定 AddressInput");
            return;
        }

        // 读取输入并去掉首尾空格，比如 " 127.0.0.1 "
        string ipText = addressInput.text.Trim();
        if (UseRelay)
        {
            if (UosRoomService.ValidCode(ipText)) ConnectRelay(networkManager, false, ipText);
            return;
        }

        // IPAddress.TryParse 返回 true 说明格式合法
        // 返回 false 就直接退出，不调用 StartClient
        if (!TryParseAddress(ipText, out IPAddress ipAddress))
        {
            Debug.LogWarning("[Lobby] IP 格式不正确：" + ipText);
            return;
        }

        JoinEndpoint(ipAddress, GamePort);
    }

    // IPAddress.TryParse 也接受单个整数、简写和八进制 IPv4。手动输入只接受完整地址。
    public static bool TryParseAddress(string value, out IPAddress address)
    {
        if (!IPAddress.TryParse(value, out address)) return false;
        return address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 ||
               address.ToString() == value;
    }

    // UDP广播搜索到房间后，从房间列表加入
    public bool JoinLanRoom(RoomInfo room)
    {
        if (room == null || !room.canJoin || room.isPlaying ||
            room.gamePort < 1 || room.gamePort > ushort.MaxValue ||
            !IPAddress.TryParse(room.hostIP, out var ip)) return false;

        return JoinEndpoint(ip, (ushort)room.gamePort);
    }
    // 实际发起局域网连接
    private bool JoinEndpoint(IPAddress ipAddress, ushort port)
    {
        var networkManager = NetworkManager.Singleton;
        if (UseRelay || !CanConnect(networkManager)) return false;

        // 取得设置地址用的 UnityTransport
        UnityTransport transport = networkManager.GetComponent<UnityTransport>();
        if (transport == null)
        {
            Debug.LogError("[Lobby] NetworkManager 上没有 UnityTransport");
            return false;
        }

        // 明确切换到局域网传输组件
        networkManager.NetworkConfig.NetworkTransport = transport;
        // 客户端只需要设置“要连哪个房主、哪个端口”
        // 7777 必须和房主监听时使用的端口一致
        // 设置目标房主的 IP 和端口
        transport.SetConnectionData(ipAddress.ToString(), port);

        // 调试用：连接失败时约 5 秒结束尝试，而不是默认的约 60 秒
        transport.MaxConnectAttempts = 5;

        // StartClient() 返回 true 只表示“开始尝试连接”
        // 真正连接成功要等 HandleClientConnected 被调用
        networkManager.NetworkConfig.ConnectionApproval = true;
        if (!networkManager.StartClient())
        {
            Debug.LogError("[Lobby] 加入房间失败：StartClient 返回 false");
            return false;
        }
        return true;
    }
    /// <summary>
    /// 开始游戏，通过NGO让所有客户端一起加载进入游戏
    /// 客户端点击无效，避免客户端自己切换场景。
    /// </summary>
    public void OnStartGameClick()
    {
        NetworkManager networkManager = NetworkManager.Singleton;

        // 没有网络，或者当前不是房主，直接返回。
        // 客户端调用这个 public 方法也不会自己加载场景。
        if (GameRoot.IsLeaving || networkManager == null || !networkManager.IsHost)
            return;
        if (IsStarting || (UseRelay && (!Relay || !Relay.Joined))) return;
        var result = networkManager.SceneManager.LoadScene(MatchLoading.SceneName, LoadSceneMode.Single);
        spawns.Loading = result == SceneEventProgressStatus.Started;
        if (spawns.Loading && discovery) discovery.StopDiscovery();
        if (!spawns.Loading) Debug.LogError($"[Lobby] 无法进入加载场景：{result}");
    }
    /// <summary>
    /// 结束本次连接，返回大厅的创建和加入选项。
    /// </summary>
    public void OnLeaveRoomClick()
    {
        if (IsStarting) return;
        if (discovery) discovery.StopDiscovery();
        GameRoot.LeaveRoom(this);
    }
    // 回到主菜单
    public void OnBackToMenu()
    {
        if (discovery) discovery.StopDiscovery();
        GameRoot.BackToMenu(this);
    }
}
