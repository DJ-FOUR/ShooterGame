using UnityEngine;

/// <summary>
/// 第一人称射击：射线永远从屏幕中心（准星）发出。
/// 只在第一人称模式启用，由 ViewModeController 负责开关。
///
/// 和第三人称的区别：
///   - 第三人称从“鼠标指到的地面点”反推方向；
///   - 第一人称直接 Camera.ScreenPointToRay(屏幕中心)，准星指哪打哪。
///
/// 枪口特效（曳光、枪口灯、枪声、枪口火焰）由美术在 WeaponRoot/Muzzle 上手工摆好，
/// 本脚本只负责开关，不再运行时 AddComponent，参数直接在 Inspector 里调。
/// </summary>
[DisallowMultipleComponent]
public class FirstPersonShooting : MonoBehaviour
{
    [Header("武器数据")]
    [Tooltip("留空则复用 MyPlayerShooting 上的 WeaponConfig")]
    public WeaponConfig weapon;

    [Tooltip("射线最远距离")]
    public float range = 100f;

    [Header("表现")]
    [Tooltip("开火时曳光/枪口灯的显示时长（秒）")]
    public float flashDuration = 0.05f;

    [Header("后坐力")]
    [Tooltip("每发的垂直上抬角度（视角真的会往上走，需要自己压枪）")]
    public float recoilPitch = 0.8f;

    [Tooltip("每发的随机水平偏移角度")]
    public float recoilYawRandom = 0.25f;

    [Tooltip("枪身后退距离（米）")]
    public float weaponKickDistance = 0.03f;

    [Tooltip("枪身上抬角度")]
    public float weaponKickAngle = 4f;

    [Tooltip("枪身回到原位的时间（秒）")]
    public float weaponKickRecover = 0.1f;

    [Header("枪口特效（拖 WeaponRoot/Muzzle 上的现成组件）")]
    [Tooltip("枪口位置，曳光的起点")]
    public Transform muzzle;

    [Tooltip("Muzzle 上的 LineRenderer，画曳光")]
    public LineRenderer tracer;

    [Tooltip("Muzzle 上的 Light，开火时点亮")]
    public Light muzzleLight;

    [Tooltip("Muzzle 上的 AudioSource，播放枪声")]
    public AudioSource gunAudio;

    [Tooltip("Muzzle 下的 ParticleSystem，开火时 Play")]
    public ParticleSystem muzzleFlash;

    [Header("命中特效")]
    [Tooltip("命中墙体/道具时在命中点生成的粒子（敌人自己会播受击粒子）")]
    public ParticleSystem hitEffect;

    [Tooltip("命中特效自动销毁时间（秒）")]
    public float hitEffectLifetime = 2f;

    [Header("引用")]
    [Tooltip("由 ViewModeController.BindPlayer 传入当前 MainScene 的 Main Camera")]
    public Transform viewCamera;

    private Camera cam;
    private MyPlayerHealth health;
    private ViewModeController viewMode;

    private float damage = 25f;
    private float fireInterval = 0.15f;
    private float critRate = 0.2f;
    private float critMultiplier = 2f;
    private float propForce = 5f;

    private float fireTimer;
    private float nextServerShot;
    private ViewModeController serverView;
    private float flashTimer;
    private int shootMask;
    private PlayerNetworkSetup networkSetup;
    private MyPlayerShooting thirdPersonShooting;

    private Transform weaponRoot;
    private Vector3 weaponBaseLocalPosition;
    private Quaternion weaponBaseLocalRotation;
    private float weaponKick;
    private float lightIntensity;
    private float tracerWidth;

    // 只供本地准星读取，空枪也有开火反馈。
    public float LastShotTime { get; private set; } = float.NegativeInfinity;

    private void Awake()
    {
        health = GetComponent<MyPlayerHealth>();
        networkSetup = GetComponent<PlayerNetworkSetup>();
        thirdPersonShooting = GetComponentInChildren<MyPlayerShooting>(true);
        ResolveWeaponConfig();
        ApplyWeaponConfig();

        shootMask = LayerMask.GetMask("Shootable");

        // 相机、枪口、武器根节点不在 Awake 里找：
        // 联机玩家此时可能还在 Lobby，那里的 Camera.main 切场景后会被销毁。
        // 等 ViewModeController.BindPlayer() 调用 BindViewCamera() 再绑定 MainScene 的相机。
    }

