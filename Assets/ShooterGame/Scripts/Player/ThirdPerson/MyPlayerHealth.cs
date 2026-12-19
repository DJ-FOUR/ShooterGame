using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MyPlayerHealth : MonoBehaviour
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


    void Update()
    {
        // 无敌时间倒计时
        if (invincibleTimer > 0f) invincibleTimer -= Time.deltaTime;
    }

    public void TakeDamage(float amount)
    {
        if (IsPlayerDead) return;
        if (invincibleTimer > 0f) return;          // 无敌中，这次伤害被忽略

        //玩家扣血
        playerCurrentHealth -= amount;

        // 开始无敌计时（配置为 0 时不会触发）
        if (invincibleTime > 0f) invincibleTimer = invincibleTime;

        // 闪红屏用场景里的本地 HUD。远端副本或尚未绑定时 DamageImage 为空，
        // 跳过闪屏即可，不能启动会访问空引用的协程。
        if (DamageImage != null)
            StartCoroutine(DamageColor());

        if (playerCurrentHealth <= 0)
        {
            playerCurrentHealth = 0;
            IsPlayerDead = true;
            Death();
        }
        else
        {
            //声音
            if (playerAudio != null) playerAudio.Play();
        }

        //更新玩家血量UI
        if (PlayerHealthUI != null) PlayerHealthUI.text = Mathf.CeilToInt(playerCurrentHealth).ToString();
        if (Slider != null) Slider.value = playerCurrentHealth;
    }
    private void Death()
    {
        //声音
        if (playerAudio != null)
        {
            playerAudio.clip = PlayerDeathClip;
            playerAudio.Play();
        }
        //动画
        if (anim != null) anim.SetTrigger("Death");
        //暂停移动和射击组件；远端副本没有绑定 UI，但组件引用仍可能是空，做好保护
        if (playerShooting != null) playerShooting.enabled = false;
        if (playerMovement != null) playerMovement.enabled = false;

    }
    public void RestartLevel()
    {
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
}
