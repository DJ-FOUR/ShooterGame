using UnityEngine;

/// <summary>
/// 武器配置表（可编程对象）。
/// 只有 MyPlayerShooting 一个消费者，而且它挂在子节点上，
/// 所以直接在这个组件上用 public 字段拖拽，不走 Provider。
/// </summary>
[CreateAssetMenu(menuName = "Game/Weapon Config", fileName = "WeaponConfig")]
public class WeaponConfig : ScriptableObject
{
    [Header("显示")]
    public string displayName = "玩具枪";

    [Header("射击")]
    [Tooltip("单发伤害")]
    public int damage = 25;

    [Tooltip("两次射击的间隔（秒）。0.15 = 每秒约 6.7 发，数字越小射速越快")]
    public float fireInterval = 0.15f;

    [Tooltip("打到道具时的推力")]
    public float propForce = 5f;

    [Header("暴击")]
    [Range(0f, 1f)]
    public float critRate = 0.2f;       // 暴击率：0.2 = 20% 的射击会暴击
    public float critMultiplier = 2f;   // 暴击伤害倍率：2 = 双倍伤害
}
