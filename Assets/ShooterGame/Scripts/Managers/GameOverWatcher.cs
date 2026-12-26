using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 结算判定器：挂在 MainScene 的 EnemyManager 上。
///
/// 胜利：波次全部刷完 且 场上没有敌人，稳定一段时间后触发；
/// 失败：玩家死亡，立即进入倒计时。
/// 触发后延迟若干秒再弹出结算面板，给死亡动画/粒子留时间。
/// </summary>
[DefaultExecutionOrder(100)] // 在敌人攻击后判定死亡，先于 LateUpdate 的刷怪逻辑。
public class GameOverWatcher : NetworkBehaviour
{
    [Header("判定")]
    [Tooltip("开局后这段时间内不判胜利，避免第一波还没刷出来就误判")]
    public float startupGrace = 3f;

    [Tooltip("波次刷完且场上无敌人后，要持续这么久才算胜利（秒）")]
    public float victorySettleTime = 1.5f;

    [Tooltip("敌人数量检测间隔（秒），没必要每帧 FindObjectsOfType")]
    public float checkInterval = 0.25f;

    [Header("表现")]
    [Tooltip("判定结束到弹出面板之间的延迟（秒）")]
    public float delayBeforePanel = 1f;

    private static GameOverWatcher ended;
    public static bool HasResult => ended != null;
    // 从 MainScene 直接启动时没有 GameRoot，也要在实际打开面板后拦截输入。
    private GameOverPanel resultPanel;
    public static bool IsResultPanelOpen => HasResult && ended.resultPanel?.Root != null;
    private GameManager game;
    private MatchHud hud;
    private MyPlayerHealth player;
    private MyWaveManager waveManager;

    private float elapsed;        // 进入场景后经过的时间
    private float checkTimer;     // 距下一次敌人数量检测的倒计时
    private float clearDuration;  // 「波次已完 + 场上无敌人」已持续的时长
    private int aliveEnemies;     // 缓存的敌人数量
    private bool finished;        // 是否已经判定过，防止重复触发
    private bool isOnline;        // 是否处于联机模式


    public override void OnDestroy()
    {
        hud?.Dispose();
        base.OnDestroy();
    }

    private void Start()
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        isOnline = networkManager != null && networkManager.IsListening;

