using UnityEngine;

/// <summary>
/// 确认框的逻辑类：只是一个空壳，打开时不需要额外处理。
/// 具体行为在 ConfirmPanelView 里。
/// </summary>
public class ConfirmPanel : BasePanel
{
    public ConfirmPanel() : base(new UIType("Panel/ConfirmPanel")) { }
}
