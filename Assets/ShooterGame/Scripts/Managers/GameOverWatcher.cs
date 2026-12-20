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
public class GameOverWatcher : MonoBehaviour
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

    private MyPlayerHealth player;
    private MyWaveManager waveManager;

    private float elapsed;        // 进入场景后经过的时间
    private float checkTimer;     // 距下一次敌人数量检测的倒计时
    private float clearDuration;  // 「波次已完 + 场上无敌人」已持续的时长
    private int aliveEnemies;     // 缓存的敌人数量
    private bool finished;        // 是否已经判定过，防止重复触发

    private void Start()
    {
        // 联机胜负必须由服务器统一判定，不能只拿场景里第一个 MyPlayerHealth。
        // 阶段 2 暂不做联机结算；阶段 4 会用 NetworkVariable / ClientRpc 重写并恢复。
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager != null && networkManager.IsListening)
        {
            Debug.Log("[结算] 联机结算将在阶段 4 由服务器统一判定，本阶段停用本地 GameOverWatcher。");
            enabled = false;
            return;
        }

        // 下面仍是单机兼容路径：单机场景只有一个玩家
        player = FindObjectOfType<MyPlayerHealth>();
        waveManager = FindObjectOfType<MyWaveManager>();

        if (player == null)
            Debug.LogWarning("[结算] 场景里没有 MyPlayerHealth，失败判定不会生效");

        if (waveManager == null)
            Debug.LogWarning("[结算] 场景里没有 MyWaveManager，会退化成「场上无敌人即胜利」");
    }

    private void Update()
    {
        if (finished || MatchLoading.IsLoading) return;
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
        if ((player != null && player.IsPlayerDead))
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
        finished = true;
        StartCoroutine(ShowPanelAfterDelay(victory));
    }

    private IEnumerator ShowPanelAfterDelay(bool victory)
    {
        // 用 Realtime 而不是 WaitForSeconds：
        // 万一延迟期间有人按 Esc 打开设置面板把 timeScale 归零，倒计时也能走完
        yield return new WaitForSecondsRealtime(delayBeforePanel);

        if (GameRoot.Panels == null)
        {
            Debug.LogWarning("[结算] GameRoot.Panels 为空。GameRoot 挂在 StartScene 上，" +
                             "直接从 MainScene 启动游戏时不会有结算面板。");
            yield break;
        }

        GameRoot.Panels.Push(new GameOverPanel(victory));
    }
}
