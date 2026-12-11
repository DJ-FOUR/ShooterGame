using UnityEngine;

/// <summary>
/// 用一张贴图替换系统鼠标光标（第三人称/俯视模式下用）。
///
/// 注意三件事：
///   1. 贴图的 Import Settings 必须勾上 Read/Write Enabled，否则 Cursor.SetCursor 会失败；
///   2. hotspot 决定“图片上哪个像素是真正的指针位置”，准星类图片用正中；
///   3. 硬件光标有尺寸上限，128px 的贴图在部分平台会退回软件光标（按原尺寸画，会偏大）。
///
/// 生命周期：进入场景时应用，切到第一人称时还原系统光标，组件销毁/退出 Play 时也会还原，
/// 避免编辑器里留下自定义光标。
/// </summary>
[DisallowMultipleComponent]
public class CursorSkin : MonoBehaviour
{
    [Header("光标图片")]
    [Tooltip("建议：带透明通道的 PNG，Import Settings 里勾 Read/Write Enabled")]
    public Texture2D cursorTexture;

    [Header("热点")]
    [Tooltip("勾选则用图片正中当指针位置（准星类图片用这个）")]
    public bool hotspotAtCenter = true;

    [Tooltip("不勾 hotspotAtCenter 时生效，单位：像素（Unity 以图片左下角为原点）")]
    public Vector2 customHotspot = Vector2.zero;

    [Header("模式")]
    [Tooltip("只在俯视（第三人称）模式用自定义光标；第一人称有准星，不需要鼠标图")]
    public bool onlyInTopDown = true;

    [Header("引用")]
    [Tooltip("留空则自动找同物体上的 ViewModeController")]
    public ViewModeController viewMode;

    private bool applied;
    private bool warned;

    private void Awake()
    {
        if (viewMode == null) viewMode = GetComponent<ViewModeController>();
        if (viewMode == null) viewMode = FindObjectOfType<ViewModeController>();
    }

    private void OnEnable()
    {
        Refresh();
    }

    private void Update()
    {
        // 模式/可见性可能在别处被改（面板、死亡、切场景），每帧对一下状态即可
        Refresh();
    }

    private void OnDisable()
    {
        // 退出 Play / 切场景时把系统光标还回去，别在编辑器里留下自定义光标
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        applied = false;
    }

    private void Refresh()
    {
        bool want = ShouldUseCustomCursor();

        if (want == applied) return;

        if (want)
        {
            ApplyCursor();
        }
        else
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            applied = false;
        }
    }

    private bool ShouldUseCustomCursor()
    {
        if (cursorTexture == null) return false;

        if (!onlyInTopDown) return true;

        // 第一人称（或过渡中）不用鼠标图
        if (viewMode != null && viewMode.CurrentMode != ViewModeController.ViewMode.TopDown) return false;

        return true;
    }

    private void ApplyCursor()
    {
        if (!cursorTexture.isReadable)
        {
            WarnOnce("贴图未开启 Read/Write Enabled，无法作为光标使用：" + cursorTexture.name +
                     "\n请在图片的 Import Settings 里勾选 Read/Write Enabled 后点 Apply。");
            return;
        }

        Vector2 hotspot = hotspotAtCenter
            ? new Vector2(cursorTexture.width * 0.5f, cursorTexture.height * 0.5f)
            : customHotspot;

        Cursor.SetCursor(cursorTexture, hotspot, CursorMode.Auto);
        applied = true;
    }

    private void WarnOnce(string message)
    {
        if (warned) return;
        warned = true;
        Debug.LogWarning("[CursorSkin] " + message, this);
    }
}
