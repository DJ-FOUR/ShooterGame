using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

// 服务器在对局结束时打包，玩家退出后仍能查看当时的成绩。
public struct MatchScore : INetworkSerializeByMemcpy
{
    public int Number;
    public FixedString64Bytes Id;
    public Color32 Color;
    public int Points;
}

public sealed class MatchHud
{
    private readonly RectTransform root;
    private readonly RectTransform template;
    private readonly float spacing;
    private readonly List<TeamRow> rows = new();
    private PlayerNetworkSetup[] players;
    private float nextRefresh;

    public MatchHud(GameManager game)
    {
        PlayerNameplate.RosterChanged += InvalidateRoster;
        var health = (RectTransform)game.playerHealthText.transform.parent;
        template = Resources.Load<RectTransform>("Panel/TeamHealthRow");
        spacing = template.sizeDelta.y + 5;
        root = new GameObject("TeamHealth", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(health.parent, false);
        root.anchorMin = root.anchorMax = root.pivot = Vector2.zero;
        root.anchoredPosition = health.anchoredPosition;
        root.sizeDelta = template.sizeDelta;
        health.gameObject.SetActive(false);
    }

    private void InvalidateRoster() => players = null;

    public void Dispose() => PlayerNameplate.RosterChanged -= InvalidateRoster;

    public void Hide() => root.gameObject.SetActive(false);

    public void Refresh()
    {
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.15f;
        players ??= Object.FindObjectsByType<PlayerNetworkSetup>(FindObjectsSortMode.None);
        System.Array.Sort(players, (a, b) =>
            (a ? a.PlayerNumber : 0).CompareTo(b ? b.PlayerNumber : 0));
        int count = 0;
        foreach (var player in players)
        {
            if (!player || !player.IsSpawned || !player.HasStartPosition) continue;
            if (count == rows.Count) rows.Add(new TeamRow(template, root));
            rows[count++].UpdateHealth(player);
        }
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i].Panel;
            row.gameObject.SetActive(i < count);
            row.anchoredPosition = Vector2.up * ((count - i - 1) * spacing);
        }
        float height = ((RectTransform)root.parent).rect.height;
        root.localScale = Vector3.one * Mathf.Clamp((height - 105) / (spacing * Mathf.Max(1, count)), 0.3f, 1);
    }

    public static void ShowButton(GameManager game, UnityEngine.Events.UnityAction open)
    {
        var prefab = Resources.Load<Button>("Panel/ViewResults");
        var button = Object.Instantiate(prefab, game.scoresText.canvas.transform, false);
        button.name = prefab.name;
        button.onClick.AddListener(() =>
        {
            button.gameObject.SetActive(false);
            open();
        });
    }
}

// 战斗与结算使用同一套编号、昵称配色规则。布局和素材由两个预制体分别管理。
public sealed class TeamRow
{
    public readonly RectTransform Panel;
    private readonly Text number, id, value;
    private readonly Outline outline;
    private readonly Slider slider;

    public TeamRow(RectTransform template, Transform parent)
    {
        Panel = Object.Instantiate(template, parent, false);
        number = Panel.Find("Number").GetComponent<Text>();
        outline = number.GetComponent<Outline>();
        id = Panel.Find("DisplayId").GetComponent<Text>();
        slider = Panel.GetComponentInChildren<Slider>();
        value = Panel.Find(slider ? "PlayerHealth" : "Points").GetComponent<Text>();
    }

    private void SetPlayer(int index, Color color, string displayId)
    {
        number.text = "P" + index;
        number.color = color;
        // 深色睡衣的编号加浅色描边，保留玩家选择的原色。
        outline.effectColor = color.grayscale < 0.36f
            ? new Color(1, 0.96f, 0.84f, 0.95f) : new Color(0.05f, 0.08f, 0.14f);
        id.text = displayId;
    }

    public void UpdateHealth(PlayerNetworkSetup player)
    {
        SetPlayer(player.PlayerNumber, player.NumberColor, player.GetComponent<PlayerNameplate>().DisplayId);
        var health = player.GetComponent<MyPlayerHealth>();
        slider.maxValue = health.MaxHealth;
        slider.SetValueWithoutNotify(health.CurrentHealth);
        value.text = Mathf.CeilToInt(health.CurrentHealth).ToString();
    }

    public void ShowScore(MatchScore entry)
    {
        SetPlayer(entry.Number, entry.Color, entry.Id.ToString());
        value.text = entry.Points + " 分";
    }
}
