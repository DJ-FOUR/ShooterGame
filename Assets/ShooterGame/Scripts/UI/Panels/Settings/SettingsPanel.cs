using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 设置面板的逻辑类。
/// 视图与交互都在 SettingsView 上，这里只负责声明面板身份，
/// 以及打开时根据场景决定是否显示 MAIN MENU。
/// </summary>
public class SettingsPanel : BasePanel
{
    public SettingsPanel() : base(new UIType("Panel/Settings")) { }

    public override void OnEnter()
    {
        if (Root == null) return;

        SettingsView view = Root.GetComponent<SettingsView>();
        if (view == null) return;

        bool inGame = SceneManager.GetActiveScene().name == "MainScene";
        view.SetMainMenuVisible(inGame);
    }
}
