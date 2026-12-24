using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;

public class MyEnemyMovement : MonoBehaviour
{
    private GameObject player;
    private NavMeshAgent nav;
    private float searchTimer;
    [Min(0.01f)] public float searchInterval = 0.5f;

    //击退
    private Vector3 knockbackDir;
    private float knockbackTimer;
    public float KnockbackSpeed = 6f;
    public float KnockbackDuration = 0.15f;

    //减速
    private float originalSpeed;
    private float slowTimer;
    public float SlowFactor = 0.4f;
    public float SlowDuration = 0.5f;

    void Awake()
    {
        nav = GetComponent<NavMeshAgent>();

        // 移速来自数据表；没配时沿用预制体上 NavMeshAgent.speed
        MyEnemyHealth health = GetComponent<MyEnemyHealth>();
        EnemyConfig config = health != null ? health.Config : null;
        originalSpeed = (config != null ? config.moveSpeed : nav.speed) * GameplaySettings.SpeedScale;
        nav.speed = originalSpeed;

        // 联机模式下，禁止普通客户端控制敌人移动
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.IsListening &&
            !NetworkManager.Singleton.IsServer)
        {
            nav.enabled = false;
            enabled = false;
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (GameRoot.IsLeaving) return;

        // 定时选择最近的存活玩家，原目标死亡或离开后也能继续追击。
        searchTimer -= Time.deltaTime;
        if (searchTimer <= 0f)
        {
            searchTimer = searchInterval;
            player = FindNearestPlayer();
        }

        // 没有目标时清除旧路线，保留下一次搜索。
        if (player == null)
        {
            if (nav.isOnNavMesh && nav.hasPath)
                nav.ResetPath();
            return;
        }
        //减速计时
        if (slowTimer > 0f)
        {
            slowTimer -= Time.deltaTime;
            if (slowTimer <= 0f)
                nav.speed = originalSpeed;
        }

        //击退期间不追人
        if (knockbackTimer > 0f)
        {
            knockbackTimer -= Time.deltaTime;
            nav.Move(knockbackDir * KnockbackSpeed * Time.deltaTime);
            return;
        }
        nav.SetDestination(player.transform.position);
    }
    // 查找距离敌人最近的存活玩家
    private GameObject FindNearestPlayer()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");

        GameObject nearestPlayer = null;
        float minDistance = float.MaxValue;

        foreach (GameObject target in players)
        {
            // 跳过死亡的玩家
            MyPlayerHealth health = target.GetComponent<MyPlayerHealth>();
            if (health == null || health.IsPlayerDead) continue;

            // 计算敌人与玩家的距离
            float distance = Vector3.Distance(
                transform.position, target.transform.position);

            // 记录距离最近的玩家
            if (distance < minDistance)
            {
                minDistance = distance;
                nearestPlayer = target;
            }
        }

        return nearestPlayer;
    }

    //受击时由 MyEnemyHealth 调用
    public void Knockback(Vector3 direction)
    {
        direction.y = 0f;
        knockbackDir = direction.normalized;
        knockbackTimer = KnockbackDuration;
    }
    //受击减速，由 MyEnemyHealth 调用
    public void Slow()
    {
        nav.speed = originalSpeed * SlowFactor;
        slowTimer = SlowDuration;
    }

    public void StopAgent()
    {
        nav.enabled = false;
    }
}
