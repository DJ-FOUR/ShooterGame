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

    /// <summary>
    /// 是否场景专属面板。
    /// true  ：关闭或切场景时直接销毁视图实例并清出缓存，适合只服务单个场景的局部面板；
    /// false ：只 SetActive(false)，实例留在缓存里，下次打开秒开，适合设置、确认框这类全局面板。
    /// 子类可在构造函数里设置为 true。
    /// </summary>
    public bool IsSceneScoped { get; set; }

    /// <summary>
    /// 是否模态面板。
    /// true ：打开时屏蔽本地玩家输入（设置面板、确认框）；
    /// false：纯信息覆盖层，不暂停、不挡输入（玩家数据面板）。
    /// 子类可在构造函数里设置。
    /// </summary>
    public bool IsModal { get; set; } = true;

    /// <summary>是否暂停游戏时间。单机对局打开设置时暂停，联机设置只拦截本机输入。</summary>
    public bool PausesGame { get; protected set; }

    /// <summary>
    /// 是否允许用 Esc 关闭。
    /// true ：Esc 正常关闭栈顶（设置面板、确认框）；
    /// false：Esc 无效，必须点面板里的按钮才能离开（结算面板）。
    /// </summary>
    public bool AllowEscapeClose { get; set; } = true;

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
