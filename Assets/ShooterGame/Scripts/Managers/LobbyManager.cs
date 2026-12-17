using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.Netcode.Transports.UTP;
using System.Net;
using System.Collections;

public class LobbyManager : MonoBehaviour
{
    public Button createRoomButton;
    public Button joinRoomButton;
    public Button leaveRoomButton;
    public InputField addressInput;

    private bool isLeaving;
    private void Start()
    {
        // 场景里必须有 NetworkManager，否则后面的订阅没有意义
        if (NetworkManager.Singleton == null)
        {
            Debug.LogError("[Lobby] 场景中没有 NetworkManager");
            return;
        }
       
        //本机作为服务器开始监听时触发事件
        NetworkManager.Singleton.OnServerStarted += HandleServerStarted;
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
        NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
        NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
    }
    // 服务器开始监听
    private void HandleServerStarted()
    {
        Debug.Log("[Lobby] 服务器已启动");
    }

    // 有客户端连接成功
    private void HandleClientConnected(ulong clientId)
    {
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
    /// 创建房间
    /// </summary>
    public void OnCreateRoomClick()
    {
        // 取得当前场景里的 NetworkManager
        NetworkManager networkManager = NetworkManager.Singleton;

        // 为空说明场景没有 NetworkManager；
        // IsListening 为 true 说明已经在当 Host 或正在连接，不要重复启动
        if (networkManager == null || networkManager.IsListening)
            return;

        // UnityTransport 和 NetworkManager 在同一个物体上
        UnityTransport transport = networkManager.GetComponent<UnityTransport>();
        if (transport == null)
        {
            Debug.LogError("[Lobby] NetworkManager 上没有 UnityTransport");
            return;
        }

        // 第一个参数：房主自己的本地客户端回连本机的地址
        // 第二个参数：端口，和项目里一直使用的 7777 对应
        // 第三个参数：服务器实际监听的地址。
        // 写 0.0.0.0 表示监听本机所有网卡，局域网其他电脑才能连进来
        transport.SetConnectionData("127.0.0.1", 7777, "0.0.0.0");

        DontDestroyOnLoad(networkManager.gameObject);

        // StartHost() 会把本机同时启动为“服务器 + 本地客户端”
        // 返回 false 说明启动失败，比如 7777 端口已经被占用
        if (!networkManager.StartHost())
        {
            Debug.LogError("[Lobby] 创建房间失败：StartHost 返回 false");
        }
    }
    /// <summary>
    /// 加入房间
    /// </summary>
    public void OnJoinRoomClick()
    {
        // 取得当前 NetworkManager
        NetworkManager networkManager = NetworkManager.Singleton;

        // 为空，或已经在监听/连接中，就不重复启动客户端
        if (networkManager == null || networkManager.IsListening)
            return;

        // Inspector 里没有绑定输入框，访问 text 会报空引用
        if (addressInput == null)
        {
            Debug.LogError("[Lobby] Inspector 里没有绑定 AddressInput");
            return;
        }

        // 读取输入并去掉首尾空格，比如 " 127.0.0.1 "
        string ipText = addressInput.text.Trim();

        // IPAddress.TryParse 返回 true 说明格式合法
        // 返回 false 就直接退出，不调用 StartClient
        if (!IPAddress.TryParse(ipText, out IPAddress ipAddress))
        {
            Debug.LogWarning("[Lobby] IP 格式不正确：" + ipText);
            return;
        }

        // 取得设置地址用的 UnityTransport
        UnityTransport transport = networkManager.GetComponent<UnityTransport>();
        if (transport == null)
        {
            Debug.LogError("[Lobby] NetworkManager 上没有 UnityTransport");
            return;
        }

        // 客户端只需要设置“要连哪个房主、哪个端口”
        // 7777 必须和房主监听时使用的端口一致
        transport.SetConnectionData(ipAddress.ToString(), 7777);

        // 调试用：连接失败时约 5 秒结束尝试，而不是默认的约 60 秒
        transport.MaxConnectAttempts = 5;

        DontDestroyOnLoad(networkManager.gameObject);

        // StartClient() 返回 true 只表示“开始尝试连接”
        // 真正连接成功要等 HandleClientConnected 被调用
        if (!networkManager.StartClient())
        {
            Debug.LogError("[Lobby] 加入房间失败：StartClient 返回 false");
        }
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
        if (networkManager == null || !networkManager.IsHost)
            return;
        // LoadSceneMode.Single 表示卸载当前 LobbyScene，加载 MainScene。
        // 房主调用后，NGO 会通知所有已经连接的客户端一起加载。
        networkManager.SceneManager.LoadScene("MainScene", LoadSceneMode.Single);
    }
    /// <summary>
    /// 退出房间并返回主菜单
    /// </summary>
    public void OnLeaveRoomClick()
    {
        // 已经在执行离开流程时，忽略再次点击
        if (isLeaving) return;

        StartCoroutine(LeaveLobbyRoutine());
    }
    /// <summary>
    /// 返回主菜单
    /// </summary>
    public void OnBackToMenu()
    {
        // 阶段一先让“返回主菜单”复用同一个离开流程
        OnLeaveRoomClick();
    }
    /// <summary>
    /// 退出房间的协程
    /// </summary>
    /// <returns></returns>
    private IEnumerator LeaveLobbyRoutine()
    {
        isLeaving = true;

        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager != null)
        {
            // 如果正在监听或正在连接，先关闭网络
            if (networkManager.IsListening)
                networkManager.Shutdown();

            // Shutdown 不是瞬间完成的线程，它需要触发断线回调并清理连接。
            // 等两帧，让 NGO 把 Shutdown 相关的回调处理完。
            yield return null;
            yield return null;

            if (networkManager != null)
            {
                // 常驻的 NetworkManager 必须手动销毁，否则下次进入 LobbyScene
                // 会出现场景里一个、DontDestroyOnLoad 里一个，共两个 NetworkManager。
                Destroy(networkManager.gameObject);

                // 等一帧，确保 Destroy 真正执行
                yield return null;
            }
        }
        // 网络清理完后再切回主菜单
        SceneManager.LoadScene("StartScene");
    }
}
