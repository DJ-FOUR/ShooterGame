using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 设置面板的逻辑类（MVP 里的 P）。
/// 只做编排：View 的事件 → 改 Model → Model 通知 AudioManager 写 Mixer；
/// 打开时把 Model 的值灌回 View。它自己不碰 AudioMixer，也不碰 Slider。
/// </summary>
public class SettingsPanel : BasePanel
{
    private SettingsView view;
    private bool inGame;

    public SettingsPanel() : base(new UIType("Panel/Settings")) { }

    public override void OnEnter()
    {
        if (Root == null) return;

        view = Root.GetComponent<SettingsView>();
        if (view == null)
        {
            Debug.LogError("[设置] 预制体上没有挂 SettingsView");
            return;
        }

        // 先 - 再 +：面板实例会被缓存复用，重复打开不能叠加监听
        view.VolumeChanged -= OnVolumeChanged;
        view.VolumeChanged += OnVolumeChanged;

        view.ViewChanged -= OnViewChanged;
        view.ViewChanged += OnViewChanged;

        view.DifficultyChanged -= OnDifficultyChanged;
        view.DifficultyChanged += OnDifficultyChanged;

        view.ResetRequested -= OnResetRequested;
        view.ResetRequested += OnResetRequested;

        // 用 Model 里的真实值刷新界面（不会触发 onValueChanged）
        AudioSettings settings = GetSettings();
        if (settings != null) view.SetVolumeValues(settings);

        view.SetViewValues(ViewSettings.GetAll());

        inGame = SceneManager.GetActiveScene().name == "MainScene";
        var network = NetworkManager.Singleton;
        bool online = network != null && network.IsListening;
        PausesGame = inGame && !online;
        view.SetDifficulty(GameplaySettings.Level, inGame, inGame && online && !network.IsServer);
        view.SetMainMenuVisible(inGame);
    }

    public override void OnExit()
    {
        if (view != null)
        {
            view.VolumeChanged -= OnVolumeChanged;
            view.ViewChanged -= OnViewChanged;
            view.DifficultyChanged -= OnDifficultyChanged;
            view.ResetRequested -= OnResetRequested;
        }

        // 关面板时落盘，避免每拖动一次就写一次 PlayerPrefs
        AudioSettings settings = GetSettings();
        if (settings != null) settings.Save();

        ViewSettings.Save();
    }
    /// <summary>
    /// 改变声音事件具体
    /// </summary>
    /// <param name="channel"></param>
    /// <param name="value"></param>
    private void OnVolumeChanged(AudioChannel channel, float value)
    {
        AudioSettings settings = GetSettings();
        if (settings == null) return;

        // 改 Model → Model 触发 Changed → AudioManager.Apply 写 Mixer，声音立刻变
        settings.Set(channel, value);
    }

    private void OnResetRequested()
    {
        AudioSettings settings = GetSettings();
        if (settings != null)
        {
            settings.ResetToDefaults();
            if (view != null) view.SetVolumeValues(settings);   // 让滑块跟着回去
        }

        ViewSettings.ResetAll();
        if (view != null) view.SetViewValues(ViewSettings.GetAll());

        OnDifficultyChanged(0);
    }

    private void OnDifficultyChanged(int level)
    {
        if (inGame) return;
        GameplaySettings.Level = level;
        view.SetDifficulty(level);
    }

    /// <summary>视角滑块：写进存档，同时立刻改到场景里的相机上</summary>
    private void OnViewChanged(int index, float value)
    {
        ViewSettings.Set(index, value);
    }

    /// <summary>AudioManager 是常驻单例；场景里直接跑某个场景时它可能不存在</summary>
    private static AudioSettings GetSettings()
        => AudioManager.Instance != null ? AudioManager.Instance.Settings : null;
}
