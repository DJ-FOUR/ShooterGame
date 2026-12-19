using Unity.Netcode.Components;

/// <summary>
/// 让 NetworkTransform 使用“所有者客户端权威”，而不是 NGO 默认的“服务器权威”。
/// 否则客户端动自己的 Rigidbody 时，下一 tick 就会被服务器下发的旧位置覆盖，表现为只能射击、不能移动/转向。
/// 每个玩家对象的 OwnerClientId 就是该玩家的连接端；房主自己的玩家 Owner 也是 Server。
/// </summary>
public class OwnerAuthoritativeNetworkTransform : NetworkTransform
{
    protected override bool OnIsServerAuthoritative()
    {
        // NetworkTransform.OnNetworkSpawn 会据此设置：
        // CanCommitToTransform = IsServerAuthoritative() ? IsServer : IsOwner;
        return false;
    }
}
