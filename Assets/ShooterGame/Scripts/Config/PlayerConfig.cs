using UnityEngine;

/// <summary>
/// 玩家配置表（可编程对象）。
/// 管“人物”身上的数值：血量、无敌时间、移动。
/// 武器的数值（伤害、射速、暴击）在 WeaponConfig 里，不放在这里。
/// 挂在玩家根节点的 MyPlayerHealth 上，作为"中心提供者"，
/// 同物体上的 PlayerMovement 通过 GetComponent 取同一份。
/// </summary>
[CreateAssetMenu(menuName = "Game/Player Config", fileName = "PlayerConfig")]
public class PlayerConfig : ScriptableObject
{
    [Header("生命")]
    [Tooltip("最大血量")]
    [Range(1f, 1000f)]
    public float maxHealth = 100f;

    [Tooltip("受击后的无敌时间（秒）。0 = 不无敌，每次受击都掉血")]
    [Range(0f, 5f)]
    public float invincibleTime = 0f;

    [Header("移动")]
    [Tooltip("移动速度（米/秒）")]
    [Range(0f, 20f)]
    public float moveSpeed = 6f;
}
