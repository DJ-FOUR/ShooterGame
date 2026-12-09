using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 一条伤害跳字。只负责“播放动画”，不负责生成、定位和回收。
/// 由 DamagePopupSpawner 通过对象池复用。
/// 普通伤害：白色小字；暴击：红色大字 + 出现时更大。
/// </summary>
public class DamagePopup : MonoBehaviour
{
    [Header("通用")]
    [SerializeField] private Text label;               // 显示数字的文字
    [SerializeField] private float duration = 0.8f;    // 整条动画时长
    [SerializeField] private float riseDistance = 70f; // 向上飘多少像素

    [Header("普通伤害")]
    [SerializeField] private int normalFontSize = 36;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private float normalStartScale = 1.4f;

    [Header("暴击")]
    [SerializeField] private int critFontSize = 54;
    [SerializeField] private Color critColor = new Color(1f, 0.29f, 0.24f, 1f);  // 红
    [SerializeField] private float critStartScale = 1.9f;

    /// <summary>动画播完时通知外部，用于把对象还回池子</summary>
    public event Action<DamagePopup> Finished;

    private RectTransform rect;
    private Color activeColor = Color.white;
    private bool refsReady;

    /// <summary>播放一次：anchoredPos 是相对画布中心的位置</summary>
    public void Play(Vector2 anchoredPos, int amount, bool isCrit)
    {
        EnsureRefs();

        StopAllCoroutines();          // 池对象复用，防止上一次动画还在跑
        gameObject.SetActive(true);

        rect.anchoredPosition = anchoredPos;

        activeColor = isCrit ? critColor : normalColor;
        float startScale = isCrit ? critStartScale : normalStartScale;

        if (label != null)
        {
            label.text = amount.ToString();
            label.fontSize = isCrit ? critFontSize : normalFontSize;
            label.color = activeColor;
        }

        StartCoroutine(Animate(startScale));
    }

    private void EnsureRefs()
    {
        if (refsReady) return;

        rect = transform as RectTransform;
        if (label == null) label = GetComponentInChildren<Text>(true);

        refsReady = true;
    }

    private IEnumerator Animate(float startScale)
    {
        Vector2 start = rect.anchoredPosition;

        float t = 0f;
        while (t < duration)
        {
            // 用 unscaledDeltaTime：设置面板把 timeScale 设成 0 时也能播完
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);

            // 上升：先快后慢
            float eased = 1f - (1f - k) * (1f - k);
            rect.anchoredPosition = start + Vector2.up * (riseDistance * eased);

            // 淡出：后半段才开始
            float alpha = k < 0.5f ? 1f : Mathf.Lerp(1f, 0f, (k - 0.5f) * 2f);
            if (label != null)
                label.color = new Color(activeColor.r, activeColor.g, activeColor.b, alpha);

            // 缩放：从 startScale 弹回 1
            rect.localScale = Vector3.one * Mathf.Lerp(startScale, 1f, Mathf.Min(1f, k * 3f));

            yield return null;
        }

        gameObject.SetActive(false);
        Finished?.Invoke(this);
    }
}
