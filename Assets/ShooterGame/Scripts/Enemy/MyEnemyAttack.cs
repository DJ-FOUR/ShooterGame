using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

public class MyEnemyAttack : MonoBehaviour
{
    private float damage;
    private float attackInterval;
    private float realTime;

    private MyEnemyHealth enemyHealth;

    // 记录攻击范围内的玩家碰撞体
    private readonly HashSet<Collider> targets = new();

    // 记录本次攻击已经受到攻击的玩家，防止重复扣血
    private readonly HashSet<MyPlayerHealth> attackedPlayers = new();

    private void Awake()
    {
        enemyHealth = GetComponent<MyEnemyHealth>();

        EnemyConfig config = enemyHealth.Config;

        damage = (config != null ? config.damage : 10f) * GameplaySettings.DamageScale;
        attackInterval = config != null ? config.attackInterval : 2.5f;

        realTime = attackInterval;
    }

    // 单机允许执行，联机只有服务器允许执行攻击
    private bool CanAttack()
    {
        return NetworkManager.Singleton == null
            || !NetworkManager.Singleton.IsListening
            || NetworkManager.Singleton.IsServer;
    }

    private void Update()
    {
        if (GameRoot.IsLeaving || Time.timeScale == 0f) return;
        if (!CanAttack()) return;
        if (enemyHealth.CurrentHealth() <= 0) return;

        // 累计攻击时间
        realTime += Time.deltaTime;

        // 攻击冷却尚未结束
        if (realTime < attackInterval) return;

        // 攻击范围内所有存活玩家
        if (AttackAllTargets())
        {
            realTime = 0f;
        }
    }

    // 攻击范围内所有存活玩家
    private bool AttackAllTargets()
    {
        // 清空上一次攻击记录
        attackedPlayers.Clear();

        // 清理无效碰撞体
        targets.RemoveWhere(c => c == null || !c.enabled
            || !c.gameObject.activeInHierarchy);

        // 遍历攻击范围内的所有碰撞体
        foreach (Collider other in targets)
        {
            // 获取玩家血量组件
            MyPlayerHealth health =
                other.GetComponentInParent<MyPlayerHealth>();

            // 跳过无效玩家和死亡玩家
            if (health == null || health.IsPlayerDead) continue;

            // 防止同一玩家拥有多个碰撞体导致重复扣血
            if (attackedPlayers.Add(health))
            {
                health.TakeDamage(damage);
            }
        }

        // 本次是否攻击了至少一名玩家
        return attackedPlayers.Count > 0;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!CanAttack()) return;

        if (other.GetComponentInParent<MyPlayerHealth>() != null)
        {
            targets.Add(other);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        targets.Remove(other);
    }
}
