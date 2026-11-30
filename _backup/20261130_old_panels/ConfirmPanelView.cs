using UnityEngine;

/// <summary>
/// 确认框的视图脚本：挂在 ConfirmPanel 预制体根上。
/// NO 按钮 → Cancel：关掉确认框，回到设置面板
/// YES 按钮 → Confirm：返回主菜单
/// </summary>
public class ConfirmPanelView : MonoBehaviour
{
    /// <summary>NO：取消，回到上一层（设置面板）</summary>
    public void Cancel()
    {
        GameRoot.Panels.Pop();
    }

    /// <summary>YES：确认，清空所有面板并回主菜单</summary>
    public void Confirm()
    {
        GameRoot.BackToMenu();
    }
}
