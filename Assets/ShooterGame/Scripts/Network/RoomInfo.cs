using System;

[Serializable]
public class RoomInfo
{
    // 游戏标识，防止识别到其他游戏的房间
    public string gameId = "ToyRoom";

    // 联机协议版本
    public int protocolVersion = 1;

    // 房间名称
    public string roomName;

    // 房主名称
    public string hostName;

    // 当前人数
    public int currentPlayers;

    // 最大人数
    public int maxPlayers;

    // 游戏端口
    public int gamePort = 7777;

    // 是否正在游戏
    public bool isPlaying;

    // 是否允许加入
    public bool canJoin;

    // 房主IP，由客户端接收UDP消息时获取
    [NonSerialized]
    public string hostIP;

    // 最后一次收到房间消息的时间
    [NonSerialized]
    public float lastSeenTime;
}