using UnityEngine;

/// <summary>
/// 第一人称的前后左右移动。
/// 只做一件事：把 WASD 转成“相对相机”的位移，并把身体转向镜头的水平方向。
///
/// 设计约定：
///   1. 和原来的 PlayerMovement 一样走 Rigidbody.MovePosition，不引入新的物理分量；
///   2. 输入闸门与旧逻辑一致（模态面板打开、玩家死亡时不动）；
///   3. 本脚本默认禁用，只由 ViewModeController 在第一人称模式里打开，
///      避免和 ThirdPerson/PlayerMovement 同帧抢 Rigidbody。
/// </summary>
[DisallowMultipleComponent]
public class FirstPersonMovement : MonoBehaviour
{
    private const float DefaultSpeed = 6f;

    [Header("引用")]
    [Tooltip("由 ViewModeController.BindPlayer 绑定当前 MainScene 的 Main Camera")]
    public Transform viewCamera;

    [Header("移动")]
    [Tooltip("大于 0 时覆盖 PlayerConfig.moveSpeed，0 表示读配置")]
    public float moveSpeedOverride = 0f;

    private Rigidbody rb;
    private Animator anim;
    private MyPlayerHealth health;
    private float speed;

    private float h;
    private float v;

    /// <summary>当前移速，供数据面板读取</summary>
    public float CurrentSpeed => speed;

    public void ApplyMoveSpeed(float value) => speed = moveSpeedOverride > 0f ? moveSpeedOverride : value;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        anim = GetComponent<Animator>();
        health = GetComponent<MyPlayerHealth>();

        // 移速沿用玩家配置表，和俯视模式保持同一个数值
        PlayerConfig config = (health != null) ? health.Config : null;
        speed = (config != null) ? config.moveSpeed : DefaultSpeed;
        if (moveSpeedOverride > 0f) speed = moveSpeedOverride;
    }

    /// <summary>
    /// 由 ViewModeController.BindPlayer() 调用：明确传入 MainScene 的当前相机。
    /// 玩家 Awake 时可能还在 Lobby，那里抓到的 Camera.main 切场景后会被销毁，
    /// 所以不能在这个脚本的 Awake 里提前缓存相机。
    /// </summary>
    public void BindViewCamera(Transform newViewCamera)
    {
        viewCamera = newViewCamera;
    }

    private void Update()
    {
        // 面板打开 / 已死亡：直接停住，并把走路动画关掉
        if (IsBlocked())
        {
            h = 0f;
            v = 0f;
            Animating(false);
            return;
        }

        h = Input.GetAxisRaw("Horizontal");
        v = Input.GetAxisRaw("Vertical");
        Animating(h != 0f || v != 0f);
    }

    private void FixedUpdate()
    {
        if (viewCamera == null || rb == null) return;
        if (IsBlocked()) return;

        // 把相机朝向压到水平面：抬头低头不影响走路的左右前后
        Vector3 forward = viewCamera.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        forward.Normalize();

        Vector3 right = viewCamera.right;
        right.y = 0f;
        right.Normalize();

        // 相机相对方向：W 永远是镜头前方，A/D 是横移
        Vector3 direction = forward * v + right * h;
        if (direction.sqrMagnitude > 1f) direction.Normalize();

        rb.MovePosition(rb.position + direction * speed * Time.fixedDeltaTime);

        // 身体始终朝向镜头的水平方向（以后第一人称射击、动画都用这个朝向）
        rb.MoveRotation(Quaternion.Euler(0f, viewCamera.eulerAngles.y, 0f));
    }

    /// <summary>模态面板打开或玩家已死亡时禁止移动</summary>
    private bool IsBlocked()
    {
        if (health != null && health.IsPlayerDead) return true;
        if (GameRoot.IsModalPanelOpen) return true;
        return false;
    }

    private void Animating(bool isWalking)
    {
        if (anim != null) anim.SetBool("IsWalking", isWalking);
    }
}
