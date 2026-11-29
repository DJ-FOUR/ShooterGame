using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 设置面板（原 GlobalUI 的替代）。
/// 逻辑层：只负责"打开时会怎么"，不直接碰按钮。
/// </summary>
public class SettingsPanel : BasePanel
{
    public SettingsPanel() : base(new UIType("Panel/SettingsPanel")) { }

    public override void OnEnter()
    {
        if (Root == null) return;

        SettingsPanelView view = Root.GetComponent<SettingsPanelView>();
        if (view == null) return;

        // 返回主菜单的按钮只在游戏场景里显示
        bool inGame = SceneManager.GetActiveScene().name == "MainScene";
        view.SetBackVisible(inGame);
    }

    public override void OnExit()
    {
        // 关闭时如果需要保存音量等设置，写在这里
    }
}
