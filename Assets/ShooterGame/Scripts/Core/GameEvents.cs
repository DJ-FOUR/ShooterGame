using UnityEngine;

/// <summary>
/// 全局事件表：让"发事件的系统"和"听事件的界面"互不认识。
/// 只放静态事件，不放任何逻辑。
/// </summary>
public static class GameEvents
{
    /// <summary>
    /// 波次的事件申明
    /// </summary>
    public static event System.Action<int, string> WaveStarted;
    /// <summary>
    /// 启动波次（编号与名字）
    /// </summary>
    /// <param name="waveIndex"></param>
    /// <param name="waveName"></param>
    public static void RaiseWaveStarted(int waveIndex, string waveName)
    {
        if (WaveStarted != null) WaveStarted(waveIndex, waveName);
    }
}
