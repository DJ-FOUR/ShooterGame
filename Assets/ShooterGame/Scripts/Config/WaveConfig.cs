using UnityEngine;

/// <summary>
/// 一波敌人的配置。
/// </summary>

[System.Serializable]       //为了让WaveEntry可以在Inspector里面显示
public class WaveEntry
{
    public string waveName = "第 1 波";

    [Tooltip("本波会出现的敌人类型，随机取一个")]
    public EnemyConfig[] enemies;

    [Tooltip("本波总共刷多少只")]
    public int count = 5;

    [Tooltip("每只之间的间隔（秒）")]
    public float spawnInterval = 1f;
}

/// <summary>
/// 波次配置表（可编程对象）。
/// 一场关卡一份，决定每一波出什么、出多少、多快。
/// </summary>
[CreateAssetMenu(menuName = "Game/Wave Config", fileName = "WaveConfig")]
public class WaveConfig : ScriptableObject
{
    [Header("节奏")]
    [Tooltip("开始第一波前的等待时间")]
    public float startDelay = 2f;

    [Tooltip("一波刷完之后，隔多久开下一波")]
    public float timeBetweenWaves = 5f;

    [Header("波次列表")]
    public WaveEntry[] waves;
}
