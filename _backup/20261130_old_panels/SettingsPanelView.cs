using UnityEngine;

/// <summary>
/// 设置面板的视图脚本：挂在预制体根上，只负责转发按钮点击。
/// 按钮的 OnClick 绑这里的方法。
/// </summary>
public class SettingsPanelView : MonoBehaviour
{
    public GameObject backButton;   // Inspector 里把 back 按钮拖进来

    public void SetBackVisible(bool visible)
    {
        if (backButton != null) backButton.SetActive(visible);
    }

    /// <summary>done 按钮：关闭面板</summary>
    public void Close()
    {
        GameRoot.Panels.Pop();
    }

    /// <summary>back 按钮：先弹确认框，确认后才回主菜单</summary>
    public void Menu()
    {
        GameRoot.Panels.Push(new ConfirmPanel());
    }
}
