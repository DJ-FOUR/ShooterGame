using UnityEngine;
using UnityEngine.EventSystems;

public sealed class WardrobePanel : MenuPanel
{
    public WardrobePanel(Canvas canvas) : base(canvas, "Panel/Wardrobe") { }
}

// 装扮和天赋共用主菜单的焦点管理，关闭时恢复原来的交互状态。
public class MenuPanel : BasePanel
{
    private CanvasGroup menu;
    private bool wasInteractable;

    public MenuPanel(Canvas canvas, string path) : base(new UIType(path))
    {
        IsSceneScoped = true;
        if (!canvas.TryGetComponent(out menu)) menu = canvas.gameObject.AddComponent<CanvasGroup>();
    }

    public override void OnEnter()
    {
        // 防止方向键把焦点移回背景菜单。
        wasInteractable = menu.interactable;
        menu.interactable = false;
        EventSystem.current?.SetSelectedGameObject(null);
    }

    public override void OnExit()
    {
        if (menu) menu.interactable = wasInteractable;
    }
}
