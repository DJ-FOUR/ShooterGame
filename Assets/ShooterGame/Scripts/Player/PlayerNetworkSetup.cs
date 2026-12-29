using Unity.Netcode;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(NetworkObject))]
public class PlayerNetworkSetup : NetworkBehaviour
{
    // 这些组件(移动，射击，得分）原来都由本地输入直接驱动。
    // 需要在联机生成时统一收起来，不能让远端玩家也响应本机输入。
    private PlayerMovement thirdPersonMovement;
    private MyPlayerShooting thirdPersonShooting;
    private FirstPersonMovement firstPersonMovement;
    private FirstPersonShooting firstPersonShooting;
    private MyPlayerScores scores;
    public MyPlayerScores ScoreKeeper => scores;
    private Animator animator;
    private MyPlayerHealth health;
    private int aimLayer;

    // 每个玩家对象只接受一次加点。只有房主能发布最终属性，后来加入的玩家也能读到。
    private readonly NetworkVariable<TalentPanel.Values> talents = new();
    private PlayerConfig runtimePlayer;
    private WeaponConfig runtimeWeapon;
    private float nextServerShot;
    public bool TalentsReady => runtimePlayer != null;

    [ServerRpc(RequireOwnership = true)]
    private void SubmitTalentsServerRpc(byte hp, byte speed, byte damage, byte interval, byte immunity)
    {
        if (talents.Value.health > 0f) return;
        int[] levels = { hp, speed, damage, interval, immunity };
        if (!TalentPanel.IsValid(levels))
        {
            Debug.LogWarning($"[Talent] 玩家 {OwnerClientId} 的加点无效，本局使用基础属性");
            System.Array.Clear(levels, 0, levels.Length);
        }
        talents.Value = new TalentPanel.Values(health.Config, thirdPersonShooting.Weapon, levels);
    }

    private void OnTalentsChanged(TalentPanel.Values previous, TalentPanel.Values current)
    {
        if (TalentsReady || current.health <= 0f) return;
        runtimePlayer = Instantiate(health.Config);
        runtimeWeapon = Instantiate(thirdPersonShooting.Weapon);
        TalentPanel.Apply(runtimePlayer, runtimeWeapon, current);

        // 网络生成晚于 Awake，必须同时刷新两个视角的缓存和属性面板读取的配置。
        health.ApplyNetworkConfig(runtimePlayer);
        thirdPersonMovement.ApplyMoveSpeed(runtimePlayer.moveSpeed);
        firstPersonMovement.ApplyMoveSpeed(runtimePlayer.moveSpeed);
        thirdPersonShooting.ApplyWeaponConfig(runtimeWeapon);
        firstPersonShooting.ApplyWeaponConfig(runtimeWeapon);
    }

    public override void OnDestroy()
    {
        if (runtimePlayer) Destroy(runtimePlayer);
        if (runtimeWeapon) Destroy(runtimeWeapon);
        base.OnDestroy();
    }

    // 两个视角共用该射手的服务器冷却，允许四分之一个间隔的到包抖动。
    public bool TryConsumeShot()
    {
        // 局域网中途加入的玩家没有经过开局倒计时，按出生位置和加载状态判断。
        if (!IsServer || !TalentsReady || !HasStartPosition || MatchLoading.IsLoading || health.IsPlayerDead) return false;
        float interval = runtimeWeapon.fireInterval;
        float now = Time.time;
        if (now + interval * 0.25f < nextServerShot) return false;
        nextServerShot = Mathf.Max(now, nextServerShot) + interval;
        return true;
    }

