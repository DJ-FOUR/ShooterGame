using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;

public class MyPlayerHealth : NetworkBehaviour
{
    [Header("数据表：拖入 Assets/Config/Player 下的玩家配置")]
    public PlayerConfig config;

    public AudioClip PlayerDeathClip;
    public bool IsPlayerDead { get; private set; }

    public Text PlayerHealthUI;
    public Image DamageImage;
    public Color FlashColor = new(1f, 0f, 0f, 1);
    public float FlashTime = 0.1f;
    public Slider Slider;

    private float playerCurrentHealth;
    private float maxHealth = 100f;
    private float invincibleTime;   // 受击后的无敌时长（来自 PlayerConfig）
    private float invincibleTimer;  // 剩余无敌时间，>0 时免疫伤害

    // 供数据面板等外部读取
    public float CurrentHealth => playerCurrentHealth;
    public float MaxHealth => maxHealth;
    private AudioSource playerAudio;
    private Animator anim;
    private MyPlayerShooting playerShooting;
    private PlayerMovement playerMovement;
    // 网络血量：所有客户端可读，只有服务器可写
    private NetworkVariable<float> networkHealth = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    // 供同物体上的 PlayerMovement 读取同一份配置（中心提供者）
    public PlayerConfig Config { get { return config; } }

    void Awake()
    {
        // 血量来自数据表；没配时退回 100
        maxHealth = (config != null) ? config.maxHealth : 100f;
        playerCurrentHealth = maxHealth;

        // 无敌时间来自数据表；没配时 0（不无敌）
        invincibleTime = (config != null) ? config.invincibleTime : 0f;

        // 血条上限跟着配置走（预制体里这些 UI 引用为空，做空判断）
        if (Slider != null) Slider.maxValue = maxHealth;
        if (PlayerHealthUI != null) PlayerHealthUI.text = Mathf.CeilToInt(playerCurrentHealth).ToString();

        playerAudio = GetComponent<AudioSource>();
        anim = GetComponent<Animator>();
        playerShooting = GetComponentInChildren<MyPlayerShooting>();
        playerMovement = GetComponent<PlayerMovement>();
    }

    /// <summary>
    /// 运行时由 GameManager 只对本地 Owner 调用：把场景里的 UI 引用绑定到玩家身上。
    /// 远端玩家副本不绑定 UI，也不应写本地 HUD；它的 HUD 字段保持为空。
    /// 绑定后要把血条上限和初始血量补刷新一次。
    /// </summary>
    public void BindUI(Text healthText, Image damageImage, Slider healthSlider)
    {
        PlayerHealthUI = healthText;
        DamageImage = damageImage;
        Slider = healthSlider;

        if (Slider != null)
        {
            Slider.maxValue = maxHealth;
            Slider.value = playerCurrentHealth;
        }

        if (PlayerHealthUI != null)
            PlayerHealthUI.text = Mathf.CeilToInt(playerCurrentHealth).ToString();
    }
    // 联机天赋在大厅锁定。只有服务器初始化满血，后来加入的客户端保留同步到的实际血量。
    public void ApplyNetworkConfig(PlayerConfig runtimeConfig)
    {
        config = runtimeConfig;
        maxHealth = config.maxHealth;
        invincibleTime = config.invincibleTime;
        if (IsServer) networkHealth.Value = maxHealth;
        if (Slider != null) Slider.maxValue = maxHealth;
        UpdateHealthUI();
    }

