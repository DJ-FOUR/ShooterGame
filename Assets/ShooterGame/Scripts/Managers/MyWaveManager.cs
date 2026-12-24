using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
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
    private int spawnedInWave;       // 本波已刷出数量
    private float spawnTimer;        // 距离下一次刷怪的倒计时
    private float waitTimer;         // 距离下一波开始的倒计时
    private bool spawning;           // 是否正在刷本波
    private bool finished;           // 所有波次是否已刷完

    /// <summary>所有波次是否都已刷完（不代表场上敌人已清空，结算判定要用两个条件）</summary>
    public bool IsFinished => finished;

    void Start()
    {
        if (waveConfig == null || waveConfig.waves == null || waveConfig.waves.Length == 0)
        {

            enabled = false;
            return;
        }

        waitTimer = waveConfig.startDelay;
    }

    void LateUpdate()
    {
        // 联机模式下，只有服务器负责刷怪
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.IsListening &&
            !NetworkManager.Singleton.IsServer)
            return;

        // 判负之后停止本波和后续波次。暂停时即使计时已归零也不刷怪。
        if (GameRoot.IsLeaving || MatchLoading.IsLoading || GameOverWatcher.HasResult || Time.timeScale == 0f)
            return;
        //当前波次刷完
        if (finished) return;       
        //正在刷当前波次
        if (spawning)               
        {
            UpdateSpawning();
        }
        //开始刷下一波
        else
        {
            waitTimer -= Time.deltaTime;
            if (waitTimer <= 0f) BeginNextWave();
        }
    }

    /// <summary>
    /// 开始刷下一波
    /// </summary>
    void BeginNextWave()
    {
        waveIndex++;
        if (waveIndex >= waveConfig.waves.Length)
        {
            finished = true;
            return;
        }
        spawnedInWave = 0;
        spawning = true;
        spawnTimer = 0f;   // 立刻刷第一只

        WaveEntry wave = waveConfig.waves[waveIndex];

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

    /// <summary>
    /// 刷本波剩余敌人
    /// </summary>
    void UpdateSpawning()
    {
        WaveEntry wave = waveConfig.waves[waveIndex];

        spawnTimer -= Time.deltaTime;
        if (spawnedInWave < wave.count && spawnTimer <= 0f)
        {
            SpawnOne(wave);
            spawnedInWave++;
            spawnTimer = wave.spawnInterval;
        }

        if (spawnedInWave >= wave.count)
        {
            spawning = false;
            waitTimer = waveConfig.timeBetweenWaves;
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