    /// <summary>
    /// 由 ViewModeController.BindPlayer() 调用。
    /// 把第一人称射线、后坐力视角、枪口特效和武器根节点重新绑定到当前 Main Camera。
    /// </summary>
    public void BindViewCamera(Transform cameraTransform)
    {
        viewCamera = cameraTransform;

        cam = null;
        viewMode = null;
        weaponRoot = null;
        weaponKick = 0f;

        if (viewCamera == null)
        {
            Debug.LogWarning("[FirstPersonShooting] 没有可绑定的第一人称相机，射击暂不可用", this);
            return;
        }

        // 必须用绑定进来的相机，而不是已经销毁的旧 Camera.main
        cam = viewCamera.GetComponent<Camera>();
        viewMode = viewCamera.GetComponent<ViewModeController>();

        CacheWeaponRoot();
        ResolveMuzzleReferences();
        if (muzzleLight != null) lightIntensity = muzzleLight.intensity;
        if (tracer != null) tracerWidth = tracer.widthMultiplier;

        if (muzzle == null || tracer == null || muzzleLight == null ||
            gunAudio == null || muzzleFlash == null)
        {
            Debug.LogWarning(
                "[FirstPersonShooting] 绑定 MainScene 相机后仍缺少枪口特效引用，" +
                "请检查 WeaponRoot/Muzzle 上的 LineRenderer / Light / AudioSource / ParticleSystem",
                this);
        }
    }

    /// <summary>
    /// 枪口特效挂在场景的 Main Camera/WeaponRoot/Muzzle 下（不在玩家预制体里），
    /// 从预制体生成玩家时这些序列化引用是空的，这里按层级自动补全。
    /// Inspector 里已经指定的引用保持不动。
    /// </summary>
    private void ResolveMuzzleReferences()
    {
        if (viewCamera == null) return;
        if (muzzle != null && tracer != null && muzzleLight != null && gunAudio != null && muzzleFlash != null)
            return;

        Transform weaponRoot = viewCamera.Find("WeaponRoot");
        if (weaponRoot == null) return;

        Transform muzzleTransform = weaponRoot.Find("Muzzle");
        if (muzzleTransform == null) return;

        if (muzzle == null) muzzle = muzzleTransform;
        if (tracer == null) tracer = muzzleTransform.GetComponent<LineRenderer>();
        if (muzzleLight == null) muzzleLight = muzzleTransform.GetComponent<Light>();
        if (gunAudio == null) gunAudio = muzzleTransform.GetComponent<AudioSource>();
        if (muzzleFlash == null)
        {
            Transform gunParticles = muzzleTransform.Find("GunParticles");
            if (gunParticles != null) muzzleFlash = gunParticles.GetComponent<ParticleSystem>();
        }
    }

    private void Update()
    {
        UpdateFlash(Time.unscaledDeltaTime);
        UpdateWeaponKick(Time.unscaledDeltaTime);

        if (IsBlocked()) return;

        fireTimer += Time.deltaTime;
        if (Input.GetButton("Fire1") && fireTimer >= fireInterval)
            Fire();
    }

    // 单机和服务器使用同一套武器配置结算伤害。
    private bool DamageEnemy(RaycastHit hit, out bool isCrit)
    {
        isCrit = false;
        if (!hit.collider.TryGetComponent<MyEnemyHealth>(out var enemy) ||
            enemy.CurrentHealth() <= 0) return false;

        isCrit = Random.value < critRate;
        int amount = Mathf.RoundToInt(isCrit ? damage * critMultiplier : damage);
        enemy.TakeDamage(amount, hit, isCrit, networkSetup != null ? networkSetup.ScoreKeeper : null);
        return true;
    }

