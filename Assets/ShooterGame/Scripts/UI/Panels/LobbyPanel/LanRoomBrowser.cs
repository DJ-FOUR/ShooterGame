using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class LanRoomBrowser : MonoBehaviour
{
    public Button direct, back, refresh;
    public Text summary, empty, hint;
    public ScrollRect scroll;
    public LanRoomRow rowPrefab;

    private readonly List<LanRoomRow> rows = new();
    private LanRoomManager manager;
    private LanDiscoveryClient client;
    private Action<RoomInfo> onJoin;
    private float nextRefresh, showEmptyAt, errorUntil;

    public void Initialize(LanRoomManager rooms, Action<RoomInfo> join)
    {
        manager = rooms;
        client = rooms.GetComponent<LanDiscoveryClient>();
        onJoin = join;
        refresh.onClick.AddListener(() =>
        {
            client.RefreshNow();
            BeginRefresh();
        });
    }

    private void OnEnable()
    {
        if (!manager) return;
        manager.OnRoomListChanged += Render;
        manager.StartSearch();
        scroll.StopMovement();
        scroll.content.anchoredPosition = Vector2.zero;
        BeginRefresh();
    }

    private void OnDisable()
    {
        if (!manager) return;
        manager.OnRoomListChanged -= Render;
        manager.StopSearch();
        errorUntil = 0;
    }

    private void BeginRefresh()
    {
        nextRefresh = Time.unscaledTime + 1f;
        showEmptyAt = Time.unscaledTime + 2.5f;
        refresh.interactable = false;
        Render();
    }

    public void ShowFailure()
    {
        errorUntil = Time.unscaledTime + 4f;
        hint.text = "连接失败，请刷新后重试";
    }

    private void Update()
    {
        if (!refresh.interactable && Time.unscaledTime >= nextRefresh)
            refresh.interactable = true;
        if (showEmptyAt > 0 && Time.unscaledTime >= showEmptyAt)
        {
            showEmptyAt = 0;
            UpdateStatus();
        }
        if (errorUntil > 0 && Time.unscaledTime >= errorUntil)
        {
            errorUntil = 0;
            UpdateStatus();
        }
    }

    private void UpdateStatus()
    {
        int count = manager.Rooms.Count;
        summary.text = $"{count} 个房间";
        empty.gameObject.SetActive(count == 0);
        empty.text = !client.IsSearching ? "搜房启动失败" :
            showEmptyAt > 0 ? "正在搜索附近的房间…" : "暂未发现房间";
        if (errorUntil > 0) return;
        hint.text = count == 0 ? "请确认与房主在同一局域网" :
            scroll.vertical ? "滚动查看更多房间" : "每 2 秒自动搜索";
    }

    private void Render()
    {
        int i = 0;
        float height = ((RectTransform)rowPrefab.transform).rect.height;
        float stride = height + 8f;
        foreach (var room in manager.Rooms.Values)
        {
            if (i == rows.Count)
            {
                var row = Instantiate(rowPrefab, scroll.content);
                row.Initialize(onJoin);
                rows.Add(row);
            }
            var item = rows[i];
            item.gameObject.SetActive(true);
            ((RectTransform)item.transform).anchoredPosition = new Vector2(0, -i * stride);
            item.Bind(room);
            i++;
        }
        for (int j = i; j < rows.Count; j++) rows[j].gameObject.SetActive(false);

        float size = Mathf.Max(0, i * stride - 8);
        scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size);
        float limit = Mathf.Max(0, size - scroll.viewport.rect.height);
        scroll.vertical = limit > 0;
        scroll.content.anchoredPosition = new Vector2(0, Mathf.Clamp(scroll.content.anchoredPosition.y, 0, limit));
        UpdateStatus();
    }
}
