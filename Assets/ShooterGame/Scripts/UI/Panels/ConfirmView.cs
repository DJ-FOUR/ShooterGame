using UnityEngine;

/// <summary>
/// 确认框的视图：挂在 Confirm 预制体根上。
/// 是 → 返回主菜单；否 → 关闭确认框回到设置。
/// </summary>
public class ConfirmView : MonoBehaviour
{
    public void Confirm()
    {
        GameRoot.BackToMenu();
    }

    public void Cancel()
    {
        GameRoot.Panels.Pop();
    }
}
