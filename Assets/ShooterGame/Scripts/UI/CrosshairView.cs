using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 第一人称准星（精简版）：四臂 + 中心点，命中敌人时向外弹开并变色，暴击换成暖红。
/// 只订阅 GameEvents.HitConfirmed，不认识玩家、枪和敌人 —— 和伤害跳字是同一套解耦方式。
///
/// 视觉节点（4 条臂 + 1 个点）在 Awake 里用代码建，所以场景里只需要一个空 RectTransform
/// 挂上本脚本，不用手工拖 5 个 Image 引用。尺寸、颜色、节奏全部在 Inspector 里改。
/// 显隐由本脚本按"第一人称 / 无模态面板 / 玩家未死"自动决定，不需要外部调用。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasGroup))]
public class CrosshairView : MonoBehaviour
{
    [Header("形态（CanvasScaler 缩放前的像素）")]
    [Tooltip("每条臂的长度")]
    [SerializeField] private float armLength = 10f;

    [Tooltip("线宽")]
    [SerializeField] private float armThickness = 2f;

    [Tooltip("静止时臂离中心点的距离")]
    [SerializeField] private float baseGap = 6f;

    [Tooltip("中心点的边长")]
    [SerializeField] private float dotSize = 3f;

    [Header("命中反馈")]
    [Tooltip("外扩后臂离中心的距离")]
    [SerializeField] private float hitGap = 14f;

    [Tooltip("外扩用时（秒）。连射间隔 0.15s，别超过")]
    [SerializeField] private float expandTime = 0.08f;

    [Tooltip("回位用时（秒）")]
    [SerializeField] private float recoverTime = 0.14f;

    [Tooltip("中心点瞬间放大倍数")]
    [SerializeField] private float dotPunchScale = 1.8f;

    [Header("颜色")]
    [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.85f);
    [SerializeField] private Color hitColor = new Color(1f, 0.91f, 0.66f, 1f);    // 淡黄
    [SerializeField] private Color critColor = new Color(1f, 0.42f, 0.29f, 1f);   // 暖红

    private const int ArmCount = 4;

    private static Sprite whiteSprite;

    private readonly Image[] arms = new Image[ArmCount];
    private readonly RectTransform[] armRects = new RectTransform[ArmCount];

    // 0,1 是上下（竖条），2,3 是左右（横条）
    private readonly Vector2[] armDirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };

    private Image dot;
    private RectTransform dotRect;
    private CanvasGroup group;

    private Coroutine playing;
    private bool visible;

    private ViewModeController viewMode;
    private MyPlayerHealth health;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 0f;                 // 先隐身，等 Update 按视角决定

        BuildVisuals();
        Render(0f, idleColor, hitGap);    // 摆成静止姿态
    }

    /// <summary>
    /// 由 GameManager.BindLocalPlayer() 调用：只把本地 Owner 的 MyPlayerHealth 交给准星。
    /// 不再用 Tag=Player 随机找，因为联机场景里有多个 Player 副本。
    /// </summary>
    public void BindPlayer(GameObject playerObject)
    {
        if (playerObject == null) return;

        health = playerObject.GetComponent<MyPlayerHealth>();
        viewMode = FindObjectOfType<ViewModeController>();

        if (health == null)
            Debug.LogError("[Crosshair] 绑定的本地玩家缺少 MyPlayerHealth");
        if (viewMode == null)
            Debug.LogWarning("[Crosshair] 场景里没有 ViewModeController，准星会保持隐藏");
    }

    private void OnEnable() => GameEvents.HitConfirmed += OnHitConfirmed;
    private void OnDisable() => GameEvents.HitConfirmed -= OnHitConfirmed;

    private void Update()
    {
        // 未绑定本地玩家或相机时保持隐藏；俯视模式、面板打开、死亡时同理
        bool show = viewMode != null
                    && health != null
                    && viewMode.CurrentMode == ViewModeController.ViewMode.FirstPerson
                    && !GameRoot.IsModalPanelOpen
                    && !health.IsPlayerDead;

        if (show != visible) SetVisible(show);
    }

    /// <summary>只在状态真的变了才改，避免每帧写 CanvasGroup 触发重建</summary>
    private void SetVisible(bool value)
    {
        visible = value;
        group.alpha = value ? 1f : 0f;

        // 隐藏时掐掉动画，免得切回第一人称还在播上一发的反馈
        if (value || playing == null) return;

        StopCoroutine(playing);
        playing = null;
        Render(0f, idleColor, hitGap);
    }

    private void OnHitConfirmed(bool isCrit)
    {
        if (!visible) return;                            // 俯视模式没有准星，不播
        if (playing != null) StopCoroutine(playing);     // 连射：重播而不是排队

        playing = StartCoroutine(PlayHit(isCrit));
    }

    private IEnumerator PlayHit(bool isCrit)
    {
        Color flash = isCrit ? critColor : hitColor;
        float targetGap = isCrit ? hitGap * 1.4f : hitGap;   // 暴击扩得更大

        // 外扩：快出，先快后慢
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, expandTime);
            float k = Mathf.Clamp01(t);
            Render(1f - (1f - k) * (1f - k), flash, targetGap);
            yield return null;
        }

        // 回位：慢收，和 DamagePopup 一样用 unscaled 时间
        t = 1f;
        while (t > 0f)
        {
            t -= Time.unscaledDeltaTime / Mathf.Max(0.01f, recoverTime);
            Render(Mathf.Clamp01(t), flash, targetGap);
            yield return null;
        }

        Render(0f, idleColor, hitGap);
        playing = null;
    }

    /// <summary>k = 0 静止，1 完全外扩；颜色、间距、中心点缩放都按 k 插值</summary>
    private void Render(float k, Color flash, float targetGap)
    {
        float gap = Mathf.Lerp(baseGap, targetGap, k);
        Color color = Color.Lerp(idleColor, flash, k);

        for (int i = 0; i < ArmCount; i++)
        {
            if (arms[i] == null) continue;

            bool vertical = i < 2;
            armRects[i].sizeDelta = vertical
                ? new Vector2(armThickness, armLength)
                : new Vector2(armLength, armThickness);

            armRects[i].anchoredPosition = armDirs[i] * (gap + armLength * 0.5f);
            arms[i].color = color;
        }

        if (dot == null) return;

        dot.color = color;
        dotRect.localScale = Vector3.one * Mathf.Lerp(1f, dotPunchScale, k);
    }

    private void BuildVisuals()
    {
        Sprite sprite = GetWhiteSprite();

        dot = CreateImage("Dot", sprite, transform);
        dotRect = dot.rectTransform;
        dotRect.anchoredPosition = Vector2.zero;
        dotRect.sizeDelta = new Vector2(dotSize, dotSize);

        for (int i = 0; i < ArmCount; i++)
        {
            arms[i] = CreateImage("Arm" + i, sprite, transform);
            armRects[i] = arms[i].rectTransform;
        }
    }

    private static Image CreateImage(string name, Sprite sprite, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);

        // 锚点、轴心都放中心，之后只靠 anchoredPosition / sizeDelta 摆位
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;

        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;      // 别挡住 UI 点击
        image.color = Color.white;
        return image;
    }

    /// <summary>1x1 白色贴图当纯色块用，不依赖任何美术资源；整个进程共用一份</summary>
    private static Sprite GetWhiteSprite()
    {
        if (whiteSprite != null) return whiteSprite;

        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
        };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();

        whiteSprite = Sprite.Create(
            texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect);
        whiteSprite.hideFlags = HideFlags.HideAndDontSave;
        return whiteSprite;
    }
}
