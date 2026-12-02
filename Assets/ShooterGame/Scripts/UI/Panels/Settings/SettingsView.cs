using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 设置面板的视图脚本（MVP 里的 V）。
/// 只负责界面：页签切换、滑块百分比显示、把用户操作变成事件抛出去。
/// 它不认识 AudioMixer，也不认识 AudioSettings —— 真正的读写由 SettingsPanel 负责。
/// </summary>
public class SettingsView : MonoBehaviour
{
    [Header("页签")]
    public GameObject[] pages;        // 4 个内容页
    public Image[] tabImages;         // 4 个页签的背景图（用于高亮）
    public Text pageTitle;            // 内容区顶部的标题
    public string[] pageTitles;       // 每个页的标题文字

    [Header("音频页")]
    public Slider[] audioSliders;     // 主音量 / 音乐 / 音效，顺序必须和 AudioChannel 一致
    public Text[] audioLabels;        // 右侧百分比文字

    [Header("顶部按钮")]
    public GameObject mainMenuButton; // MAIN MENU 按钮，只在游戏场景显示

    /// <summary>某个音量滑块被拖动：(通道, 0~1 的线性值)</summary>
    public event Action<AudioChannel, float> VolumeChanged;

    /// <summary>玩家点了“恢复默认”</summary>
    public event Action ResetRequested;

    /// <summary>玩家点了“应用”</summary>
    public event Action ApplyRequested;

    private static readonly Color NormalColor = new Color(0.20f, 0.18f, 0.16f, 1f);
    private static readonly Color SelectedColor = new Color(0.85f, 0.68f, 0.35f, 1f);

    private void Start()
    {
        for (int i = 0; i < audioSliders.Length; i++)
        {
            // 预制体里如果还留着空槽，直接跳过，别在这里空引用
            if (audioSliders[i] == null) continue;

            int index = i;
            audioSliders[i].onValueChanged.AddListener(value => OnSliderChanged(index, value));
            UpdateLabel(index, audioSliders[i].value);   // 只刷文字，不发事件
        }

        ShowPage(0);
    }

    /// <summary>滑块变化：更新百分比 + 把意图抛给 Presenter</summary>
    private void OnSliderChanged(int index, float value)
    {
        UpdateLabel(index, value);
        VolumeChanged?.Invoke((AudioChannel)index, value);
    }

    private void UpdateLabel(int index, float value)
    {
        if (audioLabels == null || index >= audioLabels.Length) return;
        if (audioLabels[index] == null) return;
        audioLabels[index].text = Mathf.RoundToInt(value * 100f) + "%";
    }

    /// <summary>
    /// 由 Presenter 调用：把 Model 里的真实值灌进滑块。
    /// 用 SetValueWithoutNotify，避免 value 变化再触发 onValueChanged 形成回环。
    /// </summary>
    public void SetVolumeValues(AudioSettings settings)
    {
        if (settings == null) return;

        for (int i = 0; i < audioSliders.Length && i < settings.Count; i++)
        {
            if (audioSliders[i] == null) continue;

            float value = settings.Get((AudioChannel)i);
            audioSliders[i].SetValueWithoutNotify(value);
            UpdateLabel(i, value);
        }
    }

    /// <summary>控制 MAIN MENU 按钮显隐</summary>
    public void SetMainMenuVisible(bool visible)
    {
        if (mainMenuButton != null) mainMenuButton.SetActive(visible);
    }

    /// <summary>切换内容页并更新页签高亮</summary>
    public void ShowPage(int index)
    {
        for (int i = 0; i < pages.Length; i++)
        {
            if (pages[i] != null) pages[i].SetActive(i == index);
        }

        for (int i = 0; i < tabImages.Length; i++)
        {
            if (tabImages[i] != null)
                tabImages[i].color = (i == index) ? SelectedColor : NormalColor;
        }

        if (pageTitle != null && pageTitles != null && index < pageTitles.Length)
            pageTitle.text = pageTitles[index];
    }

    // UnityEvent 只能绑定无参方法，所以每个页签单独一个入口
    public void ShowGraphics() { ShowPage(0); }
    public void ShowAudio() { ShowPage(1); }
    public void ShowControls() { ShowPage(2); }
    public void ShowGameplay() { ShowPage(3); }

    /// <summary>应用（保存）。真正的落盘由 Presenter 做</summary>
    public void Apply() => ApplyRequested?.Invoke();

    /// <summary>MAIN MENU：先弹确认框，确认后才返回主菜单</summary>
    public void MainMenu()
    {
        if (GameRoot.Instance == null) return;
        GameRoot.Panels.Push(new ConfirmPanel());
    }

    /// <summary>恢复默认值。具体恢复成多少由 Model 决定，这里只发请求</summary>
    public void ResetDefaults() => ResetRequested?.Invoke();

    /// <summary>返回：如果运行在游戏框架里就关闭面板，否则直接隐藏自己</summary>
    public void Back()
    {
        if (GameRoot.Instance != null && GameRoot.IsAnyPanelOpen)
            GameRoot.Panels.Pop();
        else
            gameObject.SetActive(false);
    }
}
