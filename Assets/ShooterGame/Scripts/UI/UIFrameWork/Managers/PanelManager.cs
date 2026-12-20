using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 面板调度器：用栈记录打开顺序，负责调用生命周期、决定是否暂停。
/// 它不是 MonoBehaviour，由 GameRoot 创建并持有。
/// </summary>
public class PanelManager
{
    // 定义管理面板的栈
    private readonly Stack<BasePanel> stackPanel = new Stack<BasePanel>();
    // 定义生成UI面板实例的工具
    private readonly UIManager ui;
    /// <summary>
    /// 输入画布canvas作为为生成UI实例的父节点
    /// </summary>
    /// <param name="canvasRoot"></param>
    public PanelManager(Transform canvasRoot)
    {
        ui = new UIManager(canvasRoot);
    }
    //判断栈里面的状态
    public bool IsEmpty => stackPanel.Count == 0;
    public int Count => stackPanel.Count;

    /// <summary>栈顶面板，没有则为 null</summary>
    public BasePanel Top => stackPanel.Count > 0 ? stackPanel.Peek() : null;

    /// <summary>是否有模态面板打开（用于屏蔽本地玩家输入）</summary>
    public bool IsModalOpen
    {
        get
        {
            foreach (BasePanel panel in stackPanel)
                if (panel.IsModal) return true;
            return false;
        }
    }

    /// <summary>
    /// 打开面板，入栈
    /// </summary>
    /// <param name="panel"></param>
    public void Push(BasePanel panel)
    {
        if (panel == null) return;

        // ① 让当前栈顶暂停
        if (stackPanel.Count > 0)
            stackPanel.Peek().OnPause();

        // ② 取或创建UI实例
        GameObject go = ui.GetSingleUI(panel.UIInfo);
        if (go == null) return;

        // ③ 把实例交给面板
        panel.Bind(go);

        // ④ 入栈
        stackPanel.Push(panel);

        // ⑤ 打开
        panel.OnEnter();

        ApplyPause();
    }

    /// <summary>出栈：退出栈顶，关闭视图，恢复新的栈顶</summary>
    public void Pop()
    {
        if (stackPanel.Count == 0) return;

        BasePanel top = stackPanel.Peek();

        top.OnExit();
        CloseView(top);
        stackPanel.Pop();

        if (stackPanel.Count > 0)
            stackPanel.Peek().OnResume();

        ApplyPause();
    }

    /// <summary>
    /// 清空所有面板（切场景时调用）。
    /// 场景专属面板销毁实例，全局面板只隐藏保留缓存。
    /// </summary>
    public void PopAll()
    {
        while (stackPanel.Count > 0)
        {
            BasePanel top = stackPanel.Pop();
            top.OnExit();
            CloseView(top);
        }

        ApplyPause();
    }

    /// <summary>按面板类型关闭视图：场景专属销毁实例，全局面板隐藏复用</summary>
    private void CloseView(BasePanel panel)
    {
        if (panel.Root == null) return;

        if (panel.IsSceneScoped) ui.Destroy(panel.Root);
        else ui.Hide(panel.Root);
    }

    private float? timeScaleBeforePause;

    private void ApplyPause()
    {
        if (SceneManager.GetActiveScene().name == "MainScene")
        {
            foreach (var panel in stackPanel)
            {
                if (!panel.PausesGame) continue;
                timeScaleBeforePause ??= Time.timeScale;
                Time.timeScale = 0f;
                return;
            }
        }

        // 仅恢复本管理器暂停过的时间，开关设置不修改游戏速度。
        if (!timeScaleBeforePause.HasValue) return;
        Time.timeScale = timeScaleBeforePause.Value;
        timeScaleBeforePause = null;
    }
}
