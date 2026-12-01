using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 敌人配置表（数据资产，不是挂在物体上的组件）。
/// 每种敌人在 Assets 里存一个 .asset 文件，填好数值；
/// 敌人的脚本运行时只读取它，不修改它。
/// </summary>
[CreateAssetMenu(menuName = "Game/Enemy Config", fileName = "EnemyConfig")]
public class EnemyConfig : ScriptableObject
{
    [Header("显示")]
    public string displayName = "未命名敌人";

    [Header("预制体：刷怪时实例化这个")]
    public GameObject prefab;

    [Header("生命与移动")]
    public float maxHealth = 100f;
    public float moveSpeed = 3f;

    [Header("攻击")]
    public float damage = 10f;
    public float attackInterval = 2.5f;

    [Header("奖励")]
    public int score = 10;
    public Image sp;
}