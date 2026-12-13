using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 全局宿主：常驻场景，持有面板管理器。
/// 挂在 StartScene 的一个空物体上，Awake 里 DontDestroyOnLoad，
/// 这样切场景时面板系统不会丢。
/// </summary>
public class GameRoot : MonoBehaviour
{
    public static GameRoot Instance { get; private set; }
    public static PanelManager Panels { get; private set; }

    /// <summary>当前是否有面板打开</summary>
    public static bool IsAnyPanelOpen =>
        Instance != null && Panels != null && !Panels.IsEmpty;

    /// <summary>是否有模态面板打开（玩家输入应被屏蔽）。数据面板这类覆盖层不算</summary>
    public static bool IsModalPanelOpen =>
        Instance != null && Panels != null && Panels.IsModalOpen;

    [SerializeField] private Transform canvasRoot;   // 面板的画布（GlobalCanvas）

    void Awake()
    {
        // 切回 StartScene 时会再生成一个 GameRoot，这里把自己销毁，保证全局只有一份
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);   // 整棵子树常驻（包含 GlobalCanvas）
        //设置这个面板管理器生成的面板在哪个画布下
        Panels = new PanelManager(canvasRoot);      

        // 切场景时统一清理面板：场景专属的销毁实例，全局的只隐藏
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    /// <summary>场景加载完成后清理面板，避免上个场景的面板残留到新场景</summary>
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Panels != null) Panels.PopAll();
    }

    void Update()
    {
        // Tab：只在游戏场景里开关玩家数据面板
        if (Input.GetKeyDown(KeyCode.Tab))
            ToggleStatsPanel();

        //检测到“esc”按下
        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        // 已有面板就关闭最上方的面板（结算面板不允许 Esc 关闭）
        if (!Panels.IsEmpty)
        {
            if (Panels.Top.AllowEscapeClose) Panels.Pop();
            return;
        }
        //打开设置面板
        Panels.Push(new SettingsPanel());

    }

    /// <summary>Tab 开关数据面板：已开就关；没开且当前没有别的面板才打开</summary>
    private void ToggleStatsPanel()
    {
        if (SceneManager.GetActiveScene().name != "MainScene") return;   // 只在游戏场景生效

        if (Panels.Top is StatsPanel)
        {
            Panels.Pop();
            return;
        }

        if (Panels.IsEmpty)
            Panels.Push(new StatsPanel());
    }

    /// <summary>返回主菜单：先清空面板，再切场景</summary>
    public static void BackToMenu()
    {
        if (Panels != null) Panels.PopAll();
        Time.timeScale = 1f;
        SceneManager.LoadScene("StartScene");
    }
}
