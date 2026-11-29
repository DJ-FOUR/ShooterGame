using UnityEngine;

/// <summary>
/// 所有 UI 面板的逻辑基类，是 UI 面板的抽象概念。
/// 存储了UI的信息UIInfo和实例出来的对象Root
/// </summary>
public abstract class BasePanel
{
    /// <summary>UI 信息（名字 + 资源路径）</summary>
    public UIType UIInfo { get; private set; }

    /// <summary>实例化出来的视图对象（由管理器绑定）</summary>
    public GameObject Root { get; private set; }
    protected BasePanel(UIType type)
    {
        UIInfo = type;
    }

    /// <summary>由管理器调用：把视图交给面板</summary>
    public void Bind(GameObject root)
    {
        Root = root;
    }

    /// <summary>UI 进入时执行（每次打开都会调用）</summary>
    public virtual void OnEnter() { }

    /// <summary>被上层面板盖住时执行</summary>
    public virtual void OnPause() { }

    /// <summary>上层面板关闭、重新露出时执行</summary>
    public virtual void OnResume() { }

    /// <summary>UI 退出时执行</summary>
    public virtual void OnExit() { }
}
