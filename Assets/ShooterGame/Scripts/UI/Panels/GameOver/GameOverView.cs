using UnityEngine;
using TMPro;

/// <summary>
/// 结算面板的视图：挂在 GameOver 预制体根上。
/// 只管显示，判定和打开时机由 GameOverWatcher 负责。
///
/// 预制体结构（视觉部分全部在预制体里调，这里只负责改文字和标题颜色）：
///   Box / Title   —— VICTORY 或 DEFEAT
///   Box / Score   —— 只显示分数数字
///   Btn_Menu      —— 铺满全屏，点任意位置返回主菜单
/// </summary>
public class GameOverView : MonoBehaviour
{
    [Header("文本")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text scoreText;

    [Header("标题配色")]
    [SerializeField] private Color victoryColor = Color.white;
    [SerializeField] private Color defeatColor = new Color(0.811f, 0.057f, 0.057f);

    /// <summary>由 Panel 调用：把结果灌进界面</summary>
    public void Show(bool victory, int score)
    {
        if (titleText != null)
        {
            titleText.text = victory ? "VICTORY" : "DEFEAT";
            titleText.color = victory ? victoryColor : defeatColor;
        }

        // Score 只放数字，前面不再加说明文字（排版交给预制体）
        if (scoreText != null)
            scoreText.text = score.ToString();
    }

    public void ShowTeam(MatchScore[] results)
    {
        scoreText.gameObject.SetActive(false);
        var stars = (RectTransform)transform.Find("Score Stars");
        var hint = GetComponentInChildren<UnityEngine.UI.Text>(true);
        var template = Resources.Load<RectTransform>("Panel/TeamScoreRow");
        float step = Mathf.Min(template.sizeDelta.y + 10, 500f / Mathf.Max(1, results.Length));
        float top = step * results.Length / 2 - 65;
        titleText.rectTransform.anchoredPosition = Vector2.up * (top + 161);
        stars.anchoredPosition = Vector2.up * (top + 44);
        hint.rectTransform.anchoredPosition = Vector2.down * (top + 200);
        var heading = Instantiate(hint, stars, false);
        heading.rectTransform.anchoredPosition = Vector2.zero;
        heading.text = "本局得分";
        heading.raycastTarget = false;
        heading.color = new Color(1f, 0.82f, 0.5f);

        for (int i = 0; i < results.Length; i++)
        {
            var row = new TeamRow(template, transform);
            row.Panel.anchoredPosition = Vector2.up * (top - (i + 0.5f) * step);
            row.Panel.localScale = Vector3.one * Mathf.Min(1, (step - 5) / template.sizeDelta.y);
            row.ShowScore(results[i]);
        }
    }

    /// <summary>全屏按钮：点任意位置返回主界面</summary>
    public void OnClickBackToMenu()
    {
        GameRoot.BackToMenu(this);
    }
}
