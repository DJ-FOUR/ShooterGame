using UnityEngine;

/// <summary>
/// 玩家配置表（可编程对象）。
/// 挂在玩家根节点的 MyPlayerHealth 上，作为"中心提供者"，
/// 同物体上的 PlayerMovement 通过 GetComponent 取同一份。
/// </summary>
[CreateAssetMenu(menuName = "Game/Player Config", fileName = "PlayerConfig")]
public class PlayerConfig : ScriptableObject
{
    [Header("生命")]
    public float maxHealth = 100f;

    [Header("移动")]
    public float moveSpeed = 6f;
}
