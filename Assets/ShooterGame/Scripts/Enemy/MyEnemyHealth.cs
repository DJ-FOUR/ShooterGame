using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using Unity.Netcode;

public class MyEnemyHealth : NetworkBehaviour
{
    public EnemyConfig config;

    public AudioClip DeathClip;
    [SerializeField, Range(0f, 1f)] private float deathVolume = 1f;
    private float hurtVolume;
    private bool playedApproach;
    public ParticleSystem deathParticle;

    private AudioSource enemyAudioSource;
    private ParticleSystem enemyParticles;
    private Animator enemyAnimator;
    private MyEnemyMovement deathMovement;
    private CapsuleCollider enemyColider;
    private bool IsDead = false;
    private bool IsSinking = false;
    private int startingHealth;      // 运行时血量，初值来自 config

    // 网络血量：所有客户端可读，只有服务器可写
    private NetworkVariable<int> networkHealth = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    // 受击闪烁
    private SkinnedMeshRenderer body;
    private Color originalEmission;
    private float flashTimer = 0.1f;

    // 让同物体上的攻击/移动组件也能拿到同一份配置
    public EnemyConfig Config { get { return config; } }

    void Awake()
    {
        enemyAudioSource = GetComponent<AudioSource>();
        hurtVolume = enemyAudioSource.volume;
        enemyParticles = GetComponentInChildren<ParticleSystem>();
        body = GetComponentInChildren<SkinnedMeshRenderer>();
        originalEmission = body.material.GetColor("_EmissionColor");
        enemyAnimator = GetComponentInChildren<Animator>();
        deathMovement = GetComponentInChildren<MyEnemyMovement>();
        enemyColider = GetComponent<CapsuleCollider>();

        // 从数据表读取初始血量；没拖配置时退回 100，避免游戏直接崩
        if (config != null)
        {
            startingHealth = Mathf.RoundToInt(config.maxHealth);
        }
        else
        {
            startingHealth = 100;
            Debug.LogWarning("[MyEnemyHealth] 没有配置 EnemyConfig，使用默认血量 100：" + name);
        }
    }
    // 当前网络对象生成时，由服务器初始化网络血量
    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            networkHealth.Value = startingHealth;
        }
    }
    // Update is called once per frame
    void Update()
    {
        if (!IsDead && !playedApproach && Time.timeScale > 0f && ToyRoomSound.Current)
            playedApproach = ToyRoomSound.Current.Approach(transform.position);

        if (IsSinking)
        {
            transform.Translate(-transform.up * Time.deltaTime);
        }
    }
    // 受伤
    public void TakeDamage(int amount, RaycastHit hit, bool isCrit = false, MyPlayerScores attacker = null)
    {
        if (IsDead) return;
        // IsSpawned判断当前对象是否执行过网络生成
        // 联机模式下，普通客户端不能直接扣血
        if (IsSpawned && !IsServer) return;

        // 联机模式扣除网络血量，单机模式扣除本地血量
        if (IsSpawned)
        {
            networkHealth.Value = Mathf.Max(0, networkHealth.Value - amount);
        }
        else
        {
            startingHealth = Mathf.Max(0, startingHealth - amount);
        }
        // 播放受击特效
        PlayHitEffects(hit.point, amount, isCrit);
        // 通知其他客户端播放受击特效
        if (IsSpawned && IsServer)
        {
            PlayHitEffectsClientRpc(hit.point, amount, isCrit);
        }
        // 判断死亡
        if (CurrentHealth() <= 0)
        {
            IsDead = true;
            Death(attacker);
        }
        // 受击减速
        deathMovement.Slow();
    }
    // 播放敌人的受击特效
    private void PlayHitEffects(Vector3 hitPoint, int amount, bool isCrit)
    {
        // 伤害跳字
        GameEvents.RaiseDamageDealt(hitPoint + Vector3.up * 0.6f, amount, isCrit);

        // 播放受击音效
        PlayVoice(false, isCrit);

        // 播放粒子特效
        enemyParticles.transform.position = hitPoint;
        enemyParticles.Play();

        // 受击闪烁
        StartCoroutine(HitFlash());
    }
    private void PlayVoice(bool death, bool crit = false)
    {
        if (death) enemyAudioSource.clip = DeathClip;
        float volume = death ? deathVolume : hurtVolume;
        if (ToyRoomSound.Current) ToyRoomSound.Current.EnemyVoice(enemyAudioSource, volume, death, crit);
        else enemyAudioSource.Play();
    }

    // 敌人死亡
    private void Death(MyPlayerScores killer)
    {
        //取消敌人寻路
        deathMovement.enabled = false;
        deathMovement.StopAgent();
        //取消敌人的碰撞
        enemyColider.enabled = false;
        //取消子弹的碰撞
        gameObject.layer = 0;
        //减少系统开销
        GetComponent<Rigidbody>().isKinematic = true;
        //播放敌人死亡动画
        enemyAnimator.SetTrigger("Death");
        //播放敌人死亡音效
        PlayVoice(true);
        //播放死亡粒子特效
        deathParticle.Play();
        //得分来自数据表
        int points = config != null ? config.score : 10;
        if (!IsSpawned)
            MyPlayerScores.Scores += points;
        else if (killer != null)
            killer.AddScore(points);
        // 通知其他客户端播放死亡粒子特效
        if (IsSpawned && IsServer) PlayDeathEffectsClientRpc();
    }
    IEnumerator HitFlash()
    {
        body.material.SetColor("_EmissionColor", new Color(4f, 4f, 4f, 1f));
        yield return new WaitForSeconds(flashTimer);
        body.material.SetColor("_EmissionColor", originalEmission);
    }
    // 根据当前模式返回对应的血量
    public int CurrentHealth()
    {
        return IsSpawned ? networkHealth.Value : startingHealth;
    }
    // 敌人死后下沉并销魂
    public void StartSinking()
    {
        // 联机时只有服务器控制下沉
        if (IsSpawned && !IsServer) return;

        IsSinking = true;

        if (IsSpawned)
        {
            StartCoroutine(DespawnAfterDelay());
        }
        else
        {
            // 单机模式
            Destroy(gameObject, 1f);
        }
    }
    // 服务器通知所有客户端移除敌人
    private IEnumerator DespawnAfterDelay()
    {
        yield return new WaitForSeconds(1f);

        if (IsSpawned && IsServer)
        {
            // 服务器统一消除网络对象
            NetworkObject.Despawn();
        }
    }
    // 服务器通知客户端播放敌人死亡特效
    [ClientRpc]
    private void PlayDeathEffectsClientRpc()
    {
        // Host 已经执行过，避免重复播放
        if (IsServer) return;
        // 标记敌人死亡
        IsDead = true;
        // 禁用敌人碰撞
        enemyColider.enabled = false;
        gameObject.layer = 0;

        // 禁用刚体物理模拟
        GetComponent<Rigidbody>().isKinematic = true;

        // 播放死亡音效
        PlayVoice(true);

        // 播放死亡粒子特效
        deathParticle.Play();
    }
    // 服务器通知所有客户端播放敌人受击特效
    [ClientRpc]
    private void PlayHitEffectsClientRpc(Vector3 hitPoint, int amount, bool isCrit)
    {
        // Host 已经播放过，避免重复播放
        if (IsServer) return;

        // 播放受击特效
        PlayHitEffects(hitPoint, amount, isCrit);
    }
}
