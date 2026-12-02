using System;
using UnityEngine;

/// <summary>三个音频通道，顺序必须和设置面板里滑块的顺序一致（已去掉“界面音量”）</summary>
public enum AudioChannel { Master = 0, Music = 1, Sfx = 2 }

/// <summary>
/// Model：只存 0~1 的音量值，负责存读和“值变了”的通知。
/// 不认识 Slider，也不认识 AudioMixer。
/// </summary>
[Serializable]
public class AudioSettings
{
    private static readonly string[] Keys = { "audio.master", "audio.music", "audio.sfx" };

    private static readonly float[] Defaults = { 0.70f, 0.60f, 0.80f };

    private readonly float[] values = (float[])Defaults.Clone();

    /// <summary>通道数量。UI 里滑块多了会越界，用它兜底</summary>
    public int Count => values.Length;

    /// <summary>任意通道变化时触发，参数是 (通道, 0~1 的新值)</summary>
    public event Action<AudioChannel, float> Changed;

    public float Get(AudioChannel channel) => values[(int)channel];

    /// <summary>改值并通知，这就是“实时生效”的入口</summary>
    public void Set(AudioChannel channel, float value)
    {
        int index = (int)channel;
        if (index < 0 || index >= values.Length) return;   // UI 和 Model 对不上时别崩

        float clamped = Mathf.Clamp01(value);
        values[index] = clamped;
        Changed?.Invoke(channel, clamped);
    }

    /// <summary>启动时从存档读，不触发通知（此时还没人监听）</summary>
    public void Load()
    {
        for (int i = 0; i < values.Length; i++)
            values[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(Keys[i], Defaults[i]));
    }

    public void Save()
    {
        for (int i = 0; i < values.Length; i++)
            PlayerPrefs.SetFloat(Keys[i], values[i]);
        PlayerPrefs.Save();
    }

    public void ResetToDefaults()
    {
        for (int i = 0; i < values.Length; i++)
            Set((AudioChannel)i, Defaults[i]);
    }
}