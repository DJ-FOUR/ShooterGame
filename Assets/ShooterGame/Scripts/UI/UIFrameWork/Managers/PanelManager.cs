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

    /// <summary>出栈：退出栈顶，隐藏视图，恢复新的栈顶</summary>
    public void Pop()
    {
        if (stackPanel.Count == 0) return;

        BasePanel top = stackPanel.Peek();

        top.OnExit();
        ui.Hide(top.Root);
        stackPanel.Pop();

        if (stackPanel.Count > 0)
            stackPanel.Peek().OnResume();

        ApplyPause();
    }

    /// <summary>清空所有面板（切场景前调用）</summary>
    public void PopAll()
    {
        while (stackPanel.Count > 0) Pop();
    }

    /// <summary>只有"在游戏场景 + 有面板"才暂停</summary>
    private void ApplyPause()
    {
        bool inGame = SceneManager.GetActiveScene().name == "MainScene";
        Time.timeScale = (inGame && stackPanel.Count > 0) ? 0f : 1f;
    }
}
