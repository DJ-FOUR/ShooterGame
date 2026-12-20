using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

public class MyEnemyAttack : MonoBehaviour
{
    // 数值来自同一物体上的 MyEnemyHealth.config
    private float damage;           //攻击伤害
    private float attackInterval;   //攻击间隔
    private float realTime;
    private bool playerInRange = false;     //玩家是否在扣血范围内
    private MyPlayerHealth myPlayerHealth;
    private GameObject player;      //找到玩家
    private Animator enemyIdleAnim;     //玩家死亡播放待机动画

    private void Awake()
    {
        player = GameObject.FindGameObjectWithTag("Player");    //通过标签找到玩家
        if (player != null) myPlayerHealth = player.GetComponent<MyPlayerHealth>();
        enemyIdleAnim = GetComponent<Animator>();

        // 从数据表读取攻击数值（数据表挂在 MyEnemyHealth 上，这里取同一份）
        MyEnemyHealth health = GetComponent<MyEnemyHealth>();
        EnemyConfig config = health != null ? health.Config : null;
        if (config != null)
        {
            damage = config.damage;
            attackInterval = config.attackInterval;
        }
        else
        {
            damage = 10f;
            attackInterval = 2.5f;
        }
        realTime = attackInterval;
    }

    // Update is called once per frame
    void Update()
    {
        if (GameRoot.IsLeaving) return;
        if (player == null)
        {
            playerInRange = false;
            player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;
            myPlayerHealth = player.GetComponent<MyPlayerHealth>();
        }
        realTime += Time.deltaTime;
        if (playerInRange && realTime >= attackInterval && !myPlayerHealth.IsPlayerDead)
        {
            Attack();
            realTime = 0f;
        }
        if (myPlayerHealth.IsPlayerDead)
        {
            enemyIdleAnim.SetTrigger("PlayerDead");
        }
    }
    private void FixedUpdate()
    {
        
    }

    private void Attack()
    {
        myPlayerHealth.TakeDamage(damage);
    }

    //玩家碰到触发器
    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.tag == "Player")
        {
            playerInRange = true;

        }
    }
    //玩家离开触发器
    private void OnTriggerExit(Collider other)
    {
        if (other.gameObject.tag == "Player")
        {
            playerInRange = false;
        }
    }

}
