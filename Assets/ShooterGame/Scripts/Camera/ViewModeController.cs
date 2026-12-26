using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// 视角切换控制器（挂在 Main Camera 上）。
/// 只负责“看”，不负责“走”和“打”：
///   - 俯视模式：完全交给原来的 CameraFollow / PlayerMovement / MyPlayerShooting；
///   - 第一人称：本脚本接管相机（鼠标转头），旧的三件套临时停用；
///   - 切换：相机位置走贝塞尔弧线，朝向 Slerp，投影矩阵在“正交 ↔ 透视”之间插值，
///           所以不会出现硬切跳变。
///
/// 设计约束：
///   1. 相机 Transform 在任意时刻只有一个写手（开场由 IntroCameraController 控制，之后由本脚本或 CameraFollow 控制）；
///   2. 光标锁定只在本脚本里写，面板打开时自动释放；
///   3. 过渡中不读任何游戏输入，避免两套逻辑抢 Rigidbody。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class ViewModeController : MonoBehaviour
{
    public enum ViewMode
    {
        TopDown,        // 现有俯视（正交）
        FirstPerson     // 第一人称（透视）
    }

    [Header("切换")]
    [Tooltip("切换视角的按键（Tab 已给数据面板、Esc 已给设置面板，别撞）")]
    public KeyCode toggleKey = KeyCode.V;

    // 只记录玩家手动释放鼠标的选择，打开设置面板不会改变它。
    private bool cursorReleased;

    [Tooltip("过渡时长（秒）")]
    [Range(0.15f, 1.5f)]
    public float transitionDuration = 0.5f;

    [Tooltip("过渡弧线抬高（米）：让相机先俯冲再落到眼睛，避免直穿身体")]
    public float arcHeight = 3f;

    [Tooltip("过渡进度超过这个值时隐藏角色渲染，防止相机穿过自己")]
    [Range(0f, 1f)]
    public float hideBodyAt = 0.55f;

    [Header("第一人称")]
    [Tooltip("眼睛相对角色根节点（脚底）的高度")]
    public float eyeHeight = 1.55f;

    [Tooltip("第一人称视野")]
    [Range(40f, 100f)]
    public float fieldOfView = 70f;

    [Tooltip("鼠标灵敏度（每单位鼠标轴转多少度），感觉慢了就调大")]
    public float sensitivity = 2f;

    [Header("第一人称武器")]
    [Tooltip("相机下的静态网格武器（WeaponRoot）。留空则自动找 Main Camera 下名为 WeaponRoot 的子物体")]
    public GameObject firstPersonWeapon;

    [Tooltip("抬头/低头的角度限制，别给 90，会看到身体内部")]
    public float minPitch = -80f;
    public float maxPitch = 80f;

    [Header("投影")]
    [Tooltip("两种视角统一使用的近裁剪面，避免过渡时深度跳变")]
    public float nearClipPlane = 0.1f;

    [Tooltip("两种视角统一使用的远裁剪面")]
    public float farClipPlane = 1000f;

    [Header("启动设置")]
    [Tooltip("【开发阶段默认勾选】每次启动都以 Inspector 里的值为准，PlayerPrefs 存档会被直接覆盖。\n" +
             "改完参数关掉 Play 再进就生效，不用清存档。\n" +
             "发布前取消勾选：玩家在设置面板里的调整才会跨启动保留。")]
    public bool forceInspectorValues = true;

    /// <summary>当前模式（过渡中保持切换前的值）</summary>
    public ViewMode CurrentMode { get; private set; } = ViewMode.TopDown;

    /// <summary>是否正在过渡</summary>
    public bool IsTransitioning { get; private set; }

    private Camera cam;
    private CameraFollow cameraFollow;
    private Transform player;
    private PlayerMovement playerMovement;
    private MyPlayerShooting playerShooting;
    private MyPlayerHealth playerHealth;
    private PlayerNetworkSetup playerSetup;
    private FirstPersonMovement firstPersonMovement;
    private FirstPersonShooting firstPersonShooting;
    private Renderer[] bodyRenderers;

    // 俯视模式的“家”：由启动时的相机位置反推，保证切回来时严丝合缝
    private Vector3 topDownOffset;
    private Quaternion topDownRotation = Quaternion.identity;
    private float orthoSize = 4.5f;

    private float yaw;
    private float pitch;

    private void Awake()
    {
        // 这里只缓存相机自身的组件，不再按 Tag 找玩家，
        // 也不再因为暂时没有玩家就 enabled = false。
        CacheCameraReferences();
    }

    private void CacheCameraReferences()
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (cameraFollow == null) cameraFollow = GetComponent<CameraFollow>();

        if (cam == null) return;

        // 统一近远裁剪面：两个投影矩阵用同一组 near/far，混合时才不会出现深度跳变
        cam.nearClipPlane = nearClipPlane;
        cam.farClipPlane = farClipPlane;
    }

    /// <summary>
    /// 唯一绑定入口：由 GameManager.TryBindLocalPlayer() 在确认本地玩家之后调用。
    /// 只初始化本地 Owner；重复绑定或误传远端副本都会被拒绝。
    /// </summary>
    public bool TryBindPlayer(GameObject playerObject)
    {
        if (playerObject == null)
        {
            Debug.LogWarning("[ViewMode] BindPlayer 收到空玩家");
            return false;
        }

        // 单机 Instantiate 的预制体也有 NetworkObject，但 IsSpawned=false；
        // 只有已经网络生成、又不是本地 Owner 的副本才拒绝。
        NetworkObject networkObject = playerObject.GetComponent<NetworkObject>();
        if (networkObject != null && networkObject.IsSpawned && !networkObject.IsOwner)
        {
            Debug.LogWarning("[ViewMode] 拒绝绑定：目标不是本地 Owner");
            return false;
        }

        // 幂等：同一玩家重复调用直接返回；已有其他本地玩家也不改绑
        if (player == playerObject.transform) return true;
        if (player != null)
        {
            Debug.LogWarning("[ViewMode] 已经绑定过本地玩家，忽略新的绑定请求");
            return false;
        }

        // 单机时 GameManager 可能在 ViewModeController.Awake 之前调用这里，
        // 所以 BindPlayer 自己保证 cam 已准备好，不依赖两个 Awake 的先后顺序。
        CacheCameraReferences();
        if (cam == null)
        {
            Debug.LogError("[ViewMode] Main Camera 缺少 Camera 组件，无法绑定视角");
            return false;
        }

        // 从此只操作这一组本地玩家的组件，不再按 Tag 在场景里找
        player = playerObject.transform;
        playerMovement = playerObject.GetComponent<PlayerMovement>();
        playerShooting = playerObject.GetComponentInChildren<MyPlayerShooting>(true);
        playerHealth = playerObject.GetComponent<MyPlayerHealth>();
        playerSetup = playerObject.GetComponent<PlayerNetworkSetup>();

        firstPersonMovement = playerObject.GetComponent<FirstPersonMovement>();
        if (firstPersonMovement == null)
            firstPersonMovement = playerObject.AddComponent<FirstPersonMovement>();

        firstPersonShooting = playerObject.GetComponent<FirstPersonShooting>();
        if (firstPersonShooting == null)
            firstPersonShooting = playerObject.AddComponent<FirstPersonShooting>();

        // 这两个组件在 Lobby 中生成时已经 Awake 过，缓存的是旧相机；
        // 本地视角确定后，明确把它们绑定到当前 MainScene 的相机。
        if (firstPersonMovement != null)
            firstPersonMovement.BindViewCamera(cam.transform);

        if (firstPersonShooting != null)
            firstPersonShooting.BindViewCamera(cam.transform);

        // 第一人称时要隐藏的自身模型和第三人称枪
        List<Renderer> renderers = new List<Renderer>();
        foreach (Renderer r in playerObject.GetComponentsInChildren<Renderer>(true))
        {
            // 只收网格类渲染器：LineRenderer/ParticleSystemRenderer 留给射击特效。
            // 角色身上那把第三人称的枪（Player/Gun）也在这里被收进来，
            // 第一人称时一并隐藏——第一人称的枪是相机下的 WeaponRoot。
            if (r is SkinnedMeshRenderer || r is MeshRenderer)
                renderers.Add(r);
        }
        bodyRenderers = renderers.ToArray();

        // 原 Start 的初始化挪到这里：绑定后才记录俯视模式的“家”
        topDownOffset = cam.transform.position - player.position;
        topDownRotation = cam.transform.rotation;
        orthoSize = cam.orthographicSize;

        // 读视角设置：Inspector 是"作者意图"，PlayerPrefs 是"玩家微调"。
        // EnsureDefaults 会比较两者，决定这次启动该听谁的（详见 ViewSettings 里的注释）
        ViewSettings.EnsureDefaults(fieldOfView, orthoSize, transitionDuration, sensitivity, forceInspectorValues);
        fieldOfView = ViewSettings.Get(ViewSettings.Fov);
        orthoSize = ViewSettings.Get(ViewSettings.OrthoSize);
        transitionDuration = ViewSettings.Get(ViewSettings.Transition);
        sensitivity = ViewSettings.Get(ViewSettings.Sensitivity);
        cam.orthographicSize = orthoSize;

        SetBodyVisible(true);
        SetCursorLocked(false);

        // 第一人称的移动脚本默认关掉，只在第一人称模式里由本脚本打开
        SetFirstPersonLogicEnabled(false);

        // 第一人称武器只在第一人称显示（俯视时它会正好挡在相机前）
        ResolveWeapon();
        SetWeaponVisible(false);

        Debug.Log("[ViewMode] 已绑定本地玩家视角：" + playerObject.name);
        return true;
    }

    private void Update()
    {
        if (cam == null || player == null) return;

        // 死亡后自动回到俯视：就算设置面板开着也要回，玩家不该死在第一人称里
        if (!IsTransitioning && CurrentMode == ViewMode.FirstPerson && IsPlayerDead())
        {
            StartCoroutine(TransitionToTopDown());
            return;
        }

        // 面板打开时：不读视角输入，并把光标还给 UI
        if (GameRoot.IsModalPanelOpen)
        {
#if UNITY_EDITOR
            restoreGameViewCursor = true;
#endif
            SetCursorLocked(false);
            return;
        }

        if (IsTransitioning) return;

        bool isFps = CurrentMode == ViewMode.FirstPerson;
        if (isFps && Input.GetKeyDown(KeyCode.BackQuote))
            cursorReleased = !cursorReleased;

        // 恢复锁定的这一帧也跳过鼠标位移，避免视角突然跳动。
        if (isFps && !cursorReleased && Cursor.lockState == CursorLockMode.Locked)
        {
            float mouseX = Input.GetAxisRaw("Mouse X") * sensitivity;
            float mouseY = Input.GetAxisRaw("Mouse Y") * sensitivity;
            yaw += mouseX;
            pitch = Mathf.Clamp(pitch - mouseY, minPitch, maxPitch);
        }

        if (Input.GetKeyDown(toggleKey))
            ToggleView();

        // 面板关闭后恢复手动选择，视角过渡期间由协程接管光标。
        if (!IsTransitioning) SetCursorLocked(isFps && !cursorReleased);
    }

    private void LateUpdate()
    {
        if (IsTransitioning || CurrentMode != ViewMode.FirstPerson || player == null) return;

        // 第一人称：眼睛位置 + 相机朝向完全由 yaw/pitch 决定
        Vector3 eye = player.position + Vector3.up * eyeHeight;
        cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(pitch, yaw, 0f));
        cam.fieldOfView = fieldOfView;
    }

    private void OnDisable()
    {
        SetCursorLocked(false);
    }

    public void ReleaseCursorForResults()
    {
        cursorReleased = true;
        SetCursorLocked(false);
    }

    /// <summary>外部（UI 按钮 / 调试）也能调用</summary>
    public void ToggleView()
    {
        if (MatchLoading.IsLoading || IsTransitioning || player == null || cam == null) return;

        // 关键：还没被 GameManager 正式解锁前，按空格也不能切换或打开玩法
        if (!IsGameplayUnlocked()) return;

        // 死了就锁死在俯视，不让再切回第一人称
        if (IsPlayerDead()) return;

        ToyRoomSound.Current?.ChangeView(CurrentMode == ViewMode.TopDown, transitionDuration);
        if (CurrentMode == ViewMode.TopDown)
            StartCoroutine(TransitionToFirstPerson());
        else
            StartCoroutine(TransitionToTopDown());
    }

    private bool IsPlayerDead()
    {
        return playerHealth != null && playerHealth.IsPlayerDead;
    }

    /// <summary>
    /// 开火后坐力：直接改 yaw/pitch，视角会真的往上走，需要玩家自己压枪。
    /// 只在第一人称生效，过渡中忽略。
    /// </summary>
    public void AddRecoil(float verticalDegrees, float horizontalDegrees)
    {
        if (player == null || IsTransitioning || CurrentMode != ViewMode.FirstPerson) return;
        if (!IsGameplayUnlocked()) return;

        pitch = Mathf.Clamp(pitch - verticalDegrees, minPitch, maxPitch);
        yaw += horizontalDegrees;
    }

    // ─────────────────────── 视角设置（设置面板调用） ───────────────────────

    public void SetFieldOfView(float value)
    {
        fieldOfView = Mathf.Clamp(value, 40f, 110f);
        if (cam != null && CurrentMode == ViewMode.FirstPerson && !IsTransitioning)
            cam.fieldOfView = fieldOfView;
    }

    public void SetOrthoSize(float value)
    {
        // 上下限统一从 ViewSettings 取，避免这里 1~12、存档那边 3~7 两套范围互相打架
        orthoSize = Mathf.Clamp(value, ViewSettings.Min[ViewSettings.OrthoSize], ViewSettings.Max[ViewSettings.OrthoSize]);
        if (cam != null && CurrentMode == ViewMode.TopDown && !IsTransitioning)
            cam.orthographicSize = orthoSize;
    }

    public void SetTransitionDuration(float value)
    {
        transitionDuration = Mathf.Clamp(value, 0.1f, 2f);
    }

    public void SetSensitivity(float value)
    {
        sensitivity = Mathf.Clamp(value, 0.1f, 20f);
    }

    // ─────────────────────────── 过渡 ───────────────────────────

    private IEnumerator TransitionToFirstPerson()
    {
        IsTransitioning = true;
        cursorReleased = false;
        SetCursorLocked(true);

        // 1) 先停掉旧的相机/移动/射击，保证相机 Transform 只有一个写手
        SetTopDownComponentsEnabled(false);

        // 2) 记录起点，算出终点
        Vector3 fromPos = cam.transform.position;
        Quaternion fromRot = cam.transform.rotation;
        Vector3 eyePos = player.position + Vector3.up * eyeHeight;
        Vector3 control = (fromPos + eyePos) * 0.5f + Vector3.up * arcHeight;

        // 进入第一人称时，先朝角色当前朝向看，俯仰归零
        yaw = player.eulerAngles.y;
        pitch = 0f;
        Quaternion toRot = Quaternion.Euler(pitch, yaw, 0f);

        // 3) 投影：正交 → 透视
        Matrix4x4 fromMatrix;
        Matrix4x4 toMatrix;
        BeginProjectionBlend(true, out fromMatrix, out toMatrix);

        // 4) 逐帧插值（用 unscaledDeltaTime，避免暂停时卡在半路）
        float elapsed = 0f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / transitionDuration);
            float e = Mathf.SmoothStep(0f, 1f, t);

            cam.transform.SetPositionAndRotation(
                Bezier(fromPos, control, eyePos, e),
                Quaternion.Slerp(fromRot, toRot, e));

            cam.projectionMatrix = CameraProjectionUtils.LerpMatrix(fromMatrix, toMatrix, e);

            // 相机快贴到身体时再隐藏，避免从俯视视角看到角色突然消失
            SetBodyVisible(e < hideBodyAt);

            yield return null;
        }

        // 5) 收尾：让透视相机接管，并打开第一人称移动
        FinishPerspective(eyePos, toRot);
        CurrentMode = ViewMode.FirstPerson;
        IsTransitioning = false;
        SetFirstPersonLogicEnabled(true);
        SetWeaponVisible(true);
    }

    private IEnumerator TransitionToTopDown()
    {
        IsTransitioning = true;

        // 0) 过渡期间两套玩家逻辑都停，避免抢 Rigidbody
        SetFirstPersonLogicEnabled(false);
        SetWeaponVisible(false);

        // 1) 角色先显形，相机是“拉远”，看得见自己才对
        SetBodyVisible(true);

        // 2) 起点 = 当前第一人称位置；终点 = 启动时记录的俯视“家”
        Vector3 fromPos = cam.transform.position;
        Quaternion fromRot = cam.transform.rotation;
        Vector3 homePos = player.position + topDownOffset;
        Vector3 control = (fromPos + homePos) * 0.5f + Vector3.up * arcHeight;

        // 3) 投影：透视 → 正交
        Matrix4x4 fromMatrix;
        Matrix4x4 toMatrix;
        BeginProjectionBlend(false, out fromMatrix, out toMatrix);

        float elapsed = 0f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / transitionDuration);
            float e = Mathf.SmoothStep(0f, 1f, t);

            cam.transform.SetPositionAndRotation(
                Bezier(fromPos, control, homePos, e),
                Quaternion.Slerp(fromRot, topDownRotation, e));

            cam.projectionMatrix = CameraProjectionUtils.LerpMatrix(fromMatrix, toMatrix, e);

            yield return null;
        }

        // 4) 收尾：恢复真正的正交相机，交还给 CameraFollow
        CameraProjectionUtils.FinishOrtho(cam, homePos, topDownRotation, orthoSize);
        CurrentMode = ViewMode.TopDown;
        IsTransitioning = false;

        SetTopDownComponentsEnabled(true);
        SetCursorLocked(false);
    }

    // ─────────────────────── 投影矩阵混合 ───────────────────────

    /// <summary>
    /// 开始一次投影混合：先算好两端矩阵，并立刻把“起点矩阵”赋给相机，
    /// 这样第一帧画面和切换前完全一致，不会闪。
    /// </summary>
    private void BeginProjectionBlend(bool enteringFirstPerson, out Matrix4x4 from, out Matrix4x4 to)
    {
        // 手动指定矩阵前必须先关掉原生正交，否则会被相机设置覆盖
        cam.orthographic = false;
        cam.fieldOfView = fieldOfView;

        float aspect = cam.aspect;
        Matrix4x4 ortho = Matrix4x4.Ortho(
            -orthoSize * aspect, orthoSize * aspect,
            -orthoSize, orthoSize,
            nearClipPlane, farClipPlane);
        Matrix4x4 persp = Matrix4x4.Perspective(fieldOfView, aspect, nearClipPlane, farClipPlane);

        from = enteringFirstPerson ? ortho : persp;
        to = enteringFirstPerson ? persp : ortho;
        cam.projectionMatrix = from;
    }

    private void FinishPerspective(Vector3 position, Quaternion rotation)
    {
        cam.transform.SetPositionAndRotation(position, rotation);
        cam.orthographic = false;
        cam.fieldOfView = fieldOfView;
        cam.ResetProjectionMatrix();
    }

    // ─────────────────────────── 工具 ───────────────────────────

    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    private void SetTopDownComponentsEnabled(bool value)
    {
        if (cameraFollow != null) cameraFollow.enabled = value;

        // 玩家已经死亡或玩法尚未解锁时，不能把组件重新打开。
        bool enablePlayerComponents =
            value && IsGameplayUnlocked() &&
            (playerHealth == null || !playerHealth.IsPlayerDead);
        if (playerMovement != null) playerMovement.enabled = enablePlayerComponents;
        if (playerShooting != null) playerShooting.enabled = enablePlayerComponents;
    }

    private bool IsGameplayUnlocked()
    {
        // 单机或没有 PlayerNetworkSetup 的情况按原逻辑允许
        return playerSetup == null || playerSetup.IsLocalGameplayEnabled;
    }

    /// <summary>第一人称的移动/射击逻辑只在第一人称模式里打开</summary>
    private void SetFirstPersonLogicEnabled(bool value)
    {
        bool allow =
            value && IsGameplayUnlocked() &&
            (playerHealth == null || !playerHealth.IsPlayerDead);

        if (firstPersonMovement != null) firstPersonMovement.enabled = allow;
        if (firstPersonShooting != null) firstPersonShooting.enabled = allow;
    }

    /// <summary>自动找相机下的 WeaponRoot（也可以在 Inspector 里手动指定）</summary>
    private void ResolveWeapon()
    {
        if (firstPersonWeapon != null) return;

        Transform root = cam.transform.Find("WeaponRoot");
        if (root != null) firstPersonWeapon = root.gameObject;
    }

    private void SetWeaponVisible(bool visible)
    {
        if (firstPersonWeapon == null) return;
        firstPersonWeapon.SetActive(visible);
    }

    private void SetBodyVisible(bool visible)
    {
        if (bodyRenderers == null) return;
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            if (bodyRenderers[i] != null) bodyRenderers[i].enabled = visible;
        }
    }

#if UNITY_EDITOR
    private bool restoreGameViewCursor;

    // Unity 2022.3 的 GameView 按 Esc 后会禁止锁定和隐藏光标，通常要点击才恢复。
    // 只在关闭面板并返回第一人称后恢复一次，保留编辑器失焦时的解锁行为。
    private void RestoreGameViewCursor()
    {
        if (!restoreGameViewCursor || Input.GetKey(KeyCode.Escape) ||
            !Application.isFocused || UnityEditor.EditorApplication.isPaused) return;

        var window = UnityEditor.EditorWindow.focusedWindow;
        if (window == null || window.GetType().FullName != "UnityEditor.GameView") return;

        restoreGameViewCursor = false;
        var allowCursor = window.GetType().GetMethod("AllowCursorLockAndHide",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
            null, new[] { typeof(bool) }, null);
        allowCursor?.Invoke(window, new object[] { true });
    }
#endif

    private void SetCursorLocked(bool locked)
    {
#if UNITY_EDITOR
        if (locked) RestoreGameViewCursor();
#endif
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

}
