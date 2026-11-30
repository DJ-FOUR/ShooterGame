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

    /// <summary>当前是否有面板打开（玩家输入应被屏蔽）</summary>
    public static bool IsAnyPanelOpen =>
        Instance != null && Panels != null && !Panels.IsEmpty;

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
        //检测到“esc”按下
        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        // 已有设置面板就关闭最上方的面板
        if (!Panels.IsEmpty)
        {
            Panels.Pop();
            return;
        }
        //打开设置面板
        Panels.Push(new SettingsPanel());

    }

    /// <summary>返回主菜单：先清空面板，再切场景</summary>
    public static void BackToMenu()
    {
        if (Panels != null) Panels.PopAll();
        Time.timeScale = 1f;
        SceneManager.LoadScene("StartScene");
    }
}
