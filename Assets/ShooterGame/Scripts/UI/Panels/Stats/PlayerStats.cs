/// <summary>
/// 玩家数据快照。View 只认这一份数据，不关心它是从哪个组件读出来的。
/// </summary>
public struct PlayerStats
{
    public float health;          // 当前生命
    public float maxHealth;       // 最大生命
    public float moveSpeed;       // 移速（米/秒）
    public int damage;            // 单发伤害
    public float critRate;        // 暴击率 0~1
    public float critMultiplier;  // 暴击倍率 1 = 100%
    public float fireInterval;    // 射击间隔（秒/发）
}
