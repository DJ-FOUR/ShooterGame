using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>管理加载与开场运镜，在开局前持续锁定输入、刷怪和结算。</summary>
public sealed class MatchLoading : MonoBehaviour
{
    public const string SceneName = "LoadingScene"; // 加载场景名
    private const string Map = "MainScene"; // 游戏地图场景名
    public static MatchLoading Current { get; private set; } // 本机当前加载组件
    public static bool IsLoading => Current != null; // 是否处于加载或倒计时阶段
    public static bool CanBindPlayers => !IsLoading || Current.mapReady; // 是否允许绑定玩家

    [SerializeField] private Text title; // 模式标题
    [SerializeField] private Text status; // 状态提示文字
    [SerializeField] private Text percent; // 进度百分比文字
    [SerializeField] private RectTransform fill; // 进度条填充区域
    [SerializeField] private CanvasGroup pulse; // 状态提示画布组
    [SerializeField, Min(0f), Tooltip("最短加载显示时间（秒），包含地图加载耗时。设为 0 可关闭。")]
    private float minimumDisplaySeconds = 2f; // 最短展示时间（秒）
    [SerializeField] private GameObject loadingView; // 加载面板
    private IntroCameraController introView;
    private const int CountdownSeconds = 3; // 倒计时秒数，用于同步运镜进度
    private double playAt; // 预定开局时刻
    private PlayerNetworkSetup localPlayer; // 本机玩家组件
    private bool reportedReady; // 本机是否已上报就绪
    private float bindingDeadline; // 玩家就绪截止时刻

    private float startedAt; // 展示计时起点
    private NetworkManager network; // 网络管理器
    private NetworkSceneManager scenes; // 网络场景管理器
    private AsyncOperation mapLoad; // 本机地图异步加载操作
    private bool loadingSceneReady; // 加载场景网络切换是否结束
    private bool mapReady; // 地图网络切换是否结束
    private int displayedProgress = -1; // 当前显示的进度百分比

    // Unity 初始化加载组件时调用。先注册本机实例和回菜单回调，联机时再订阅 NGO 事件。
    private void Awake()
    {
        Current = this;
        // Single 切到地图时保留加载画布，显示加载进度并在后台计时。
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += HandleSceneLoaded;
        network = NetworkManager.Singleton;
        if (network == null || !network.IsListening) return;

        // 在 Awake 订阅，房主独自开房时第一轮完成事件可能早于 Start。
        scenes = network.SceneManager;
        scenes.OnLoad += OnLoad;
        scenes.OnLoadEventCompleted += OnAllLoaded;
    }