    // 服务器按射手的位置重建准星射线，不依赖房主当前的相机视角。
    public bool TryFireOnServer(Vector3 direction, out Vector3 end, out bool hitEnemy, out bool isCrit)
    {
        end = default;
        hitEnemy = isCrit = false;
        if (networkSetup == null || !networkSetup.IsServer || health.IsPlayerDead ||
            !(direction.sqrMagnitude > 0.99f && direction.sqrMagnitude < 1.01f)) return false;

        if (serverView == null) serverView = FindObjectOfType<ViewModeController>(true);
        if (serverView == null) return false;

        // 允许少量到包抖动，同时按武器射速累计下一次开火时间。
        float now = Time.time;
        if (now + fireInterval * 0.25f < nextServerShot) return false;
        nextServerShot = Mathf.Max(now, nextServerShot) + fireInterval;

        direction.Normalize();
        Vector3 eye = transform.position + Vector3.up * serverView.eyeHeight;
        end = eye + direction * range;
        if (Physics.Raycast(eye, direction, out RaycastHit hit, range, shootMask))
        {
            end = hit.point;
            if (hit.collider.CompareTag("Enemy"))
                hitEnemy = DamageEnemy(hit, out isCrit);
        }
        return true;
    }

    /// <summary>核心：从屏幕中心打一条射线</summary>
    private void Fire()
    {
        fireTimer = 0f;
        if (cam == null) return;
        bool online = networkSetup != null && networkSetup.IsSpawned;
        if (online && !networkSetup.IsOwner) return;

        Vector3 screenCenter = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
        Ray ray = cam.ScreenPointToRay(screenCenter);

        Vector3 hitPoint = ray.origin + ray.direction * range;
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, range, shootMask))
        {
            hitPoint = hit.point;

            if (hit.collider.CompareTag("Enemy"))
            {
                // 敌人自己会在 TakeDamage 里播放受击粒子，这里不要重复生成
                if (!online && DamageEnemy(hit, out bool isCrit))
                {
                    // 命中确认：准星反馈订阅这个事件，不参与伤害结算
                    GameEvents.RaiseHitConfirmed(isCrit);
                }
            }
            else
            {
                // 墙体/道具没有自带特效，这里生成
                ToyRoomSound.Current?.Impact(hit);
                SpawnHitEffect(hit);

                // 推动场景道具
                Rigidbody propRb = hit.collider.attachedRigidbody;
                if (propRb != null && !propRb.isKinematic)
                    propRb.AddForceAtPosition(ray.direction * propForce, hit.point, ForceMode.Impulse);
            }
        }

        ApplyRecoil();
        if (muzzleFlash != null) muzzleFlash.Play();

        ShowMuzzleEffects(hitPoint);

        // 联机只上报准星方向，命中结果由服务器返回。
        if (online) networkSetup.FirstPersonShotServerRpc(ray.direction);
    }

    /// <summary>视角上抬 + 枪身回弹</summary>
    private void ApplyRecoil()
    {
        if (viewMode != null)
        {
            float horizontal = Random.Range(-recoilYawRandom, recoilYawRandom);
            viewMode.AddRecoil(recoilPitch, horizontal);
        }

        weaponKick = 1f;
        ApplyWeaponPose(1f);
    }

    private void SpawnHitEffect(RaycastHit hit)
    {
        if (hitEffect == null) return;

        Quaternion rotation = hit.normal.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(hit.normal)
            : Quaternion.identity;

        GameObject instance = Instantiate(hitEffect.gameObject, hit.point, rotation);
        Destroy(instance, hitEffectLifetime);
    }

    private void ShowMuzzleEffects(Vector3 hitPoint)
    {
        LastShotTime = Time.unscaledTime;
        if (tracer != null)
        {
            Vector3 start = muzzle != null ? muzzle.position : (cam != null ? cam.transform.position : hitPoint);
            tracer.SetPosition(0, start);
            tracer.SetPosition(1, hitPoint);
            tracer.enabled = true;
        }

        if (muzzleLight != null) muzzleLight.enabled = true;

        if (ToyRoomSound.Current) ToyRoomSound.Current.Shoot(transform.position, false);
        else if (gunAudio != null && gunAudio.clip != null) gunAudio.Play();

        flashTimer = flashDuration;
    }

    private void UpdateFlash(float deltaTime)
    {
        if (flashTimer <= 0f) return;

        flashTimer -= deltaTime;
        if (flashTimer > 0f)
        {
            float strength = flashTimer / flashDuration;
            if (muzzleLight != null) muzzleLight.intensity = lightIntensity * strength * strength;
            if (tracer != null)
            {
                tracer.widthMultiplier = tracerWidth * strength;
            }
            return;
        }

        ClearFlash();
    }

    private void ClearFlash()
    {
        flashTimer = 0f;

        if (tracer != null)
        {
            tracer.enabled = false;
            tracer.widthMultiplier = tracerWidth;
        }
        if (muzzleLight != null)
        {
            muzzleLight.enabled = false;
            muzzleLight.intensity = lightIntensity;
        }
    }

    private bool IsBlocked()
    {
        // 鼠标用于操作界面时，左键不触发第一人称射击。
        if (Cursor.lockState != CursorLockMode.Locked) return true;
        if (health != null && health.IsPlayerDead) return true;
        if (GameOverWatcher.HasResult || GameRoot.IsModalPanelOpen) return true;
        return false;
    }

    private void ResolveWeaponConfig()
    {
        if (weapon != null) return;

        if (thirdPersonShooting != null) weapon = thirdPersonShooting.Weapon;
    }

    private void ApplyWeaponConfig()
    {
        if (weapon == null)
        {
            Debug.LogWarning("[FirstPersonShooting] 没有 WeaponConfig，使用默认射击数值", this);
            return;
        }

        damage = weapon.damage;
        fireInterval = weapon.fireInterval;
        critRate = weapon.critRate;
        critMultiplier = weapon.critMultiplier;
        propForce = weapon.propForce;
    }

    /// <summary>记录枪身初始位姿，后坐力回弹要回到这里</summary>
    private void CacheWeaponRoot()
    {
        if (viewCamera == null) return;

        weaponRoot = viewCamera.Find("WeaponRoot");
        if (weaponRoot == null) return;

        weaponBaseLocalPosition = weaponRoot.localPosition;
        weaponBaseLocalRotation = weaponRoot.localRotation;
    }

    /// <summary>枪身后退 + 上抬，然后弹回原位</summary>
    private void UpdateWeaponKick(float deltaTime)
    {
        if (weaponRoot == null || weaponKick <= 0f) return;

        weaponKick = Mathf.Max(0f, weaponKick - deltaTime / Mathf.Max(0.01f, weaponKickRecover));

        // 快速卸力，回位前略向前送。只动枪模，不影响相机和弹道。
        float kick = weaponKick * weaponKick * (2.6f * weaponKick - 1.6f);
        ApplyWeaponPose(kick);
    }

    private void ApplyWeaponPose(float kick)
    {
        if (weaponRoot == null) return;

        Vector3 offset = (Vector3.back + Vector3.up * 0.3f) * (weaponKickDistance * kick);
        weaponRoot.localPosition = weaponBaseLocalPosition + offset;
        weaponRoot.localRotation = weaponBaseLocalRotation
                                   * Quaternion.Euler(-weaponKickAngle * kick, 0f, -weaponKickAngle * 0.22f * kick);
    }

    private void OnEnable() => Camera.onPreCull += AlignTracer;

    // 镜头在 LateUpdate 才完成转向。渲染前只校准枪口端，另一端保留开火时的命中点。
    private void AlignTracer(Camera renderingCamera)
    {
        if (renderingCamera == cam && flashTimer > 0f && tracer != null && muzzle != null)
            tracer.SetPosition(0, muzzle.position);
    }

    private void OnDisable()
    {
        Camera.onPreCull -= AlignTracer;
        if (flashTimer > 0f) ClearFlash();
        if (muzzleFlash != null) muzzleFlash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (weaponKick > 0f) ApplyWeaponPose(0f);
        weaponKick = 0f;
        LastShotTime = float.NegativeInfinity;
    }
}
