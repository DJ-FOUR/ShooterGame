using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class LanRoomRow : MonoBehaviour
{
    public Text roomName, host, players, actionLabel;
    public Button join;
    private RoomInfo room;
    private Action<RoomInfo> onJoin;

    public void Initialize(Action<RoomInfo> callback)
    {
        onJoin = callback;
        join.onClick.AddListener(() => onJoin(room));
    }

    public void Bind(RoomInfo value)
    {
        room = value;
        roomName.text = Title(value);
        host.text = "房主  " + Clean(value.hostName, value.hostIP);
        players.text = value.maxPlayers > 0
            ? $"{value.currentPlayers} / {value.maxPlayers}" : $"{value.currentPlayers} 人";
        bool full = value.maxPlayers > 0 && value.currentPlayers >= value.maxPlayers;
        join.interactable = value.canJoin && !value.isPlaying && !full;
        actionLabel.text = value.isPlaying ? "游戏中" : full ? "已满" : value.canJoin ? "加入" : "暂关闭";
        actionLabel.color = join.interactable ? new Color32(61, 40, 23, 255) : Color.white;
    }

    public static string Title(RoomInfo room) => Clean(room.roomName, "局域网房间");

    private static string Clean(string text, string fallback)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        text = text.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
        return text.Length <= 12 ? text : text.Substring(0, char.IsHighSurrogate(text[10]) ? 10 : 11) + "…";
    }
}
