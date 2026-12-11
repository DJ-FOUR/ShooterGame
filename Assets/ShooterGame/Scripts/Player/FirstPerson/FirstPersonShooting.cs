using UnityEngine;

/// <summary>
/// 第一人称射击：射线永远从屏幕中心（准星）发出。
/// 只在第一人称模式启用，由 ViewModeController 负责开关。
///
/// 和第三人称的区别：
///   - 第三人称从“鼠标指到的地面点”反推方向；
///   - 第一人称直接 Camera.ScreenPointToRay(屏幕中心)，准星指哪打哪。
///
/// 伤害/暴击/推箱子沿用 WeaponConfig 与 MyEnemyHealth，数值和第三人称完全一致。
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

    [Header("特效")]
    [Tooltip("枪口火焰粒子（Assets/ShooterGame/Prefabs/GunParticles.prefab）")]
    public ParticleSystem muzzleFlash;

    [Tooltip("命中特效粒子（Assets/ShooterGame/Prefabs/HitParticles.prefab）")]
    public ParticleSystem hitEffect;

    [Tooltip("命中特效自动销毁时间（秒）")]
    public float hitEffectLifetime = 2f;

    [Header("引用（留空自动查找）")]
    [Tooltip("留空则使用 Camera.main")]
    public Transform viewCamera;

    [Tooltip("留空则使用 相机/WeaponRoot/Muzzle，找不到就用 WeaponRoot 本身")]
    public Transform muzzle;

    private Camera cam;
    private MyPlayerHealth health;

    private float damage = 25f;
    private float fireInterval = 0.15f;
    private float critRate = 0.2f;
    private float critMultiplier = 2f;
    private float propForce = 5f;

    private float fireTimer;
    private float flashTimer;
    private int shootMask;

    private LineRenderer tracer;
    private Light muzzleLight;
    private AudioSource gunAudio;

    private ViewModeController viewMode;
    private Transform weaponRoot;
    private Vector3 weaponBaseLocalPosition;
    private Quaternion weaponBaseLocalRotation;
    private ParticleSystem muzzleFlashInstance;
    private float weaponKick;

    private void Awake()
    {
        health = GetComponent<MyPlayerHealth>();
        ResolveWeaponConfig();

        if (viewCamera == null && Camera.main != null)
            viewCamera = Camera.main.transform;
        cam = viewCamera != null ? viewCamera.GetComponent<Camera>() : null;

        if (weapon != null)
        {
            damage = weapon.damage;
            fireInterval = weapon.fireInterval;
            critRate = weapon.critRate;
            critMultiplier = weapon.critMultiplier;
            propForce = weapon.propForce;
        }
        else
        {
            Debug.LogWarning("[FirstPersonShooting] 没有 WeaponConfig，使用默认射击数值");
        }

        shootMask = LayerMask.GetMask("Shootable");

        ResolveMuzzle();
        BuildMuzzleEffects();
        CacheWeaponRoot();
        BuildMuzzleFlash();
    }

    private void Update()
    {
        UpdateFlash(Time.deltaTime);
        UpdateWeaponKick(Time.deltaTime);

        if (IsBlocked()) return;

        fireTimer += Time.deltaTime;
        if (Input.GetButton("Fire1") && fireTimer >= fireInterval)
            Fire();
    }

    /// <summary>核心：从屏幕中心打一条射线</summary>
    private void Fire()
    {
        fireTimer = 0f;

        if (cam == null) return;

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
                // 暴击判定与第三人称一致
                bool isCrit = Random.value < critRate;
                int finalDamage = isCrit ? Mathf.RoundToInt(damage * critMultiplier) : Mathf.RoundToInt(damage);

                MyEnemyHealth enemyHealth = hit.collider.GetComponent<MyEnemyHealth>();
                if (enemyHealth != null)
                    enemyHealth.TakeDamage(finalDamage, hit, isCrit);
            }
            else
            {
                // 墙体/道具没有自带特效，这里生成
                SpawnHitEffect(hit);

                // 推动场景道具
                Rigidbody propRb = hit.collider.attachedRigidbody;
                if (propRb != null && !propRb.isKinematic)
                    propRb.AddForceAtPosition(ray.direction * propForce, hit.point, ForceMode.Impulse);
            }
        }

        ApplyRecoil();
        if (muzzleFlashInstance != null) muzzleFlashInstance.Play();

        ShowMuzzleEffects(hitPoint);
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
        if (tracer != null)
        {
            Vector3 start = muzzle != null ? muzzle.position : (cam != null ? cam.transform.position : hitPoint);
            tracer.SetPosition(0, start);
            tracer.SetPosition(1, hitPoint);
            tracer.enabled = true;
        }

        if (muzzleLight != null)
        {
            muzzleLight.enabled = true;
            muzzleLight.intensity = 1.0f;
        }

        if (gunAudio != null && gunAudio.clip != null)
            gunAudio.Play();

        flashTimer = flashDuration;
    }

    private void UpdateFlash(float deltaTime)
    {
        if (flashTimer <= 0f) return;

        flashTimer -= deltaTime;
        if (flashTimer > 0f) return;

        if (tracer != null) tracer.enabled = false;
        if (muzzleLight != null)
        {
            muzzleLight.enabled = false;
            muzzleLight.intensity = 0f;
        }
    }

    private bool IsBlocked()
    {
        if (health != null && health.IsPlayerDead) return true;
        if (GameRoot.IsModalPanelOpen) return true;
        return false;
    }

    private void ResolveWeaponConfig()
    {
        if (weapon != null) return;

        MyPlayerShooting legacy = GetComponentInChildren<MyPlayerShooting>(true);
        if (legacy != null) weapon = legacy.Weapon;
    }

    private void ResolveMuzzle()
    {
        if (muzzle != null || viewCamera == null) return;

        Transform weaponRoot = viewCamera.Find("WeaponRoot");
        if (weaponRoot == null) return;

        Transform found = weaponRoot.Find("Muzzle");
        muzzle = found != null ? found : weaponRoot;
    }

    /// <summary>在枪口自动挂上曳光、枪口灯、音源（不需要手工拖引用）</summary>
    private void BuildMuzzleEffects()
    {
        if (muzzle == null) return;

        tracer = muzzle.GetComponent<LineRenderer>();
        if (tracer == null) tracer = muzzle.gameObject.AddComponent<LineRenderer>();

        Shader tracerShader = Shader.Find("Sprites/Default");
        tracer.useWorldSpace = true;
        tracer.positionCount = 2;
        tracer.startWidth = 0.02f;
        tracer.endWidth = 0.008f;
        tracer.numCapVertices = 2;
        tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tracer.receiveShadows = false;
        if (tracerShader != null) tracer.material = new Material(tracerShader);
        tracer.startColor = new Color(1f, 0.85f, 0.35f, 1f);
        tracer.endColor = new Color(1f, 0.55f, 0.1f, 0.5f);
        tracer.enabled = false;

        muzzleLight = muzzle.GetComponent<Light>();
        if (muzzleLight == null) muzzleLight = muzzle.gameObject.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.range = 3f;
        muzzleLight.color = new Color(1f, 0.8f, 0.4f);
        muzzleLight.intensity = 0f;
        muzzleLight.enabled = false;

        gunAudio = muzzle.GetComponent<AudioSource>();
        if (gunAudio == null) gunAudio = muzzle.gameObject.AddComponent<AudioSource>();
        gunAudio.playOnAwake = false;

        // 复用第三人称那把枪的枪声，避免另配资源
        if (gunAudio.clip == null)
        {
            MyPlayerShooting legacy = GetComponentInChildren<MyPlayerShooting>(true);
            if (legacy != null)
            {
                AudioSource legacyAudio = legacy.GetComponent<AudioSource>();
                if (legacyAudio != null) gunAudio.clip = legacyAudio.clip;
            }
        }
    }

    /// <summary>记录枪身初始位姿，后坐力回弹要回到这里</summary>
    private void CacheWeaponRoot()
    {
        if (viewMode == null && viewCamera != null)
            viewMode = viewCamera.GetComponent<ViewModeController>();

        if (viewCamera == null) return;

        weaponRoot = viewCamera.Find("WeaponRoot");
        if (weaponRoot == null) return;

        weaponBaseLocalPosition = weaponRoot.localPosition;
        weaponBaseLocalRotation = weaponRoot.localRotation;
    }

    /// <summary>枪口火焰只实例化一次，开火时 Play，避免每次开火都 Instantiate</summary>
    private void BuildMuzzleFlash()
    {
        if (muzzleFlash == null || muzzle == null) return;

        muzzleFlashInstance = Instantiate(muzzleFlash, muzzle, false);
        muzzleFlashInstance.transform.localPosition = Vector3.zero;
        muzzleFlashInstance.transform.localRotation = Quaternion.identity;
        muzzleFlashInstance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    /// <summary>枪身后退 + 上抬，然后弹回原位</summary>
    private void UpdateWeaponKick(float deltaTime)
    {
        if (weaponRoot == null || weaponKick <= 0f) return;

        weaponKick = Mathf.Max(0f, weaponKick - deltaTime / Mathf.Max(0.01f, weaponKickRecover));

        if (weaponKick <= 0f)
        {
            weaponRoot.localPosition = weaponBaseLocalPosition;
            weaponRoot.localRotation = weaponBaseLocalRotation;
            return;
        }

        Vector3 offset = Vector3.back * (weaponKickDistance * weaponKick)
                         + Vector3.up * (weaponKickDistance * 0.3f * weaponKick);

        weaponRoot.localPosition = weaponBaseLocalPosition + offset;
        weaponRoot.localRotation = weaponBaseLocalRotation
                                   * Quaternion.Euler(-weaponKickAngle * weaponKick, 0f, 0f);
    }
}
