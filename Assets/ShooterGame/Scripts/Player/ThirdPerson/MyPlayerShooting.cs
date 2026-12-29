using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MyPlayerShooting : MonoBehaviour
{
    [Header("武器数据表：拖入 Assets/Config/Weapon 下的配置")]
    public WeaponConfig weapon;

    /// <summary>武器配置，供数据面板读取</summary>
    public WeaponConfig Weapon => weapon;

    // 运行时数值，初值来自 weapon（没配时用这里的默认值）
    private int damage = 25;
    private float propForce = 5f;
    private float timeBetweenBullets = 0.15f;
    private float critRate = 0.2f;          // 暴击率
    private float critMultiplier = 2f;      // 暴击伤害倍率

    private float time = 0f;
    private float flashDuration = 0.05f;
    private AudioSource gunAudio;
    private Light gunLight;
    private LineRenderer gunLine;
    private ParticleSystem gunParticle;
    private PlayerMovement playerMovement;
    // 当前角色的网络管理组件
    private PlayerNetworkSetup networkSetup;

    //开枪发射射线的变量
    private Ray shootRay;           //定义射线
    private RaycastHit shootHit;    //定义射线碰到的物体
    private int shootMask;          //定义可以与射线相撞的图层

    void Awake()
    {
        gunAudio = GetComponent<AudioSource>();
        gunLight = GetComponent<Light>();
        gunLine = GetComponent<LineRenderer>();
        gunParticle = GetComponent<ParticleSystem>();
        playerMovement = GetComponentInParent<PlayerMovement>();
        networkSetup = GetComponentInParent<PlayerNetworkSetup>();
        //获取射线检测的图层
        shootMask = LayerMask.GetMask("Shootable");

        ApplyWeaponConfig(weapon);
    }

    public void ApplyWeaponConfig(WeaponConfig runtimeWeapon)
    {
        weapon = runtimeWeapon;
        // 射击数值来自数据表；没配时用默认值，避免直接报错
        if (weapon != null)
        {
            damage = weapon.damage;
            propForce = weapon.propForce;
            timeBetweenBullets = weapon.fireInterval;
            critRate = weapon.critRate;
            critMultiplier = weapon.critMultiplier;
        }
        else
        {
            Debug.LogWarning("[MyPlayerShooting] 没有配置 WeaponConfig，使用默认射击数值");
        }
    }

    void Update()
    {
        if (GameOverWatcher.HasResult || GameRoot.IsModalPanelOpen) return; // 模态面板打开时不射击（数据面板不挡）
        //设置子弹的间隔时间
        time = time += Time.deltaTime;
        //开火键
        if (Input.GetButton("Fire1") && time >= timeBetweenBullets)
        {
            Shoot();    //射击

        }
    }
    void Shoot()
    {
        //重置子弹间隔的计算
        time = 0f;
        // 射击特效与声音
        PlayShootEffects();

        //脚本挂在枪口节点上，transform.position 即枪口位置
        Vector3 muzzle = transform.position;
        //射线从碰撞体内部出发会漏检：先从身体向枪口补检，被挡住就把开火点拉回障碍物外侧
        Vector3 body = playerMovement.transform.position + Vector3.up * 0.5f;
        Vector3 toMuzzle = muzzle - body;
        if (Physics.Raycast(body, toMuzzle.normalized, out RaycastHit muzzleBlock, toMuzzle.magnitude, shootMask))
        {
            muzzle = muzzleBlock.point - toMuzzle.normalized * 0.01f;
        }
        shootRay.origin = muzzle;
        // PlayerMovement.Turning() 负责角色转向，先用相机射线找出鼠标指着的3D点（数学平面求交，不依赖地板碰撞体）
        // 子弹始终沿 GunBarrelEnd 的局部 Z 轴正向射出，避免鼠标靠近身体时反向射击。
        shootRay.direction = transform.forward;
        gunLine.SetPosition(0, muzzle);

        if (Physics.Raycast(shootRay, out shootHit, 100, shootMask))    //检测射线是否命中碰撞体
        {
            gunLine.SetPosition(1, shootHit.point);     //截断射线
            if (shootHit.collider.gameObject.tag == "Enemy")
            {
                //暴击判定：按配置的暴击率随机，暴击时伤害乘以倍率
                bool isCrit = UnityEngine.Random.value < critRate;
                int finalDamage = isCrit ? Mathf.RoundToInt(damage * critMultiplier) : damage;

                // 单机模式下的扣血
                MyEnemyHealth enemyHealth = shootHit.collider.GetComponent<MyEnemyHealth>();
                if (networkSetup == null || !networkSetup.IsSpawned)
                {
                    enemyHealth.TakeDamage(finalDamage, shootHit, isCrit);
                }
            }
            else
            {
                ToyRoomSound.Current?.Impact(shootHit);
                //推动场景道具
                Rigidbody propRb = shootHit.collider.attachedRigidbody;
                if (propRb != null && !propRb.isKinematic)
                {
                    propRb.AddForceAtPosition(shootRay.direction * propForce, shootHit.point, ForceMode.Impulse);
                }
            }
        }
        else
        {
            gunLine.SetPosition(1, shootRay.origin + shootRay.direction * 100);
        }
        // 由角色拥有者向服务器发送射击信息
        if (networkSetup != null && networkSetup.IsSpawned && networkSetup.IsOwner)
        {
            networkSetup.ShootServerRpc(
                gunLine.GetPosition(0),
                gunLine.GetPosition(1)
            );
        }
    }
    IEnumerator GunFlash()
    {
        gunLight.enabled = true;
        gunLine.enabled = true;
        yield return new WaitForSeconds(flashDuration);
        gunLight.enabled = false;
        gunLine.enabled = false;
    }
    void PlayShootEffects(bool remote = false)
    {
        if (ToyRoomSound.Current) ToyRoomSound.Current.Shoot(transform.position, remote);
        else if (gunAudio != null) gunAudio.Play();
        StartCoroutine(GunFlash());
        gunParticle.Play();
    }

    // 根据网络传来的弹道起点和终点，播放远端玩家的射击特效
    public void PlayRemoteShootEffects(Vector3 start, Vector3 end)
    {
        // 设置弹道起点和终点
        gunLine.SetPosition(0, start);
        gunLine.SetPosition(1, end);

        // 播放枪声、枪口闪光和粒子特效
        PlayShootEffects(true);
    }
    // 由服务器检测命中并计算伤害
    public void ApplyServerDamage(Vector3 start, Vector3 end)
    {
        if (networkSetup == null || !networkSetup.IsServer) return;

        // 计算射击方向
        Vector3 direction = (end - start).normalized;

        // 服务器重新检测射线
        if (Physics.Raycast(start, direction, out RaycastHit hit, 100f, shootMask))
        {
            if (hit.collider.TryGetComponent<MyEnemyHealth>(out var enemyHealth))
            {
                // 服务器计算暴击和最终伤害
                bool isCrit = UnityEngine.Random.value < critRate;
                int finalDamage = isCrit ? Mathf.RoundToInt(damage * critMultiplier) : damage;

                // 单机模式直接扣血，联机模式交给服务器处理
                // 联机模式由服务器执行扣血
                enemyHealth.TakeDamage(finalDamage, hit, isCrit, networkSetup.ScoreKeeper);
            }
        }
    }
}
