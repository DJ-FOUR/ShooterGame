using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class MyPlayerScores : NetworkBehaviour
{
    public Text ScoresText;             //应用到UI文本
    public static int Scores = 0;       //
    public float PunchSize = 0.3f;      //放大增量
    public float PunchDuration = 0.2f;  //回落时长

    private int formerScore;
    private RectTransform scoresRect;
    private Coroutine punch;

    // 联机时每个玩家独立计分，只有服务器和该玩家可读。
    private readonly NetworkVariable<int> networkScore = new(
        0, NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);

    public int ServerScore => networkScore.Value;

    public override void OnNetworkSpawn()
    {
        if (!IsOwner) return;
        networkScore.OnValueChanged += OnScoreChanged;
        RefreshScore(networkScore.Value);
    }

    public override void OnNetworkDespawn()
    {
        networkScore.OnValueChanged -= OnScoreChanged;
    }

    public void AddScore(int amount)
    {
        if (!IsSpawned || !IsServer || amount <= 0) return;
        networkScore.Value += amount;
    }

    private void OnScoreChanged(int previous, int current)
    {
        if (IsOwner) RefreshScore(current);
    }

    public void BindUI(Text text)
    {
        if (IsSpawned && !IsOwner) return;
        ScoresText = text;
        CacheScoreRect();
        RefreshScore(IsSpawned ? networkScore.Value : Scores);
    }

    // Start is called before the first frame update
    void Start()
    {
        formerScore = IsSpawned && IsOwner ? networkScore.Value : Scores;
        CacheScoreRect();
    }

    private void CacheScoreRect()
    {
        // Text 是 Unity 对象，尚未绑定或被销毁时与 null 比较都为 true
        scoresRect = ScoresText != null ? ScoresText.rectTransform : null;
    }

    // Update is called once per frame
    void Update()
    {
        if (!IsSpawned) RefreshScore(Scores);
    }

    private void RefreshScore(int value)
    {
        // 尚未绑定 HUD（包括远端副本）时保持静默，不访问空 UI
        if (ScoresText == null)
        {
            scoresRect = null;
            return;
        }

        // ScoresText 可能在 Start 之后才由 GameManager 绑定，空时重新补取
        if (scoresRect == null)
            CacheScoreRect();
        if (scoresRect == null) return;

        //分数变化
        if (value != formerScore)
        {
            if (punch != null) StopCoroutine(punch);
            punch = StartCoroutine(ScorePunch());
            formerScore = value;
        }
        ScoresText.text = value.ToString();
    }

    IEnumerator ScorePunch()
    {
        float t = 0f;
        while (t < PunchDuration && scoresRect != null)
        {
            t += Time.deltaTime;
            float s = 1f + PunchSize * (1f - Mathf.SmoothStep(0f, 1f, t / PunchDuration));
            if (scoresRect != null) scoresRect.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        if (scoresRect != null) scoresRect.localScale = Vector3.one;
        punch = null;
    }
}
