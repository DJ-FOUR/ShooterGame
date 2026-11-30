using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 设置面板的视图脚本。
/// 只负责界面交互：页签切换、滑块数值显示、按钮点击。
/// 真实的配置读写待接入。
/// </summary>
public class SettingsView : MonoBehaviour
{
    [Header("页签")]
    public GameObject[] pages;        // 4 个内容页
    public Image[] tabImages;         // 4 个页签的背景图（用于高亮）
    public Text pageTitle;            // 内容区顶部的标题
    public string[] pageTitles;       // 每个页的标题文字

    [Header("音频页")]
    public Slider[] audioSliders;     // Master / Music / SFX / UI
    public Text[] audioLabels;        // 右侧百分比文字

    private static readonly Color NormalColor = new Color(0.20f, 0.18f, 0.16f, 1f);
    private static readonly Color SelectedColor = new Color(0.85f, 0.68f, 0.35f, 1f);

    private void Start()
    {
        // 绑定滑块与百分比文字
        for (int i = 0; i < audioSliders.Length && i < audioLabels.Length; i++)
        {
            int index = i;
            audioSliders[i].onValueChanged.AddListener(value => OnSliderChanged(index, value));
            OnSliderChanged(index, audioSliders[i].value);
        }

        ShowPage(0);
    }

    private void OnSliderChanged(int index, float value)
    {
        if (index < audioLabels.Length && audioLabels[index] != null)
            audioLabels[index].text = Mathf.RoundToInt(value * 100f) + "%";
    }

    [Header("顶部按钮")]
    public GameObject mainMenuButton;   // MAIN MENU 按钮，只在游戏场景显示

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

    /// <summary>只打印日志，暂不修改任何数据</summary>
    public void Apply()
    {
        Debug.Log("[设置] 应用：这里将来写入配置并保存");
    }

    /// <summary>MAIN MENU：先弹确认框，确认后才返回主菜单</summary>
    public void MainMenu()
    {
        if (GameRoot.Instance == null) return;
        GameRoot.Panels.Push(new ConfirmPanel());
    }

    /// <summary>把音量滑块恢复到一个固定值（临时实现）</summary>
    public void ResetDefaults()
    {
        for (int i = 0; i < audioSliders.Length; i++)
        {
            if (audioSliders[i] != null) audioSliders[i].value = 0.8f;
        }
        Debug.Log("[设置] 恢复默认：已恢复默认值");
    }

    /// <summary>返回：如果运行在游戏框架里就关闭面板，否则直接隐藏自己</summary>
    public void Back()
    {
        if (GameRoot.Instance != null && GameRoot.IsAnyPanelOpen)
            GameRoot.Panels.Pop();
        else
            gameObject.SetActive(false);
    }
}
