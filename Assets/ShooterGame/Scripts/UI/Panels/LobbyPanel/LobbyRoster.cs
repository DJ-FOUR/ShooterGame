using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>房间内的玩家名单。复用大厅名牌样式，超过三人时可滚动查看。</summary>
internal sealed class LobbyRoster
{
    private const int RowHeight = 68;
    private const int VisibleRows = 3;
    private readonly List<PlayerNameplate> members = new();
    private readonly List<Row> rows = new();
    private readonly ScrollRect scroll;
    private readonly Text template;
    private readonly Sprite plate;
    public bool CanScroll => scroll.vertical;
    public float HalfHeight => scroll.viewport.sizeDelta.y / 2f;

    private sealed class Row
    {
        public RectTransform Root;
        public Text Role;
        public Text Name;
        public Text Self;
    }

    public LobbyRoster(Transform parent, Text playerName)
    {
        template = playerName;
        plate = playerName.transform.parent.GetComponent<Image>().sprite;
        var viewport = Rect("RoomMembers", parent, 0, 18, 478, RowHeight * VisibleRows);
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = Rect("Content", viewport, 0, 0, 478, 0);
        scroll.content.anchorMin = scroll.content.anchorMax = scroll.content.pivot = new Vector2(.5f, 1);
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = RowHeight;
    }

    public void SetVisible(bool visible)
    {
        scroll.gameObject.SetActive(visible);
        if (visible) return;
        members.Clear();
        scroll.StopMovement();
        scroll.content.anchoredPosition = Vector2.zero;
        foreach (var row in rows) row.Root.gameObject.SetActive(false);
    }

    public int Refresh(NetworkManager network)
    {
        // ConnectedClientsList 只供服务器使用。客户端从已生成的玩家对象读取相同的 ID。
        members.Clear();
        foreach (var obj in network.SpawnManager.SpawnedObjectsList)
        {
            if (obj.IsSpawned && obj.IsPlayerObject && obj.TryGetComponent(out PlayerNameplate player))
                members.Add(player);
        }
        members.Sort((a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));

        int count = members.Count;
        int visible = Mathf.Min(count, VisibleRows);
        scroll.viewport.sizeDelta = new Vector2(478, visible * RowHeight);
        scroll.content.sizeDelta = new Vector2(478, count * RowHeight);
        scroll.vertical = count > VisibleRows;
        float offset = Mathf.Clamp(scroll.content.anchoredPosition.y, 0, (count - visible) * RowHeight);
        scroll.content.anchoredPosition = new Vector2(0, offset);
        while (rows.Count < count) rows.Add(CreateRow(rows.Count));
        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            row.Root.gameObject.SetActive(i < count);
            if (i >= count) continue;
            var member = members[i];
            bool host = member.OwnerClientId == NetworkManager.ServerClientId;
            row.Role.text = host ? "房主" : "玩家";
            row.Role.color = host ? new Color32(255, 204, 64, 255) : new Color32(158, 207, 255, 255);
            string id = member.DisplayId;
            row.Name.text = string.IsNullOrEmpty(id) ? "同步中…" : id;
            row.Self.gameObject.SetActive(member.IsOwner);
        }
        return count;
    }

    private Row CreateRow(int index)
    {
        var root = Rect("Member" + index, scroll.content, 0, -(index + .5f) * RowHeight, 468, 62);
        root.anchorMin = root.anchorMax = new Vector2(.5f, 1);
        root.gameObject.AddComponent<Image>().sprite = plate;
        var self = Label("Self", root, 189, 58, 25);
        self.text = "我";
        self.color = new Color32(108, 242, 216, 255);
        var outline = self.gameObject.AddComponent<Outline>();
        outline.effectColor = self.color;
        outline.effectDistance = new Vector2(.6f, .6f);
        return new Row
        {
            Root = root,
            Role = Label("Role", root, -177, 86, 26),
            Name = Label("DisplayId", root, 9, 282, 32),
            Self = self
        };
    }

    private Text Label(string name, Transform parent, float x, float width, int size)
    {
        var label = Object.Instantiate(template, parent);
        label.name = name;
        label.rectTransform.anchoredPosition = new Vector2(x, -3);
        label.rectTransform.sizeDelta = new Vector2(width, 54);
        label.supportRichText = false;
        label.raycastTarget = false;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 16;
        label.resizeTextMaxSize = size;
        return label;
    }

    private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }
}
