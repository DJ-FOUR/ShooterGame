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

    [Header("视角页")]
    public Slider[] viewSliders;      // FOV / 俯视大小 / 过渡时长 / 灵敏度，顺序必须和 ViewSettings 一致
    public Text[] viewLabels;         // 右侧数值文字
    public string[] viewFormats;      // 每个滑块的显示格式，例如 "{0:F0}°"

    [Header("玩法页")]
    public Button[] difficultyButtons;
    public Text difficultyLabel;

    [Header("顶部按钮")]
    public GameObject mainMenuButton; // MAIN MENU 按钮，只在游戏场景显示

    /// <summary>
    /// 音量滑块拖动事件
    /// </summary>
    public event Action<AudioChannel, float> VolumeChanged;

    /// <summary>视角滑块拖动事件：（ViewSettings 下标, 新值）</summary>
    public event Action<int, float> ViewChanged;

    public event Action<int> DifficultyChanged;

    /// <summary>
    /// 玩家点击恢复默认事件
    /// </summary>
    public event Action ResetRequested;

    private static readonly Color NormalColor = new Color(0.16f, 0.24f, 0.34f, 1f);
    private static readonly Color SelectedColor = new Color(0.14f, 0.43f, 0.50f, 1f);

    private void Start()
    {
        for (int i = 0; i < audioSliders.Length; i++)
        {
            // 预制体里如果还留着空槽，直接跳过，别在这里空引用
            if (audioSliders[i] == null) continue;

            int index = i;
            audioSliders[i].onValueChanged.AddListener(value => OnSliderChanged(index, value));
            UpdateLabel(index, audioSliders[i].value);
        }

        for (int i = 0; i < viewSliders.Length; i++)
        {
            if (viewSliders[i] == null) continue;

            int index = i;
            viewSliders[i].onValueChanged.AddListener(value => OnViewSliderChanged(index, value));
            UpdateViewLabel(index, viewSliders[i].value);
        }

        for (int i = 0; i < difficultyButtons.Length; i++)
        {
            int level = i;
            difficultyButtons[i].onClick.AddListener(() => DifficultyChanged?.Invoke(level));
        }

        ShowPage(0);
    }

    public void SetDifficulty(int level, bool locked = false, bool client = false)
    {
        difficultyLabel.text = client ? "难度（由房主设置）" : locked ? "难度（已锁定）" : "难度";
        for (int i = 0; i < difficultyButtons.Length; i++)
        {
            Button button = difficultyButtons[i];
            button.gameObject.SetActive(!client);
            button.interactable = !locked;
            button.image.color = i == level ? SelectedColor : NormalColor;
        }
    }

    /// <summary>
    /// 滑块变化触发事件并更改后方文字
    /// </summary>
    /// <param name="index"></param>
    /// <param name="value"></param>
    private void OnSliderChanged(int index, float value)
    {
        UpdateLabel(index, value);
        VolumeChanged?.Invoke((AudioChannel)index, value);
    }
    //单纯更新滑动条右侧百分比文字
    private void UpdateLabel(int index, float value)
    {
        if (audioLabels == null || index >= audioLabels.Length) return;
        if (audioLabels[index] == null) return;
        audioLabels[index].text = Mathf.RoundToInt(value * 100f) + "%";
    }

    /// <summary>由 Presenter 调用：把 Model 里的真实值灌进滑块。</summary>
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

    /// <summary>视角滑块变化：更新数字并把事件抛给 Presenter</summary>
    private void OnViewSliderChanged(int index, float value)
    {
        UpdateViewLabel(index, value);
        ViewChanged?.Invoke(index, value);
    }

    private void UpdateViewLabel(int index, float value)
    {
        if (viewLabels == null || index >= viewLabels.Length) return;
        if (viewLabels[index] == null) return;

        string format = (viewFormats != null && index < viewFormats.Length) ? viewFormats[index] : "{0:F1}";
        viewLabels[index].text = string.Format(format, value);
    }

    /// <summary>由 Presenter 调用：把存档里的视角值灌进滑块（不触发事件）</summary>
    public void SetViewValues(float[] values)
    {
        if (values == null) return;

        for (int i = 0; i < viewSliders.Length && i < values.Length; i++)
        {
            if (viewSliders[i] == null) continue;

            viewSliders[i].SetValueWithoutNotify(values[i]);
            UpdateViewLabel(i, values[i]);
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
