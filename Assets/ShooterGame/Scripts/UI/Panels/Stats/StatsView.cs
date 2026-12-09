using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 玩家数据面板的视图（MVP 里的 V）。
/// 只负责把一份 PlayerStats 显示成文字，不认识血量组件、配置表、武器。
/// </summary>
public class StatsView : MonoBehaviour
{
    [Header("数据行")]
    public Text healthText;
    public Text speedText;
    public Text damageText;
    public Text critRateText;
    public Text critDamageText;
    public Text fireRateText;

    private Func<PlayerStats> source;

    /// <summary>由 Presenter 调用：给一个"取当前数据"的方法</summary>
    public void Bind(Func<PlayerStats> provider)
    {
        source = provider;
        Refresh();
    }

    public void Unbind() => source = null;

    private void Update()
    {
        // 面板打开期间每帧刷新，血量、移速变化立刻能看到
        if (source == null) return;
        Refresh();
    }

    private void Refresh()
    {
        PlayerStats s = source();

        if (healthText != null)
            healthText.text = "生命 " + Mathf.CeilToInt(s.health) + " / " + Mathf.CeilToInt(s.maxHealth);

        if (speedText != null)
            speedText.text = "移速 " + s.moveSpeed.ToString("0.0") + " m/s";

        if (damageText != null)
            damageText.text = "伤害 " + s.damage;

        if (critRateText != null)
            critRateText.text = "暴击率 " + (s.critRate * 100f).ToString("0.#") + "%";

        if (critDamageText != null)
            critDamageText.text = "暴击伤害 " + (s.critMultiplier * 100f).ToString("0.#") + "%";

        if (fireRateText != null)
            fireRateText.text = "射速 " + (s.fireInterval > 0f ? (1f / s.fireInterval).ToString("0.0") : "0") + " 发/秒";
    }
}
