using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 全局宿主：常驻场景，持有面板管理器。
/// 挂在 StartScene 的一个空物体上，Awake 里 DontDestroyOnLoad，
/// 这样切场景时面板系统不会丢。
/// </summary>
[DefaultExecutionOrder(-100)] // 先处理 Esc，再由玩家脚本读取本帧的面板状态。
public class GameRoot : MonoBehaviour
{
    // 通常由常驻的 GameRoot 执行。直接运行大厅时由 LobbyManager 托管退出协程。
    private static MonoBehaviour exitRunner;
    public static bool IsLeaving => exitRunner != null;

    public static GameRoot Instance { get; private set; }
    public static PanelManager Panels { get; private set; }

    /// <summary>当前是否有面板打开</summary>
    public static bool IsAnyPanelOpen =>
        Instance != null && Panels != null && !Panels.IsEmpty;

    /// <summary>是否有模态面板打开（玩家输入应被屏蔽）。数据面板这类覆盖层不算</summary>
    public static bool IsModalPanelOpen =>
        IsLeaving || MatchLoading.IsLoading ||
        (Instance != null ? Panels != null && Panels.IsModalOpen : GameOverWatcher.IsResultPanelOpen);

    [SerializeField] private Transform canvasRoot;   // 面板的画布（GlobalCanvas）

    void Awake()
    {
        // 切回 StartScene 时会再生成一个 GameRoot，这里把自己销毁，保证全局只有一份
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);   // 整棵子树常驻（包含 GlobalCanvas）
        //设置这个面板管理器生成的面板在哪个画布下
        Panels = new PanelManager(canvasRoot);      

        // 切场景时统一清理面板：场景专属的销毁实例，全局的只隐藏
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    /// <summary>场景加载完成后清理面板，避免上个场景的面板残留到新场景</summary>
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Panels != null) Panels.PopAll();
    }

    void Update()
    {
        if (IsLeaving || GameOverWatcher.HasResult || MatchLoading.IsLoading) return;

        // Tab：只在游戏场景里开关玩家数据面板
        if (Input.GetKeyDown(KeyCode.Tab))
            ToggleStatsPanel();

        //检测到“esc”按下
        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        // 已有面板就关闭最上方的面板（结算面板不允许 Esc 关闭）
        if (!Panels.IsEmpty)
        {
            if (Panels.Top.AllowEscapeClose) Panels.Pop();
            return;
        }
        if (SceneManager.GetActiveScene().name == "LobbyScene")
        {
            var lobby = FindObjectOfType<LobbyView>();
            if (lobby && lobby.TryGoBack()) return;
        }
        //打开设置面板
        Panels.Push(new SettingsPanel());

    }

    /// <summary>Tab 开关数据面板：已开就关；没开且当前没有别的面板才打开</summary>
    private void ToggleStatsPanel()
    {
        if (SceneManager.GetActiveScene().name != "MainScene") return;   // 只在游戏场景生效

        if (Panels.Top is StatsPanel)
        {
            Panels.Pop();
            return;
        }

        if (Panels.IsEmpty)
            Panels.Push(new StatsPanel());
    }

    public static bool ShowDisconnectNotice { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        ShowDisconnectNotice = false;
        exitRunner = null;
    }

    // 本机客户端停止时 NGO 仍在清理对象，等到下一帧再处理管理器。
    public static void OnClientStopped(bool wasHost)
    {
        var network = NetworkManager.Singleton;
        if (network != null) network.OnClientStopped -= OnClientStopped;
        if (GameOverWatcher.HasResult || wasHost || IsLeaving || network == null || !network.isActiveAndEnabled) return;

        MonoBehaviour runner = Instance;
        if (runner == null) runner = MatchLoading.Current;
        if (runner == null) runner = FindObjectOfType<LobbyManager>();
        if (runner == null) runner = FindObjectOfType<GameManager>();
        if (runner == null) return;

        ShowDisconnectNotice = true;
        BackToMenu(runner);
    }

    public static void ClearDisconnectNotice()
    {
        ShowDisconnectNotice = false;
    }

    /// <summary>大厅、对局和被动断线共用的退出入口。</summary>
    public static void BackToMenu(MonoBehaviour fallback = null)
    {
        ExitSession(fallback, stayInLobby: false);
    }

    public static void LeaveRoom(LobbyManager lobby)
    {
        ExitSession(lobby, stayInLobby: true);
    }

    private static void ExitSession(MonoBehaviour fallback, bool stayInLobby)
    {
        if (IsLeaving) return;

        exitRunner = Instance != null ? Instance : fallback;
        if (exitRunner == null)
        {
            Debug.LogError("[GameRoot] 缺少执行退出流程的对象");
            return;
        }
        exitRunner.StartCoroutine(ExitSessionRoutine(stayInLobby));
    }

    private static IEnumerator ExitSessionRoutine(bool stayInLobby)
    {
        try
        {
            if (ShowDisconnectNotice) yield return null;
            var network = NetworkManager.Singleton;
            if (network != null)
            {
                var relay = network.GetComponent<UosRoomService>();
                if (relay) relay.BeginLeave();
                // 未开房时只需销毁管理器。连接中、已连接或作为房主时先正常关闭。
                if (!network.ShutdownInProgress && (network.IsClient || network.IsServer))
                    network.Shutdown();

                // NGO 1.12.2 的房主会等待客户端断开，内部超时为 5 秒。
                // 额外留 2 秒给清理流程，防止连接失败时关闭标志一直未复位。
                const float shutdownTimeout = 7f;
                float deadline = Time.realtimeSinceStartup + shutdownTimeout;
                while (network != null && network.ShutdownInProgress)
                {
                    if (Time.realtimeSinceStartup >= deadline)
                    {
                        Debug.LogWarning("[GameRoot] 网络关闭超时，强制销毁 NetworkManager");
                        break;
                    }
                    yield return null;
                }

                // NGO 先结束连接，再让房主回收本次云房间。
                if (relay) yield return relay.CloseOwnedRoom();

                // 正常离房只结束本局，保留大厅、输入的 IP 和可复用的网络管理器。
                if (stayInLobby && network != null && !network.ShutdownInProgress &&
                    !network.IsListening && SceneManager.GetActiveScene().name == "LobbyScene")
                {
                    network.ConnectionApprovalCallback = null;
                    yield break;
                }

                if (network != null)
                {
                    Destroy(network.gameObject);
                    // Destroy 在帧末执行，等待旧 Singleton 真正失效。
                    while (network != null)
                        yield return null;
                }
            }

            if (Instance != null) Panels?.PopAll();
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync(stayInLobby ? "LobbyScene" : "StartScene", LoadSceneMode.Single);
        }
        finally
        {
            exitRunner = null;
        }
    }
}