    // 玩家本人写入睡衣颜色，所有客户端都能读取。透明值表示未设置。
    private readonly NetworkVariable<Color32> outfit = new(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    // 以半度为单位。俯视与 FPS 平视分开表示，避免俯视时启用叠加层。
    private const short NoAim = short.MinValue;
    private static readonly int AimPitch = Animator.StringToHash("AimPitch");
    private readonly NetworkVariable<short> aim = new NetworkVariable<short>(
        NoAim, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private float nextAimSend;
    private float displayedPitch;
    private Vector3? pendingFpsHit;
    private short shotPitch;

    // 当前玩家是否已被允许使用本地玩法
    public bool IsLocalGameplayEnabled { get; private set; } = true;

    // 服务器写入分配结果，Owner 收到后才执行传送。w=0 表示仍在等待，原点也是有效出生点。
    private NetworkVariable<Vector4> start = new NetworkVariable<Vector4>();
    // 出生位置的 w 同步本局编号，离队后不重排。
    public int PlayerNumber => (int)start.Value.w;
    public Color32 NumberColor => outfit.Value.a == 0 ? (Color32)Color.white : outfit.Value;
    public bool HasStartPosition => start.Value.w > 0;      //是否分配出生位置
    public Vector3 StartPosition => start.Value;
    public bool SpawnFailed { get; set; }
    public bool ReadyOnServer { get; private set; }

    // 等待所有玩家加载完成在开始游戏
    [ServerRpc]
    // 客户端告诉服务器，我已经准备好了，服务端执行对应角色准备就绪
    public void ReportReadyServerRpc()
    {
        if (TalentsReady && HasStartPosition && MatchLoading.IsLoading) ReadyOnServer = true;
    }
    [ClientRpc]
    // 服务器通知所有玩家，在指定时间开始游戏。客户端执行
    public void ScheduleStartClientRpc(double playAt)
    {
        if (MatchLoading.IsLoading) MatchLoading.Current.ScheduleStart(playAt);
    }

    // 服务器首次为该玩家分配出生位置，并同步给各端。
    public void AssignPosition(Vector3 point, int number)
    {
        if (IsServer && !HasStartPosition)
            start.Value = new Vector4(point.x, point.y, point.z, number);
    }

    // 角色拥有者将角色传送到出生点并同步朝向，成功时返回 true。
    public bool ApplyStartPosition(Quaternion rotation)
    {
        var sync = GetComponent<OwnerNetworkTransform>();
        if (!IsOwner || !HasStartPosition || sync == null || !sync.CanCommitToTransform)
        {
            Debug.LogError("[PlayerNetworkSetup] 无法由本地 Owner 设置出生位置", this);
            return false;
        }

        var body = GetComponent<Rigidbody>();
        if (body != null)
        {
            if (!body.isKinematic)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.position = StartPosition;
            body.rotation = rotation;
        }
        transform.SetPositionAndRotation(StartPosition, rotation);
        sync.Teleport(StartPosition, rotation, transform.localScale);
        return true;
    }

    // 缓存玩家的移动、射击和计分组件，检查预制体是否缺少组件。
    private void Awake()
    {
        thirdPersonMovement = GetComponent<PlayerMovement>();
        thirdPersonShooting = GetComponentInChildren<MyPlayerShooting>(true);
        firstPersonMovement = GetComponent<FirstPersonMovement>();
        firstPersonShooting = GetComponent<FirstPersonShooting>();
        scores = GetComponent<MyPlayerScores>();
        animator = GetComponent<Animator>();
        aimLayer = animator.GetLayerIndex("Aim");
        health = GetComponent<MyPlayerHealth>();

        if (thirdPersonMovement == null || thirdPersonShooting == null ||
            firstPersonMovement == null || firstPersonShooting == null ||
            scores == null)
        {
            Debug.LogError(
                "[PlayerNetworkSetup] Player 预制体缺少必要的玩法组件，请检查挂载位置", this);
        }
    }

    // 当玩家网络对象生成时调用
    // 每个连接端都会在：自己生成的玩家、对方玩家的副本上分别执行一次。
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        ReadyOnServer = false;
        nextAimSend = 0f;
        nextServerShot = 0f;
        talents.OnValueChanged += OnTalentsChanged;
        OnTalentsChanged(default, talents.Value);
        // 新加入的客户端直接读取已有颜色，后续换装通过回调刷新。
        outfit.OnValueChanged += OnOutfitChanged;
        if (IsOwner)
        {
            int[] levels = TalentPanel.Load(out _);
            SubmitTalentsServerRpc((byte)levels[0], (byte)levels[1], (byte)levels[2], (byte)levels[3], (byte)levels[4]);
            aim.Value = NoAim;
            WardrobeProfile.OutfitSaved += PublishOutfit;
            PublishOutfit();
        }
        else
        {
            WardrobeProfile.ApplyOutfit(gameObject, outfit.Value);
        }

        Debug.Log(
            $"[PlayerNetworkSetup] 玩家生成：OwnerClientId={OwnerClientId}, " +
            $"IsOwner={IsOwner}, IsServer={IsServer}");

        // 注意：这里不分 Owner / 非 Owner，联机生成时全部先停用。
        // 包括房主自己；否则房主仍可在大厅点击 UI 时开枪。
        SetLocalGameplayEnabled(false);
    }
    //玩家从网络会话中被移除了
    public override void OnNetworkDespawn()
    {
        talents.OnValueChanged -= OnTalentsChanged;
        WardrobeProfile.OutfitSaved -= PublishOutfit;
        outfit.OnValueChanged -= OnOutfitChanged;
        pendingFpsHit = null;
        if (!IsOwner) ResetAim();
        SetLocalGameplayEnabled(false);
        base.OnNetworkDespawn();
    }

    private void PublishOutfit()
    {
        if (IsSpawned && IsOwner) outfit.Value = WardrobeProfile.SavedColor;
    }

    private void OnOutfitChanged(Color32 previous, Color32 current)
    {
        WardrobeProfile.ApplyOutfit(gameObject, current);
    }

    /// <summary>
    /// 本地玩法的总开关。
    /// </summary>
    public void SetLocalGameplayEnabled(bool allowGameplay)
    {
        //确保处于游玩状态和ISOwner才会打开玩家的（移动，射击，得分）组件
        bool allow = allowGameplay && IsOwner;
        IsLocalGameplayEnabled = allow;
        if (!allow)
        {
            //关闭玩家的本地组件
            if (thirdPersonMovement != null) thirdPersonMovement.enabled = false;
            if (thirdPersonShooting != null) thirdPersonShooting.enabled = false;
            if (firstPersonMovement != null) firstPersonMovement.enabled = false;
            if (firstPersonShooting != null) firstPersonShooting.enabled = false;
            // 计分组件保持启用，服务器也要为远端玩家记分。HUD 只绑定本地玩家。
            return;
        }

        // 能走到这里一定是本地 Owner。
        // 只恢复“默认俯视玩法”的移动、射击和计分。
        if (thirdPersonMovement != null) thirdPersonMovement.enabled = true;
        if (thirdPersonShooting != null) thirdPersonShooting.enabled = true;

        // 第一人称组件不在这里打开。
        // 它们由 ViewModeController 在按 V 切换视角时负责开启；
        // 如果在这里同时打开，两套移动会同时写同一个 Rigidbody。
        if (firstPersonMovement != null) firstPersonMovement.enabled = false;
        if (firstPersonShooting != null) firstPersonShooting.enabled = false;
    }
    private static short EncodePitch(Vector3 direction)
    {
        float degrees = Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
        return (short)Mathf.RoundToInt(Mathf.Clamp(degrees, -80f, 80f) * 2f);
    }

    private void Update()
    {
        if (!IsSpawned) return;
        if (IsOwner)
        {
            // 视角切换时 ViewModeController 会立即关掉 FPS 移动组件。
            if (!IsLocalGameplayEnabled || !firstPersonMovement.isActiveAndEnabled ||
                firstPersonMovement.viewCamera == null || health.IsPlayerDead)
            {
                if (aim.Value != NoAim) aim.Value = NoAim;
                return;
            }

            if (aim.Value != NoAim && Time.unscaledTime < nextAimSend) return;
            short pitch = EncodePitch(firstPersonMovement.viewCamera.forward);
            if (pitch == aim.Value) return;
            aim.Value = pitch;
            nextAimSend = Time.unscaledTime + 0.05f;
            return;
        }

        // 只有远端副本写 Animator，OwnerNetworkAnimator 不会重复发送俯仰角。
        if (health.IsPlayerDead || (!pendingFpsHit.HasValue && aim.Value == NoAim))
        {
            ResetAim();
            return;
        }

        // 快速甩枪时，射击 RPC 可能早于下一次瞄准同步到达。
        displayedPitch = pendingFpsHit.HasValue
            ? shotPitch * 0.5f
            : Mathf.Lerp(displayedPitch, Mathf.Clamp(aim.Value * 0.5f, -80f, 80f),
                1f - Mathf.Exp(-22f * Time.deltaTime));
        animator.SetFloat(AimPitch, displayedPitch);
        animator.SetLayerWeight(aimLayer, 1f);
    }

    private void ResetAim()
    {
        if (animator == null || aimLayer < 0 || animator.GetLayerWeight(aimLayer) == 0f) return;
        displayedPitch = 0f;
        animator.SetFloat(AimPitch, 0f);
        animator.SetLayerWeight(aimLayer, 0f);
    }

    // 在服务器上的射手副本结算 FPS 射击，广播实际弹道和命中结果。
    [ServerRpc]
    public void FirstPersonShotServerRpc(Vector3 direction)
    {
        if (firstPersonShooting.TryFireOnServer(direction, out var end, out var hitEnemy, out var isCrit))
            FirstPersonShotClientRpc(end, EncodePitch(direction), hitEnemy, isCrit);
    }

    [ClientRpc]
    private void FirstPersonShotClientRpc(Vector3 hitPoint, short pitch, bool hitEnemy, bool isCrit)
    {
        // 射手已经播放过枪口特效，只更新自己的准星反馈。
        if (IsOwner)
        {
            if (hitEnemy) GameEvents.RaiseHitConfirmed(isCrit);
            return;
        }
        pendingFpsHit = hitPoint;
        shotPitch = pitch;
    }

    private void LateUpdate()
    {
        // Animator 求值后再读本帧的 GunBarrelEnd，避免曳光从上一帧的枪口飞出。
        if (!pendingFpsHit.HasValue) return;
        thirdPersonShooting.PlayRemoteShootEffects(thirdPersonShooting.transform.position, pendingFpsHit.Value);
        pendingFpsHit = null;
    }

    // 服务器处理射击伤害，并通知客户端播放特效
    [ServerRpc]
    public void ShootServerRpc(Vector3 start, Vector3 end)
    {
        if (!TryConsumeShot()) return;
        // 服务器检测命中并扣血
        thirdPersonShooting.ApplyServerDamage(start, end);

        // 通知客户端播放射击特效
        ShootClientRpc(start, end);
    }
    // 服务器通知所有客户端播放对应角色的射击特效
    [ClientRpc]
    private void ShootClientRpc(Vector3 start, Vector3 end)
    {
        // 自己已经播放过射击特效，避免重复播放
        if (IsOwner) return;
        // 调用当前角色的射击组件，播放远端射击特效
        thirdPersonShooting.PlayRemoteShootEffects(start, end);

    }
}
