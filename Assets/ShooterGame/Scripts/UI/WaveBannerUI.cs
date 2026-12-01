using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 波次提示横幅：订阅 GameEvents.WaveStarted，淡入显示"第 X 波"，停留一会儿再淡出。
/// 只负责显示，不认识波次系统。
/// </summary>
public class WaveBannerUI : MonoBehaviour
{
    [Header("显示")]
    public Text label;

    [Header("动画")]
    public float fadeInTime = 0.25f;
    public float stayTime = 1.2f;
    public float fadeOutTime = 0.5f;
    //调整显隐
    private CanvasGroup group;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;   // 不挡鼠标
    }

    void OnEnable()
    {
        GameEvents.WaveStarted += OnWaveStarted;
    }

    void OnDisable()
    {
        // 必须成对注销，否则面板/场景切换后会重复触发
        GameEvents.WaveStarted -= OnWaveStarted;
    }

    private void OnWaveStarted(int waveIndex, string waveName)
    {
        StopAllCoroutines();
        StartCoroutine(Play(waveName));
    }

    private IEnumerator Play(string waveName)
    {
        if (label != null) label.text = waveName;

        // 淡入（用 Realtime，面板暂停时也能正常播完）
        float t = 0f;
        while (t < fadeInTime)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Clamp01(t / fadeInTime);
            yield return null;
        }
        group.alpha = 1f;

        yield return new WaitForSecondsRealtime(stayTime);

        // 淡出
        t = 0f;
        while (t < fadeOutTime)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = 1f - Mathf.Clamp01(t / fadeOutTime);
            yield return null;
        }
        group.alpha = 0f;
    }
}
