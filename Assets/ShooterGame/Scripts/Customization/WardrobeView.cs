using UnityEngine;
using UnityEngine.UI;

public sealed class WardrobeView : MonoBehaviour
{
    [SerializeField] private InputField displayId;
    [SerializeField] private Text counter;
    [SerializeField] private Button[] swatches;
    [SerializeField] private RectTransform selected;
    [SerializeField] private Button save;
    [SerializeField] private Button cancel;
    [SerializeField] private Button closeButton; // 右上角关闭，和返回一样放弃本次修改
    [SerializeField] private Camera previewCamera;
    [SerializeField] private Renderer outfit;
    [SerializeField] private RectTransform card;

    private int colorIndex;
    public event System.Action Closed;

    private void Awake()
    {
        for (int i = 0; i < swatches.Length; i++)
        {
            int index = i;
            swatches[i].onClick.AddListener(() => SelectColor(index));
        }

        displayId.onValueChanged.AddListener(ValidateId);
        save.onClick.AddListener(Save);
        cancel.onClick.AddListener(Close);
        closeButton.onClick.AddListener(Close);
    }

    private void OnEnable()
    {
        OnRectTransformDimensionsChange();
        displayId.SetTextWithoutNotify(WardrobeProfile.DisplayId);
        ValidateId(displayId.text);
        string saved = WardrobeProfile.Outfit;
        int match = System.Array.FindIndex(swatches, b => ColorUtility.ToHtmlStringRGB(b.image.color) == saved);
        SelectColor(Mathf.Max(0, match));
    }

    private void LateUpdate()
    {
        // 预览棚不随 Canvas 缩放，放在首页相机远裁剪面外。
        var studio = previewCamera.transform.parent;
        studio.localScale = Vector3.one / Mathf.Max(transform.lossyScale.x, 0.001f);
        studio.position = new Vector3(0, -3000, 0);
    }

    private void OnRectTransformDimensionsChange()
    {
        if (!card) return;
        Vector2 size = ((RectTransform)transform).rect.size;
        card.localScale = Vector3.one * Mathf.Min(1f, size.x / (card.sizeDelta.x + 80), size.y / (card.sizeDelta.y + 80));
    }

    private void SelectColor(int index)
    {
        colorIndex = index;
        selected.anchoredPosition = ((RectTransform)swatches[index].transform).anchoredPosition;
        WardrobeProfile.Tint(outfit, swatches[index].image.color);
    }

    private void ValidateId(string value)
    {
        save.interactable = !string.IsNullOrWhiteSpace(value);
        counter.text = save.interactable ? $"{value.Length} / {displayId.characterLimit}" : "请输入 ID";
    }

    private void Save()
    {
        if (!save.interactable) return;
        WardrobeProfile.Save(displayId.text, swatches[colorIndex].image.color);
        Close();
    }

    private void Close()
    {
        if (!GameRoot.Instance) Destroy(gameObject); // 直接运行大厅场景时没有全局面板栈。
        else if (GameRoot.Panels.Top?.Root == gameObject) GameRoot.Panels.Pop();
    }

    private void OnDisable()
    {
        Closed?.Invoke();
    }
}