        // 联机时只有服务器负责判定胜负
        game = FindObjectOfType<GameManager>();
        if (isOnline) hud = new MatchHud(game);
        // 单机模式获取本地玩家
        if (!isOnline)
        {
            player = FindObjectOfType<MyPlayerHealth>();
        }
        waveManager = FindObjectOfType<MyWaveManager>();
    }

    private void Update()
    {
        if (GameRoot.IsLeaving || MatchLoading.IsLoading) return;
        // 最后的扣血同步可能晚于结算 RPC，查看成绩前继续刷新血条。
        hud?.Refresh();
        if (finished || Time.timeScale == 0f) return;
        if (isOnline && (!IsSpawned || !IsServer)) return;
        if (SceneManager.GetActiveScene().name != "MainScene") return;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 调试时跳过战斗判定，沿用正常结算流程。
        if (Input.GetKeyDown(KeyCode.F8))
        {
            Finish(true);
            return;
        }
        if (Input.GetKeyDown(KeyCode.F9))
        {
            Finish(false);
            return;
        }
#endif

        elapsed += Time.deltaTime;

        // ① 失败：玩家死亡，不用等稳定时间
        if (AreAllPlayersDead())
        {
            Finish(false);
            return;
        }

        // ② 胜利：给开局留一段宽限期
        if (elapsed < startupGrace) return;

        checkTimer -= Time.deltaTime;
        if (checkTimer <= 0f)
        {
            checkTimer = checkInterval;
            aliveEnemies = CountAliveEnemies();
        }

        bool allSpawned = waveManager == null || waveManager.IsFinished;

        if (allSpawned && aliveEnemies == 0)
            clearDuration += Time.deltaTime;
        else
            clearDuration = 0f;

        if (clearDuration >= victorySettleTime)
            Finish(true);
    }

    /// <summary>
    /// 场上敌人数量。
    /// 用 MyEnemyHealth 计数而不是 Tag：死亡中的敌人还要 1 秒才销毁，
    /// 正好让「清场」比「最后一只倒下」晚一点，不会抢在死亡动画前面弹出面板。
    /// </summary>
    private static int CountAliveEnemies()
    {
        return FindObjectsOfType<MyEnemyHealth>().Length;
    }

    private void Finish(bool victory)
    {
        if (finished) return;

        if (!isOnline)
        {
            ReceiveResult(victory, null);
            return;
        }

        var clients = NetworkManager.Singleton.ConnectedClientsList;
        var results = new MatchScore[clients.Count];
        for (int i = 0; i < clients.Count; i++)
        {
            var obj = clients[i].PlayerObject;
            if (!obj || !obj.IsSpawned) return;
            var setup = obj.GetComponent<PlayerNetworkSetup>();
            results[i] = new MatchScore
            {
                Number = setup.PlayerNumber,
                Id = new Unity.Collections.FixedString64Bytes(obj.GetComponent<PlayerNameplate>().DisplayId),
                Color = setup.NumberColor,
                Points = setup.ScoreKeeper.ServerScore
            };
        }
        System.Array.Sort(results, (a, b) => a.Number.CompareTo(b.Number));
        finished = true;
        // 下一步在这里通知所有客户端
        ResultClientRpc(victory, results);
    }

    [ClientRpc]
    private void ResultClientRpc(bool victory, MatchScore[] results)
    {
        ReceiveResult(victory, results);
    }

    private void ReceiveResult(bool victory, MatchScore[] results)
    {
        if (HasResult || GameRoot.IsLeaving) return;
        finished = true;
        ended = this;
        ToyRoomSound.Current?.Result(victory);
        if (GameRoot.Instance != null) GameRoot.Panels?.PopAll();
        // 单机保留原有结算逻辑
        StartCoroutine(ShowPanelAfterDelay(new GameOverPanel(victory, MyPlayerScores.Scores, results)));
    }

    private IEnumerator ShowPanelAfterDelay(GameOverPanel panel)
    {
        // 用 Realtime 而不是 WaitForSeconds：
        // 万一延迟期间有人按 Esc 打开设置面板把 timeScale 归零，倒计时也能走完
        yield return new WaitForSecondsRealtime(delayBeforePanel);

        // 编辑器直接运行 MainScene 时没有常驻画布，使用本场景 HUD。
        var panels = GameRoot.Instance != null ? GameRoot.Panels : new PanelManager(game.scoresText.canvas.transform);
        // 只在按钮出现时释放一次鼠标，保留移动和后续视角切换。
        Camera.main?.GetComponent<ViewModeController>()?.ReleaseCursorForResults();
        MatchHud.ShowButton(game, () =>
        {
            hud?.Hide();
            enabled = false;
            resultPanel = panel;
            panels.Push(panel);
        });
    }
    // 判断所有玩家是否死亡
    private bool AreAllPlayersDead()
    {
        // 单机模式
        if (!isOnline)
        {
            return player != null && player.IsPlayerDead;
        }

        // 联机模式
        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null || !networkManager.IsServer)
            return false;

        int playerCount = 0;

        foreach (var client in networkManager.ConnectedClientsList)
        {
            NetworkObject playerObject = client.PlayerObject;

            // 玩家尚未生成，暂不判定失败
            if (playerObject == null || !playerObject.IsSpawned)
                return false;

            MyPlayerHealth health =
                playerObject.GetComponent<MyPlayerHealth>();

            if (health == null) return false;

            playerCount++;

            // 只要还有一个玩家存活，游戏就继续
            if (!health.IsPlayerDead)
                return false;
        }

        // 防止没有玩家时误判失败
        return playerCount > 0;
    }
}
