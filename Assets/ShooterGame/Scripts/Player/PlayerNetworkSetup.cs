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
    // 当前玩家是否已被允许使用本地玩法
    public bool IsLocalGameplayEnabled { get; private set; } = true;

    private void Awake()
    {
        thirdPersonMovement = GetComponent<PlayerMovement>();
        thirdPersonShooting = GetComponentInChildren<MyPlayerShooting>(true);
        firstPersonMovement = GetComponent<FirstPersonMovement>();
        firstPersonShooting = GetComponent<FirstPersonShooting>();
        scores = GetComponent<MyPlayerScores>();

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
        SetLocalGameplayEnabled(false);
        base.OnNetworkDespawn();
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
            if (scores != null) scores.enabled = false;
            return;
        }

        // 能走到这里一定是本地 Owner。
        // 只恢复“默认俯视玩法”的移动、射击和计分。
        if (thirdPersonMovement != null) thirdPersonMovement.enabled = true;
        if (thirdPersonShooting != null) thirdPersonShooting.enabled = true;
        if (scores != null) scores.enabled = true;

        // 第一人称组件不在这里打开。
        // 它们由 ViewModeController 在按 V 切换视角时负责开启；
        // 如果在这里同时打开，两套移动会同时写同一个 Rigidbody。
        if (firstPersonMovement != null) firstPersonMovement.enabled = false;
        if (firstPersonShooting != null) firstPersonShooting.enabled = false;
    }
}