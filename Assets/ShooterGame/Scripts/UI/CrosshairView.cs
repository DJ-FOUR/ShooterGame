using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 第一人称准星。开火时四臂轻弹，收到命中确认才显示斜线并播放提示音。
/// 视觉节点在 Awake 创建，尺寸和颜色在 Inspector 调整。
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

    [Header("命中音效")]
    [SerializeField] private AudioClip hitSound;
    [SerializeField] private AudioClip critSound;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup output;

    private const int ArmCount = 4;
    private const float ShotDuration = 0.12f;
    private readonly Image[] marks = new Image[ArmCount];
    private readonly Vector2[] diagonals = {
        new Vector2(1, 1), new Vector2(-1, 1), new Vector2(-1, -1), new Vector2(1, -1)
    };
    private FirstPersonShooting shooter;
    private AudioSource speaker;

    private static Sprite whiteSprite;

    private readonly Image[] arms = new Image[ArmCount];
    private readonly RectTransform[] armRects = new RectTransform[ArmCount];

    // 0,1 是上下（竖条），2,3 是左右（横条）
    private readonly Vector2[] armDirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };

    private Image dot;
    private RectTransform dotRect;
    private CanvasGroup group;

    private float hitTime = float.NegativeInfinity;
    private bool critical;
    private bool animating;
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
        Render(0f, 0f);
        speaker = gameObject.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.spatialBlend = 0f;
        speaker.outputAudioMixerGroup = output;
    }

    /// <summary>
    /// 由 GameManager.BindLocalPlayer() 调用：只把本地 Owner 的 MyPlayerHealth 交给准星。
    /// 不再用 Tag=Player 随机找，因为联机场景里有多个 Player 副本。
    /// </summary>
    public void BindPlayer(GameObject playerObject)
    {
        if (playerObject == null) return;

        shooter = playerObject.GetComponent<FirstPersonShooting>();
        health = playerObject.GetComponent<MyPlayerHealth>();
        viewMode = FindObjectOfType<ViewModeController>();

        if (health == null)
            Debug.LogError("[Crosshair] 绑定的本地玩家缺少 MyPlayerHealth");
        if (viewMode == null)
            Debug.LogWarning("[Crosshair] 场景里没有 ViewModeController，准星会保持隐藏");
    }

    private void OnEnable() => GameEvents.HitConfirmed += OnHitConfirmed;
    private void OnDisable()
    {
        GameEvents.HitConfirmed -= OnHitConfirmed;
        SetVisible(false);
    }

    private void Update()
    {
        // 未绑定本地玩家或相机时保持隐藏；俯视模式、面板打开、死亡时同理
        bool show = viewMode != null
                    && health != null
                    && viewMode.CurrentMode == ViewModeController.ViewMode.FirstPerson
                    && !viewMode.IsTransitioning
                    && !GameOverWatcher.HasResult
                    && !GameRoot.IsModalPanelOpen
                    && !health.IsPlayerDead;

        if (show != visible) SetVisible(show);
    }

    /// <summary>只在状态真的变了才改，避免每帧写 CanvasGroup 触发重建</summary>
    private void SetVisible(bool value)
    {
        visible = value;
        group.alpha = value ? 1f : 0f;

        if (value) return;
        hitTime = float.NegativeInfinity;
        animating = false;
        speaker.Stop();
        Render(0f, 0f);
    }

    private void OnHitConfirmed(bool isCrit)
    {
        if (!visible) return;

        hitTime = Time.unscaledTime;
        critical = isCrit;
        AudioClip clip = isCrit ? critSound : hitSound;
        if (clip != null) speaker.PlayOneShot(clip, 0.65f);
    }

    // 等本帧射击结束后再取时间。开火和命中可以重叠，连射不会叠加扩散量。
    private void LateUpdate()
    {
        if (!visible) return;

        float now = Time.unscaledTime;
        float shot = shooter == null ? 0f : Mathf.Clamp01(1f - (now - shooter.LastShotTime) / ShotDuration);
        float elapsed = now - hitTime;
        float expand = Mathf.Max(0.01f, expandTime);
        float hit = elapsed < expand
            ? Mathf.Lerp(0.55f, 1f, elapsed / expand)
            : Mathf.Clamp01(1f - (elapsed - expand) / Mathf.Max(0.01f, recoverTime));

        bool active = shot > 0f || hit > 0f;
        if (active || animating) Render(shot * shot, hit);
        animating = active;
    }

    private void Render(float shot, float hit)
    {
        float targetGap = critical ? hitGap * 1.35f : hitGap;
        float gap = Mathf.Max(baseGap + 4f * shot, Mathf.Lerp(baseGap, targetGap, hit));
        Color flash = critical ? critColor : hitColor;
        Color color = Color.Lerp(idleColor, flash, hit);
        flash.a *= Mathf.Min(1f, hit * 2f);

        for (int i = 0; i < ArmCount; i++)
        {
            armRects[i].anchoredPosition = armDirs[i] * (gap + armLength * 0.5f);
            arms[i].color = color;

            Image mark = marks[i];
            mark.enabled = hit > 0f;
            if (hit <= 0f) continue;

            mark.color = flash;
            mark.rectTransform.anchoredPosition = diagonals[i] * (6f + hit * (critical ? 5f : 3f));
            mark.rectTransform.sizeDelta = critical ? new Vector2(13f, 3.5f) : new Vector2(9f, 2.5f);
        }

        dot.color = color;
        dotRect.localScale = Vector3.one * Mathf.Lerp(1f, dotPunchScale, hit);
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
            armRects[i].sizeDelta = i < 2
                ? new Vector2(armThickness, armLength)
                : new Vector2(armLength, armThickness);

            marks[i] = CreateImage("Hit" + i, sprite, transform);
            marks[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f + i * 90f);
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
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.03f, 0.06f, 0.12f, 0.82f);
        outline.effectDistance = new Vector2(1f, -1f);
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