    void Update()
    {
        // 无敌时间倒计时
        if (invincibleTimer > 0f) invincibleTimer -= Time.deltaTime;
    }
    // 受伤
    public void TakeDamage(float amount)
    {
        // 联机时只有服务器可以扣血
        if (IsSpawned && !IsServer) return;

        if (IsPlayerDead) return;
        if (invincibleTimer > 0f) return;
        if (amount <= 0f) return;

        // 开始无敌计时
        invincibleTimer = invincibleTime;

        // 计算扣血后的血量，最低为0
        float newHealth = Mathf.Max(0f, playerCurrentHealth - amount);

        if (IsSpawned)
        {
            // 联机：服务器修改网络血量
            networkHealth.Value = newHealth;
        }
        else
        {
            // 单机：直接处理血量变化
            ApplyHealthChange(playerCurrentHealth, newHealth);
        }
    }
    // 死亡
    private void Death()
    {
        //声音
        if (playerAudio != null)
        {
            playerAudio.volume = !IsSpawned || IsOwner ? .86f : .35f;
            playerAudio.clip = PlayerDeathClip;
            playerAudio.Play();
        }
        //动画
        if (anim != null) anim.SetTrigger("Death");
        //暂停移动和射击组件；远端副本没有绑定 UI，但组件引用仍可能是空，做好保护
        if (playerShooting != null) playerShooting.enabled = false;
        if (playerMovement != null) playerMovement.enabled = false;

    }
    IEnumerator DamageColor()
    {
        if (DamageImage == null) yield break;

        DamageImage.color = FlashColor;
        yield return new WaitForSeconds(FlashTime);

        // 闪屏期间若切换了场景导致 UI 销毁，也安全结束
        while (DamageImage != null && DamageImage.color.a > 0.01f)
        {
            DamageImage.color = Color.Lerp(DamageImage.color, Color.clear, 5f * Time.deltaTime);
            yield return null;
        }
        if (DamageImage != null) DamageImage.color = Color.clear;   // 兜底精确归零
    }
    // 玩家网络对象生成时初始化处理
    public override void OnNetworkSpawn()
    {
        // 服务器初始化血量
        if (IsServer)
        {
            networkHealth.Value = maxHealth;
        }
        // 获取初始网络血量
        playerCurrentHealth = networkHealth.Value;
        IsPlayerDead = playerCurrentHealth <= 0f;
        // 监听网络血量变化
        networkHealth.OnValueChanged += OnHealthChanged;
        UpdateHealthUI();
    }

    // 玩家网络对象移除时
    public override void OnNetworkDespawn()
    {
        // 取消监听
        networkHealth.OnValueChanged -= OnHealthChanged;
    }

    // 网络血量发生变化时自动调用
    private void OnHealthChanged(float oldHealth, float newHealth)
    {
        ApplyHealthChange(oldHealth, newHealth);
    }
    // 统一处理单机和联机血量变化
    private void ApplyHealthChange(float oldHealth, float newHealth)
    {
        // 更新本地血量
        playerCurrentHealth = newHealth;

        // 只有受到伤害时才播放受击反馈
        if (newHealth < oldHealth)
        {
            // 只有单机或本地玩家闪红屏
            if ((!IsSpawned || IsOwner) && DamageImage != null)
            {
                StartCoroutine(DamageColor());
            }
            // 判断死亡
            if (newHealth <= 0f && !IsPlayerDead)
            {
                IsPlayerDead = true;
                Death();
            }
            else if (newHealth > 0f && playerAudio != null && !GameOverWatcher.HasResult)
            {
                playerAudio.volume = !IsSpawned || IsOwner ? 1f : .4f;
                playerAudio.Play();
            }
        }

        UpdateHealthUI();
    }
    // 更新本地玩家血量UI
    private void UpdateHealthUI()
    {
        // 远端玩家不更新本地HUD
        if (IsSpawned && !IsOwner) return;

        if (PlayerHealthUI != null)
        {
            PlayerHealthUI.text =
                Mathf.CeilToInt(playerCurrentHealth).ToString();
        }

        if (Slider != null)
        {
            Slider.value = playerCurrentHealth;
        }
    }
    // 接收死亡动画结束事件
    public void RestartLevel()
    {
        // 联机模式下，由服务器统一管理游戏结算
        // 暂时不执行任何操作
    }
}
