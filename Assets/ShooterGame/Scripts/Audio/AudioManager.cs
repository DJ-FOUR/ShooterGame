using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// Service：把 0~1 的线性值翻译成 dB 写进 Mixer。
/// 全项目只有这一个地方碰 AudioMixer。
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [SerializeField] private AudioMixer mixer;   // 拖 MasterMixer 进来

    // 参数名集中管理：拼错不会报错，只会静默失效
    private const string MasterParam = "masterVol";
    private const string MusicParam = "musicVol";
    private const string SfxParam = "sfxVol";

    private const float MinDecibel = -80f;   // Mixer 的静音下限

    public AudioSettings Settings { get; private set; }

    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        Settings = new AudioSettings();
        Settings.Load();

        // 建立唯一一条“数据变了 → 声音变”的通道
        Settings.Changed += Apply;
        menuMusic = GetComponent<AudioSource>();
        SceneManager.sceneLoaded += UpdateMusic;
    }

    private AudioSource menuMusic;

    private void Start()
    {
        // 在混音器初始化完成后应用玩家保存的音量。
        if (Instance == this) ApplyAll();
    }

    private void UpdateMusic(Scene scene, LoadSceneMode mode)
    {
        if (!menuMusic) return;
        if (scene.name == "StartScene" || scene.name == "LobbyScene")
        {
            if (!menuMusic.isPlaying) menuMusic.Play();
        }
        else if (menuMusic.isPlaying) menuMusic.Stop();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= UpdateMusic;
        if (Instance == this && Settings != null) Settings.Changed -= Apply;
    }

    public void ApplyAll()
    {
        // 按 Model 里的通道数量循环，不要写死 4
        for (int i = 0; i < Settings.Count; i++)
            Apply((AudioChannel)i, Settings.Get((AudioChannel)i));
    }

    private void Apply(AudioChannel channel, float linear)
    {
        if (mixer == null)
        {
            Debug.LogError("[Audio] AudioManager 没有指定 AudioMixer");
            return;
        }

        string param = channel switch
        {
            AudioChannel.Master => MasterParam,
            AudioChannel.Music => MusicParam,
            _ => SfxParam,     // Sfx
        };

        mixer.SetFloat(param, LinearToDecibel(linear));
    }

    /// <summary>0~1 → dB。0 要单独处理，Mathf.Log10(0) 是 -∞</summary>
    public static float LinearToDecibel(float linear)
        => linear <= 0.0001f ? MinDecibel : Mathf.Log10(linear) * 20f;

    /// <summary>dB → 0~1，从 Mixer 读回或用存档值反推时用</summary>
    public static float DecibelToLinear(float decibel)
        => decibel <= MinDecibel ? 0f : Mathf.Pow(10f, decibel / 20f);
}