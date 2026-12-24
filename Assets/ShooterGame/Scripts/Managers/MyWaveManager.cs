using UnityEngine;
using Unity.Netcode;

/// <summary>
/// 波次刷怪器：按 WaveConfig 里的波次表，在多个刷怪点轮流生成敌人。
/// </summary>
public class MyWaveManager : NetworkBehaviour
{
    [Header("波次配置表")]
    public WaveConfig waveConfig;   //波次配置

    [Header("刷怪点（留空则用本物体的位置）")]
    public Transform[] spawnPoints;

    private int waveIndex = -1;      // 当前波次下标，-1 表示还没开始
    private int remaining;           // 本波剩余数量，归零后等待下一波
    private float timer;             // 距离下一次刷怪或下一波开始的倒计时
    private float spawnScale;

    /// <summary>所有波次是否都已刷完（不代表场上敌人已清空，结算判定要用两个条件）</summary>
    public bool IsFinished { get; private set; }

    void Start()
    {
        if (waveConfig == null || waveConfig.waves == null || waveConfig.waves.Length == 0)
        {
            enabled = false;
            return;
        }

        spawnScale = GameplaySettings.SpawnScale;
        timer = waveConfig.startDelay;
    }

    void LateUpdate()
    {
        // 联机模式下，只有服务器负责刷怪
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.IsListening &&
            !NetworkManager.Singleton.IsServer)
            return;

        // 判负之后停止本波和后续波次。暂停时即使计时已归零也不刷怪。
        if (IsFinished || GameRoot.IsLeaving || MatchLoading.IsLoading || GameOverWatcher.HasResult || Time.timeScale == 0f)
            return;

        timer -= Time.deltaTime * spawnScale;
        if (timer > 0f) return;

        // 当前波次刷完，开始刷下一波
        if (remaining <= 0)
        {
            BeginNextWave();
            return;
        }

        // 刷本波剩余敌人
        WaveEntry wave = waveConfig.waves[waveIndex];
        SpawnOne(wave);
        remaining--;
        timer = remaining > 0 ? wave.spawnInterval : waveConfig.timeBetweenWaves;
    }

    /// <summary>
    /// 开始刷下一波
    /// </summary>
    void BeginNextWave()
    {
        waveIndex++;
        if (waveIndex >= waveConfig.waves.Length)
        {
            IsFinished = true;
            return;
        }

        WaveEntry wave = waveConfig.waves[waveIndex];
        remaining = Mathf.RoundToInt(wave.count * spawnScale);
        timer = remaining > 0 ? 0f : waveConfig.timeBetweenWaves;   // 立刻刷第一只

        if (IsSpawned)
        {
            // 联机：服务器通知所有客户端
            if (IsServer)
                WaveStartedClientRpc(waveIndex + 1, wave.waveName);
        }
        else
        {
            // 单机：直接触发本地事件
            GameEvents.RaiseWaveStarted(waveIndex + 1, wave.waveName);
        }
    }

    /// <summary>从本波的类型池里随机取一种，在随机刷怪点生成</summary>
    void SpawnOne(WaveEntry wave)
    {
        if (wave.enemies == null || wave.enemies.Length == 0) return;

        EnemyConfig cfg = wave.enemies[Random.Range(0, wave.enemies.Length)];
        if (cfg == null || cfg.prefab == null)
        {
            return;
        }

        Vector3 pos = transform.position;
        Quaternion rot = transform.rotation;
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            Transform point = spawnPoints[Random.Range(0, spawnPoints.Length)];
            if (point != null)
            {
                pos = point.position;
                rot = point.rotation;
            }
        }

        // 在本地生成敌人
        GameObject enemy = Instantiate(cfg.prefab, pos, rot);

        // 联机模式下，服务器通知客户端生成敌人
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.IsListening &&
            NetworkManager.Singleton.IsServer)
        {
            if (enemy.TryGetComponent<NetworkObject>(out var netObj))
            {
                netObj.Spawn();     // 执行网络生成
            }
        }
    }
    // 通知客户端显示波次UI
    [ClientRpc]
    private void WaveStartedClientRpc(int waveNumber, string waveName)
    {
        GameEvents.RaiseWaveStarted(waveNumber, waveName);
    }
}
