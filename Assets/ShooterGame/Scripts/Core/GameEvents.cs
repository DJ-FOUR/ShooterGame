using UnityEngine;
using System;
/// <summary>
/// 全局事件表：让"发事件的系统"和"听事件的界面"互不认识。
/// 只放静态事件，不放任何逻辑。
/// </summary>
public static class GameEvents
{
    /// <summary>
    /// 建立波次事件，存无返回值的方法，目前是空的
    /// </summary>
    public static event Action<int, string> WaveStarted;
    /// <summary>
    /// 启用波次
    /// </summary>
    /// <param name="waveIndex"></param>
    /// <param name="waveName"></param>
    public static void RaiseWaveStarted(int waveIndex, string waveName)
    {
        //事件调用
        if (WaveStarted != null) WaveStarted(waveIndex, waveName);
    }

    /// <summary>
    /// 造成伤害：(世界坐标, 伤害值, 是否暴击)。战斗逻辑发，UI 层跳字用
    /// </summary>
    public static event Action<Vector3, int, bool> DamageDealt;

    public static void RaiseDamageDealt(Vector3 worldPos, int amount, bool isCrit)
    {
        if (DamageDealt != null) DamageDealt(worldPos, amount, isCrit);
    }
}
