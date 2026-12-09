using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class MyEnemyHealth : MonoBehaviour
{
    public EnemyConfig config;

    public AudioClip DeathClip;
    public ParticleSystem deathParticle;

    private AudioSource enemyAudioSource;
    private ParticleSystem enemyParticles;
    private Animator enemyAnimator;
    private MyEnemyMovement deathMovement;
    private CapsuleCollider enemyColider;
    private bool IsDead = false;
    private bool IsSinking = false;
    private int startingHealth;      // 运行时血量，初值来自 config

    //受击闪烁
    private SkinnedMeshRenderer body;
    private Color originalEmission;
    private float flashTimer = 0.1f;

    // 让同物体上的攻击/移动组件也能拿到同一份配置
    public EnemyConfig Config { get { return config; } }

    void Awake()
    {
        enemyAudioSource = GetComponent<AudioSource>();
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

    // Update is called once per frame
    void Update()
    {
        if (IsSinking)
        {
            transform.Translate(-transform.up * Time.deltaTime);
        }
    }
    //受伤
    public void TakeDamage(int amount, RaycastHit hit, bool isCrit = false)
    {
        if (IsDead == false)
        {
            //血量扣除
            startingHealth -= amount;

            //伤害跳字：用命中点再抬高一点，避免压在模型表面
            GameEvents.RaiseDamageDealt(hit.point + Vector3.up * 0.6f, amount, isCrit);

            if (startingHealth <= 0)
            {
                startingHealth = 0;
                IsDead = true;
                Death();
            }
            //播放受击音效
            enemyAudioSource.Play();
            //播放粒子特效
            enemyParticles.transform.position = hit.point;
            enemyParticles.Play();
            //受击闪烁0.1秒
            StartCoroutine(HitFlash());
            //受击减速
            deathMovement.Slow();
        }

    }
    private void Death()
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
        enemyAudioSource.clip = DeathClip;
        enemyAudioSource.Play();
        //播放死亡粒子特效
        deathParticle.Play();
        //得分来自数据表
        MyPlayerScores.Scores += (config != null ? config.score : 10);
    }
    IEnumerator HitFlash()
    {
        body.material.SetColor("_EmissionColor", new Color(4f, 4f, 4f, 1f));
        yield return new WaitForSeconds(flashTimer);
        body.material.SetColor("_EmissionColor", originalEmission);
    }
    public int CurrentHealth()
    {
        return startingHealth;
    }
    
    public void StartSinking()
    {
        IsSinking = true;
        Destroy(gameObject, 1f);
    }
}
