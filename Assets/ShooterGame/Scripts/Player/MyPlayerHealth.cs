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
    private AudioSource playerAudio;
    private Animator anim;
    private MyPlayerShooting playerShooting;
    private PlayerMovement playerMovement;

    // 供同物体上的 PlayerMovement 读取同一份配置（中心提供者）
    public PlayerConfig Config { get { return config; } }

    void Awake()
    {
        // 血量来自数据表；没配时退回 100
        float maxHp = (config != null) ? config.maxHealth : 100f;
        playerCurrentHealth = maxHp;

        // 血条上限跟着配置走（预制体里这些 UI 引用为空，做空判断）
        if (Slider != null) Slider.maxValue = maxHp;
        if (PlayerHealthUI != null) PlayerHealthUI.text = Mathf.CeilToInt(playerCurrentHealth).ToString();

        playerAudio = GetComponent<AudioSource>();
        anim = GetComponent<Animator>();
        playerShooting = GetComponentInChildren<MyPlayerShooting>();
        playerMovement = GetComponent<PlayerMovement>();
    }


    void Update()
    {
    }
    public void TakeDamage(float amount)
    {
        if (IsPlayerDead == false)
        {
            //玩家扣血
            playerCurrentHealth -= amount;
            //闪红屏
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
                playerAudio.Play();
            }
            //更新玩家血量UI
            if (PlayerHealthUI != null) PlayerHealthUI.text = Mathf.CeilToInt(playerCurrentHealth).ToString();
            if (Slider != null) Slider.value = playerCurrentHealth;
        }


    }
    private void Death()
    {
        //声音
        playerAudio.clip = PlayerDeathClip;
        playerAudio.Play();
        //动画
        anim.SetTrigger("Death");
        //暂停移动和射击组件
        playerShooting.enabled = false;
        playerMovement.enabled = false;

    }
    public void RestartLevel()
    {
    }
IEnumerator DamageColor()
{
    DamageImage.color = FlashColor;
    yield return new WaitForSeconds(FlashTime);
    while (DamageImage.color.a > 0.01f)
    {
        DamageImage.color = Color.Lerp(DamageImage.color, Color.clear, 5f * Time.deltaTime);
        yield return null;
    }
    DamageImage.color = Color.clear;   // 兜底精确归零
}
}
