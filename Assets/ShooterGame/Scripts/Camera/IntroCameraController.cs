using UnityEngine;

/// <summary>按 MatchLoading 提供的进度环绕本机玩家，结束时交还相机控制权。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera), typeof(CameraFollow))]
public sealed class IntroCameraController : MonoBehaviour
{
    [Header("开场运镜")]
    [SerializeField] private CanvasGroup introControls;
    [SerializeField, Range(0f, 180f)] private float introOrbitAngle = 125f;

    private Camera cam;
    private CameraFollow cameraFollow;
    private Quaternion topDownRotation;
    private float orthoSize;
    private bool running;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        cameraFollow = GetComponent<CameraFollow>();
    }

    private void OnDisable()
    {
        if (running) FinishIntro();
    }

    private void FinishIntro()
    {
        running = false;
        var target = cameraFollow.Target;
        Vector3 home = target != null ? target.position + cameraFollow.Offset : transform.position;
        CameraProjectionUtils.FinishOrtho(cam, home, topDownRotation, orthoSize);
        cameraFollow.enabled = true;
        if (introControls != null) introControls.gameObject.SetActive(false);
    }

    // MatchLoading 只在开局前调用。复用绑定时保存的俯视构图和玩家的视野设置。
    public void SetIntroProgress(float progress)
    {
        if (!isActiveAndEnabled) return;
        var player = cameraFollow.Target;
        if (player == null || progress >= 1f)
        {
            if (running) FinishIntro();
            return;
        }

        // 首帧已绑定本机玩家，视野设置也已生效。
        if (!running)
        {
            topDownRotation = transform.rotation;
            orthoSize = cam.orthographicSize;
            running = true;
            cameraFollow.enabled = false;
        }

        // 暂停物理帧的跟随，先环绕角色，再逐渐升高、拉远。
        float orbit = Mathf.SmoothStep(0f, 1f, progress / 0.9f);
        float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 1f, progress));
        Quaternion rotation = Quaternion.AngleAxis(-introOrbitAngle * (1f - orbit), Vector3.up)
                            * topDownRotation * Quaternion.Euler(-5f * (1f - rise), 0f, 0f);
        // 在镜头局部空间插值，环绕期间保持角色居中，收尾时还原原有构图偏移。
        Vector3 focus = player.position + Vector3.up * 0.65f;
        Vector3 start = focus + rotation * Vector3.back * 5.2f;
        Vector3 end = player.position + rotation * (Quaternion.Inverse(topDownRotation) * cameraFollow.Offset);
        transform.SetPositionAndRotation(Vector3.Lerp(start, end, rise), rotation);
        // 按比例放大视野，避免玩家选用大视野时，角色在开场前半段缩小过快。
        const float startHalfHeight = 1.8f;
        float halfHeight = startHalfHeight * Mathf.Pow(orthoSize / startHalfHeight, rise);
        UpdateIntroProjection(progress, focus, halfHeight);

        if (introControls != null)
        {
            if (!introControls.gameObject.activeSelf)
            {
                introControls.gameObject.SetActive(true);
                var rect = (RectTransform)introControls.transform;
                float width = ((RectTransform)rect.parent).rect.width;
                rect.localScale = Vector3.one * Mathf.Min(1f, width * 0.94f / rect.rect.width);
            }
            introControls.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Min(progress, 1f - progress) / 0.08f);
        }
    }

    private void UpdateIntroProjection(float progress, Vector3 focus, float halfHeight)
    {
        // 3 秒开场：前 1 秒透视环绕，1～2.5 秒混合，最后半秒用正交镜头收稳。
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f / 3f, 2.5f / 3f, progress));
        if (blend >= 1f)
        {
            if (!cam.orthographic)
            {
                cam.orthographic = true;
                cam.ResetProjectionMatrix();
            }
            cam.orthographicSize = halfHeight;
            return;
        }

        // 两种投影在角色所在深度使用相同的画面半高，拉远时角色不会先缩小再放大。
        float depth = Mathf.Max(cam.nearClipPlane, Vector3.Dot(focus - transform.position, transform.forward));
        float fov = 2f * Mathf.Atan(halfHeight / depth) * Mathf.Rad2Deg;
        cam.orthographic = false;
        Matrix4x4 perspective = Matrix4x4.Perspective(fov, cam.aspect, cam.nearClipPlane, cam.farClipPlane);
        float halfWidth = halfHeight * cam.aspect;
        Matrix4x4 ortho = Matrix4x4.Ortho(-halfWidth, halfWidth, -halfHeight, halfHeight, cam.nearClipPlane, cam.farClipPlane);

        // 透视投影在焦点处的齐次坐标 w 为 depth，正交为 1。先统一尺度，让混合均匀。
        for (int i = 0; i < 16; i++) perspective[i] /= depth;
        cam.projectionMatrix = CameraProjectionUtils.LerpMatrix(perspective, ortho, blend);
    }
}
