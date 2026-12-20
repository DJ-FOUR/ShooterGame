using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class ButtonHoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISubmitHandler, ISelectHandler, IDeselectHandler
{
    public float hoverScale = 1.04f;   // 放大倍速
    public float smoothSpeed = 22f;   // 平滑速度
    [SerializeField] private float pressScale = 0.95f;
    [SerializeField] private AudioClip focusSound;
    [SerializeField] private AudioClip pressSound;
    [SerializeField] private AudioMixerGroup output;

    private static AudioSource speaker;
    private static float nextFocusTime;
    private Button button;
    private Graphic face;
    private Vector4 originalPadding;
    private Vector3 originalScale;    // 原始缩放
    private Vector3 targetScale;      // 目标缩放
    private bool hovered;
    private bool keyboardFocus;
    private bool held;
    private float pressUntil;
    private bool CanInteract => button.isActiveAndEnabled && button.IsInteractable();

    void Awake()
    {
        button = GetComponent<Button>();
        face = button.targetGraphic;
        if (face) originalPadding = face.raycastPadding;
        originalScale = transform.localScale;
    }

    void OnDisable()
    {
        hovered = keyboardFocus = held = false;
        pressUntil = 0f;
        transform.localScale = originalScale;
        if (face) face.raycastPadding = originalPadding;
    }

    void Update()
    {
        bool active = CanInteract;
        if (!active)
        {
            held = false;
            pressUntil = 0f;
        }

        bool pressing = held || Time.unscaledTime < pressUntil;
        float scale = active && (hovered || keyboardFocus) ? hoverScale : 1f;
        targetScale = originalScale * (pressing ? pressScale : scale);
        if (transform.localScale == targetScale) return;

        // 用 unscaledDeltaTime：暂停（timeScale=0）时 UI 动画不受影响
        float speed = pressing ? 48f : smoothSpeed;
        Vector3 next = Vector3.Lerp(transform.localScale, targetScale,
            1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
        transform.localScale = next == targetScale ? targetScale : next;

        // 按下时补偿缩小的边缘，避免原地松手被判为移出按钮。
        if (face && originalScale.x > 0f && next.x > 0f)
        {
            Vector2 size = face.rectTransform.rect.size;
            float inset = Mathf.Min(0f, 1f - originalScale.x / next.x) * 0.5f;
            face.raycastPadding = originalPadding + new Vector4(size.x, size.y, size.x, size.y) * inset;
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true; // 目标设为放大
        if (eventData.pointerId < 0 && !eventData.dragging) PlayFocus();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false; // 目标设为还原
    }

    public void OnSelect(BaseEventData eventData)
    {
        keyboardFocus = eventData is AxisEventData;
        if (keyboardFocus) PlayFocus();
    }

    public void OnDeselect(BaseEventData eventData) => keyboardFocus = false;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !CanInteract) return;
        keyboardFocus = false;
        held = true;
        Press();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) held = false;
    }

    public void OnSubmit(BaseEventData eventData)
    {
        if (CanInteract) Press();
    }

    private void Press()
    {
        // 快速点击也保留短暂的下压，不延迟 Button 自己的回调。
        pressUntil = Time.unscaledTime + 0.065f;
        Play(pressSound);
    }

    private void PlayFocus()
    {
        if (!CanInteract || !focusSound || (speaker && Time.unscaledTime < nextFocusTime)) return;
        Play(focusSound);
    }

    private void Play(AudioClip clip)
    {
        if (!clip) return;
        // 共用独立音源，面板关闭或切场景时允许短音自然播完。
        if (!speaker)
        {
            speaker = new GameObject("UI Sounds").AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.outputAudioMixerGroup = output;
            DontDestroyOnLoad(speaker.gameObject);
        }
        nextFocusTime = Time.unscaledTime + 0.09f;
        speaker.PlayOneShot(clip);
    }
}
