using UnityEngine;
using UnityEngine.EventSystems;

public sealed class WardrobePanel : BasePanel
{
    private CanvasGroup menu;
    private bool wasInteractable;

    public WardrobePanel(Canvas canvas) : base(new UIType("Panel/Wardrobe"))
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
