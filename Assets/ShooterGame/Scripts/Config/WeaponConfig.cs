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
    public int damage = 25;             // 单发伤害
    public float fireInterval = 0.15f;  // 两发之间的间隔（秒）
    public float propForce = 5f;        // 打到道具时的推力
}