    // Unity 将这个 Start 作为协程运行。单人自己加载地图，房主发起网络切场，普通客户端等通知。
    private IEnumerator Start()
    {
        if (scenes == null) startedAt = Time.unscaledTime;
        title.text = scenes == null ? "单人游戏" : "多人联机";
        status.text = scenes == null ? "正在准备战场" :
            network.IsServer ? "正在等待其他玩家" : "正在等待房主加载地图";
        // 先绘制画布，也避免在 NGO 的完成回调中嵌套开始下一次切场。
        yield return null;
        if (GameRoot.IsLeaving) yield break;

        if (scenes == null)
        {
            mapLoad = SceneManager.LoadSceneAsync(Map);
        }
        else if (network.IsServer)
        {
            // 条件仍成立就暂停协程，下一帧再检查。等待期间 OnAllLoaded 可以把标记改为 true。
            while (!loadingSceneReady && !GameRoot.IsLeaving) yield return null;
            if (GameRoot.IsLeaving) yield break;
            // Started 只代表 NGO 已启动切场，后续进度从 OnLoad 提供的操作对象读取。
            var result = scenes.LoadScene(Map, LoadSceneMode.Single);
            if (result != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"[Loading] 无法加载 {Map}：{result}");
                GameRoot.BackToMenu(this);
            }
        }
    }

    // NGO 开始加载时回调。clientId 表示事件对应的客户端，operation 是这次加载的操作。
    private void OnLoad(ulong clientId, string sceneName, LoadSceneMode mode, AsyncOperation operation)
    {
        // 每台机器只保存自己加载 MainScene 的操作，用它刷新本机进度。
        if (sceneName == Map && clientId == network.LocalClientId)
            mapLoad = operation;
    }

    // NGO 汇总一轮切场后回调。按 sceneName 区分两轮，completed 和 timedOut 分别列出完成和超时的客户端 ID。
    private void OnAllLoaded(string sceneName, LoadSceneMode mode,
        List<ulong> completed, List<ulong> timedOut)
    {
        if (sceneName != SceneName && sceneName != Map) return;
        // NGO 将已掉线的玩家也列在 timedOut 中，只处理仍连接的超时者。
        if (network.IsServer)
        {
            foreach (ulong id in timedOut)
                if (id != network.LocalClientId && network.ConnectedClients.ContainsKey(id))
                    network.DisconnectClient(id);
        }
        else if (timedOut.Contains(network.LocalClientId))
        {
            GameRoot.BackToMenu(this);
            return;
        }

        if (sceneName == SceneName)
        {
            // 联机从全员进入加载场景开始计时，房主不会因先进入而提前开局。
            startedAt = Time.unscaledTime;
            loadingSceneReady = true;
        }
        else
        {
            // 本机收到了地图这一轮的完成通知，GameManager 可以开始绑定玩家。
            mapReady = true;
            bindingDeadline = Time.unscaledTime + network.NetworkConfig.LoadSceneTimeOut;
        }
    }

    // 联机时由 GameManager 调用。角色已应用出生点并绑定本机视角和界面，接下来可以上报就绪。
    public void PlayerBound(PlayerNetworkSetup player)
    {
        localPlayer = player;
    }

    // 联机各端收到同一个服务器时间戳，消息到达的先后不会累加到倒计时里。
    // 由 PlayerNetworkSetup.ScheduleStartClientRpc 调用，保存开局时刻，下一次 Update 就会检查倒计时。
    public void ScheduleStart(double serverTime)
    {
        playAt = serverTime;
    }

    // Unity 每帧调用。已安排开局就处理倒计时，否则刷新进度并判断能否进入下一阶段。
    private void Update()
    {
        if (GameRoot.IsLeaving) return;
        if (playAt > 0)
        {
            UpdateCountdown();
            return;
        }
        pulse.alpha = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 4f);
        if (mapLoad == null || (scenes != null && !loadingSceneReady)) return;

        // 地图加载和保底时间并行，显示进度取两者中较慢的一项。
        float elapsed = Time.unscaledTime - startedAt;
        // 例如最短展示 2 秒，经过 0.5 秒时，时间进度为 0.25，进度条最多显示 25%。
        float timeProgress = minimumDisplaySeconds > 0f ? Mathf.Clamp01(elapsed / minimumDisplaySeconds) : 1f;
        // 这里只检查本机地图和展示时间。即使 ready 为 true，联机时也可能还要等其他玩家。
        bool ready = mapLoad.isDone && elapsed >= minimumDisplaySeconds;
        // 未就绪时取较慢的进度，向下取整并限制到 99%。只有 ready 成立才显示 100%。
        int progress = ready ? 100 : Mathf.Min(99, Mathf.FloorToInt(Mathf.Min(mapLoad.progress, timeProgress) * 100));
        if (progress != displayedProgress)
        {
            displayedProgress = progress;
            fill.anchorMax = new Vector2(progress / 100f, 1);
            percent.text = progress + "%";
            status.text = ready && scenes != null ? "正在等待其他玩家" : "正在加载地图";
        }
        if (!ready) return;
        if (scenes == null)
        {
            playAt = Time.unscaledTimeAsDouble + CountdownSeconds;
            UpdateCountdown();
        }
        else if (mapReady) WaitForPlayers();
    }

    // 本机显示 100% 且收到地图轮完成通知后，Update 每帧调用，直到安排开局或退出。
    private void WaitForPlayers()
    {
        if (network.IsServer && Time.unscaledTime >= bindingDeadline)
        {
            Debug.LogError("[Loading] 玩家就绪超时，返回主菜单");
            GameRoot.BackToMenu(this);
            return;
        }
        if (localPlayer == null) return;
        if (!reportedReady)
        {
            // 本机只上报一次。服务器是否接受，另看该玩家的 ReadyOnServer。
            reportedReady = true;
            localPlayer.ReportReadyServerRpc();
        }
        // 普通客户端上报后就停在这里，等开局消息。房主还要检查所有在线玩家，包括自己。
        if (!network.IsServer) return;

        // 每帧检查仍在线的玩家，等待期间断线不会留下失效的就绪记录。
        foreach (var client in network.ConnectedClientsList)
        {
            if (client.PlayerObject == null ||
                !client.PlayerObject.TryGetComponent(out PlayerNetworkSetup player) ||
                !player.ReadyOnServer) return;
        }
        // 预留消息传输时间，让客户端也能完整看到开场运镜。
        localPlayer.ScheduleStartClientRpc(network.ServerTime.Time + 0.25 + CountdownSeconds);
    }

    // 每帧用目标开局时刻减去当前时刻。即使消息到达时间不同，各端也按同一目标倒计时。
    private void UpdateCountdown()
    {
        double now = scenes == null ? Time.unscaledTimeAsDouble : network.ServerTime.Time;
        float remaining = (float)(playAt - now);
        // 服务器额外留了 0.25 秒传输消息。剩余时间超过 3 秒时继续显示加载面板。
        if (remaining > CountdownSeconds) return;
        ToyRoomSound.Current?.Countdown(remaining);
        if (loadingView.activeSelf)
        {
            loadingView.SetActive(false);
            // 此时 MainScene 已完成本机玩家与相机的绑定。
            var camera = Camera.main;
            if (camera != null) introView = camera.GetComponent<IntroCameraController>();
        }
        // 按预定开局时间采样，帧率波动或消息晚到都不会延后解锁。
        if (introView != null) introView.SetIntroProgress(Mathf.Clamp01(1f - remaining / CountdownSeconds));
        if (remaining > 0) return;

        if (localPlayer != null) localPlayer.SetLocalGameplayEnabled(true);
        Destroy(gameObject);
    }

    // Unity 每次加载完本机场景都会通知这里。若中途返回菜单，销毁跨场景保留的画布。
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "StartScene") Destroy(gameObject);
    }

    // 画布销毁时取消事件订阅。只清理指向自己的 Current，避免误清新创建的加载组件。
    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (scenes != null)
        {
            scenes.OnLoad -= OnLoad;
            scenes.OnLoadEventCompleted -= OnAllLoaded;
        }
        if (Current == this) Current = null;
    }
}
