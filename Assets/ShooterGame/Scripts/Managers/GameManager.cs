using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    [Header("单机玩家生成")]
    [Tooltip("单机模式在场景加载时生成的玩家预制体")]
    public GameObject playerPrefab;

    [Tooltip("玩家出生点；留空则用本物体的位置和朝向")]
    public Transform playerSpawnPoint;

    [Header("玩家 UI 引用（预制体引用不到场景 UI，生成后由这里绑定）")]
    public Text playerHealthText;
    public Image damageImage;
    public Slider playerHealthSlider;
    public Text scoresText;

    // 单机：生成并绑定后指向自建玩家。
    // 联机：晚绑定完成后指向 LocalClient.PlayerObject。
    // 它同时也充当“是否已经绑定”的标记。
    private GameObject localPlayer;

    /// <summary>
    /// 当前已经绑定到本地的玩家：单机是自建玩家，联机是 LocalClient.PlayerObject。
    /// 供数据面板等本地 UI 读取；尚未绑定时为 null。
    /// </summary>
    public GameObject LocalPlayer => localPlayer;

    private void Awake()
    {
        NetworkManager networkManager = NetworkManager.Singleton;

        // 联机模式下玩家已经由 NGO 在连接时生成。
        // 这里只负责单机，不能在 MainScene 再 Instantiate 一个。
        if (networkManager != null && networkManager.IsListening)
            return;

        // 单机：GameManager 还是负责创建玩家，然后走统一的绑定函数
        GameObject player = SpawnLocalPlayer();
        if (player != null)
            BindLocalPlayer(player);
    }

    private void Update()
    {
        // 已经绑定过就什么都不做；这个判断也保证 Update 里的轮询只生效一次
        if (localPlayer != null) return;

        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null ||
            !networkManager.IsListening ||
            networkManager.LocalClient == null)
        {
            return;
        }

        // 只找当前客户端自己的玩家对象，不能用 Tag 在所有玩家中随便找一个
        NetworkObject playerObject = networkManager.LocalClient.PlayerObject;
        if (playerObject == null || !playerObject.IsSpawned)
            return;

        // 保险：确保拿到的确实是本机拥有的对象
        if (!playerObject.IsOwner)
            return;

        // GameManager 只存在于 MainScene，Update 能跑到这里说明 MainScene 已加载。
        BindLocalPlayer(playerObject.gameObject);

        // 本地 HUD、相机、视角、准星都已在 BindLocalPlayer 中绑定好。
        // 最后才给这个联机的本地 Owner 解锁玩法。
        // 这个分支只处理 NGO 的本地玩家，单机仍保持 prefab 原有的组件启用状态。
        if (localPlayer == playerObject.gameObject)
        {
            PlayerNetworkSetup setup = playerObject.GetComponent<PlayerNetworkSetup>();
            if (setup != null)
            {
                setup.SetLocalGameplayEnabled(true);
                Debug.Log("[GameManager] 联机本地玩家绑定完成，已解锁本地玩法");
            }
            else
            {
                Debug.LogError("[GameManager] 联机本地玩家缺少 PlayerNetworkSetup，无法解锁输入");
            }
        }
    }

    /// <summary>单机：从预制体生成玩家，只负责创建和放置。</summary>
    private GameObject SpawnLocalPlayer()
    {
        if (playerPrefab == null)
        {
            Debug.LogWarning("[GameManager] 没有配置 playerPrefab，单机不会生成玩家");
            return null;
        }

        Transform point = playerSpawnPoint != null ? playerSpawnPoint : transform;

        // 只创建对象并返回，不在这里绑定 UI
        GameObject player = Instantiate(playerPrefab, point.position, point.rotation);
        player.name = "Player";
        return player;
    }

    /// <summary>
    /// 单机和联机共用的本地绑定入口：HUD、相机、视角、准星都只绑定本地 Owner。
    /// </summary>
    private void BindLocalPlayer(GameObject player)
    {
        if (player == null) return;

        // 幂等保护：同一个玩家重复调用不会重复绑定
        if (localPlayer == player) return;

        // 如果已有另一个本地玩家，不覆盖，避免误绑到远端玩家
        if (localPlayer != null)
        {
            Debug.LogWarning("[GameManager] 已绑定过本地玩家，忽略新的绑定请求");
            return;
        }
        // 玩家生命绑定UI
        MyPlayerHealth health = player.GetComponent<MyPlayerHealth>();
        if (health != null)
        {
            health.BindUI(playerHealthText, damageImage, playerHealthSlider);
        }
        else
        {
            Debug.LogError("[GameManager] 本地玩家缺少 MyPlayerHealth");
        }
        // 玩家得分绑定UI
        MyPlayerScores scores = player.GetComponent<MyPlayerScores>();
        if (scores != null)
        {
            scores.ScoresText = scoresText;
        }
        else
        {
            Debug.LogError("[GameManager] 本地玩家缺少 MyPlayerScores");
        }
        // 输入玩家位置方便相机跟随
        CameraFollow cameraFollow = FindObjectOfType<CameraFollow>();
        if (cameraFollow != null)
        {
            cameraFollow.SetTarget(player.transform);
        }
        else
        {
            Debug.LogError("[GameManager] 场景里没有 CameraFollow，无法绑定相机");
        }

        // 把同一个本地 Owner 交给视角控制器。
        // BindPlayer 会替代旧的 ResolvePlayer/Awake 按 Tag 找人。
        ViewModeController viewMode = FindObjectOfType<ViewModeController>();
        if (viewMode != null)
        {
            viewMode.BindPlayer(player);
        }
        else
        {
            Debug.LogError("[GameManager] 场景里没有 ViewModeController，无法绑定视角");
        }

        // 准星的显隐依赖本地玩家的死亡状态，也只能绑定这个本地 Owner。
        CrosshairView crosshair = FindObjectOfType<CrosshairView>();
        if (crosshair != null)
        {
            crosshair.BindPlayer(player);
        }
        else
        {
            Debug.LogError("[GameManager] 场景里没有 CrosshairView，无法绑定准星");
        }

        // 记录已经绑定的本地玩家。Update 下一帧看到它非空就不会再进来。
        localPlayer = player;
    }
}
