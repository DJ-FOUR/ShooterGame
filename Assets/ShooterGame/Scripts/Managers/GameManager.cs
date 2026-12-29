using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    [Header("玩家生成")]
    [Tooltip("单机玩家预制体")]
    public GameObject playerPrefab;

    [Tooltip("出生区域中心和相机偏移参考点；留空则用本物体的位置和朝向")]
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
    private PlayerConfig soloConfig; // 本局独立副本，不改动共享资源
    private WeaponConfig soloWeapon;

    /// <summary>
    /// 当前已经绑定到本地的玩家：单机是自建玩家，联机是 LocalClient.PlayerObject。
    /// 供数据面板等本地 UI 读取；尚未绑定时为 null。
    /// </summary>
    public GameObject LocalPlayer => localPlayer;

    private bool bindingFailed;
    private int nextPlayerNumber = 1;
    private Transform Origin => playerSpawnPoint != null ? playerSpawnPoint : transform;

    [Header("出生点（相对 PlayerSpawnPoint 的世界 X、Z 偏移，单位米）")]
    [SerializeField] private Vector2[] spawnOffsets =
    {
        new Vector2(-2.5f, -2.5f), new Vector2(0, -2.5f), new Vector2(2.5f, -2.5f),
        new Vector2(-2.5f, 0), Vector2.zero, new Vector2(2.5f, 0),
        new Vector2(-2.5f, 2.5f), new Vector2(0, 2.5f), new Vector2(2.5f, 2.5f)
    };

    private void Awake()
    {
        // 静态分数会跨场景保留，只在新一局初始化时清零。
        MyPlayerScores.Scores = 0;
        if (scoresText != null) scoresText.text = "0";

        var network = NetworkManager.Singleton;
        if (network != null && network.IsListening) return;

        if (playerPrefab == null || !TryPickPosition(null, out Vector3 position))
        {
            Debug.LogError("[GameManager] 缺少玩家预制体或可用出生点", this);
            return;
        }

        // 移动、生命和两种射击都会在 Awake 缓存数值。先在未激活的父节点下装配，再移到场景根节点。
        var staging = new GameObject("SoloPlayerSetup");
        staging.SetActive(false);
        var player = Instantiate(playerPrefab, position, Origin.rotation, staging.transform);
        var health = player.GetComponent<MyPlayerHealth>();
        var gun = player.GetComponentInChildren<MyPlayerShooting>(true);
        if (health && health.config && gun && gun.weapon)
        {
            soloConfig = Instantiate(health.config);
            soloWeapon = Instantiate(gun.weapon);
            TalentPanel.ApplySaved(soloConfig, soloWeapon);
            health.config = soloConfig;
            gun.weapon = soloWeapon; // 第一人称也会从这个组件取武器配置
        }
        player.transform.SetParent(null, true);
        Destroy(staging);
        player.name = "Player";
        // 单机没有网络生成回调，直接应用本地存档。
        WardrobeProfile.ApplyOutfit(player, WardrobeProfile.SavedColor);
        if (!TryBindLocalPlayer(player))
        {
            player.SetActive(false);
            Debug.LogError("[GameManager] 单机绑定失败，已停用玩家", this);
        }
    }

    private void OnDestroy()
    {
        if (soloConfig) Destroy(soloConfig);
        if (soloWeapon) Destroy(soloWeapon);
    }

    private void Update()
    {
        if (!MatchLoading.CanBindPlayers || GameRoot.IsLeaving) return;
        var network = NetworkManager.Singleton;
        if (network != null && network.IsServer && network.IsListening)
        {
            foreach (var client in network.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (player != null && player.IsSpawned &&
                    player.TryGetComponent(out PlayerNetworkSetup remote) && !remote.HasStartPosition)
                    AssignStartPosition(remote);
            }
        }

        if (localPlayer != null || bindingFailed) return;
        if (network == null || !network.IsListening || network.LocalClient == null) return;

        var obj = network.LocalClient.PlayerObject;
        if (obj == null || !obj.IsSpawned || !obj.IsOwner) return;

        var setup = obj.GetComponent<PlayerNetworkSetup>();
        if (setup == null)
        {
            Debug.LogError("[GameManager] 缺少 PlayerNetworkSetup", obj);
            bindingFailed = true;
            return;
        }

        if (!setup.HasStartPosition || !setup.TalentsReady) return;

        if (!setup.ApplyStartPosition(Origin.rotation) || !TryBindLocalPlayer(obj.gameObject))
        {
            bindingFailed = true;
            return;
        }

        if (MatchLoading.IsLoading) MatchLoading.Current.PlayerBound(setup);
        else setup.SetLocalGameplayEnabled(true);
        Debug.Log($"[GameManager] 玩家 {obj.OwnerClientId} 出生于 {obj.transform.position}，本地绑定成功");
    }

    // 服务器按连接顺序占位。即使前一个玩家还没收到坐标，也不能再分配那个点。
    private readonly List<PlayerNetworkSetup> assigned = new List<PlayerNetworkSetup>();

    private void AssignStartPosition(PlayerNetworkSetup setup)
    {
        if (!setup.IsServer || setup.HasStartPosition || setup.SpawnFailed) return;
        assigned.RemoveAll(p => p == null || !p.IsSpawned);
        if (!TryPickPosition(assigned, out Vector3 position))
        {
            setup.SpawnFailed = true;
            Debug.LogError("[GameManager] 没有安全的空闲出生点，未解锁该玩家", setup);
            return;
        }
        setup.AssignPosition(position, nextPlayerNumber++);
        assigned.Add(setup);
    }

    private bool TryPickPosition(List<PlayerNetworkSetup> reserved, out Vector3 position)
    {
        var available = new List<Vector3>();
        foreach (Vector2 offset in spawnOffsets)
        {
            Vector3 point = Origin.position + new Vector3(offset.x, 0, offset.y);
            if (IsFree(point, reserved)) available.Add(point);
        }

        // 配置点用完后逐圈向外找可行走位置，避免回退到已占用的原点。
        for (int ring = 2; available.Count == 0 && ring <= 5; ring++)
        {
            for (int x = -ring; x <= ring; x++)
            for (int z = -ring; z <= ring; z++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                Vector3 point = Origin.position + new Vector3(x, 0, z) * 2.5f;
                if (UnityEngine.AI.NavMesh.SamplePosition(point, out _, 0.35f, UnityEngine.AI.NavMesh.AllAreas)
                    && IsFree(point, reserved)) available.Add(point);
            }
        }

        position = available.Count == 0 ? default : available[Random.Range(0, available.Count)];
        return available.Count > 0;
    }

    private static bool IsFree(Vector3 point, List<PlayerNetworkSetup> reserved)
    {
        if (reserved == null) return true;
        foreach (var other in reserved)
        {
            if ((point - other.StartPosition).sqrMagnitude < 4f ||
                (point - other.transform.position).sqrMagnitude < 4f) return false;
        }
        return true;
    }

    private bool TryBindLocalPlayer(GameObject player)
    {
        if (player == null) return false;
        if (localPlayer != null) return localPlayer == player;

        var health = player.GetComponent<MyPlayerHealth>();
        Camera cam = Camera.main;
        if (health == null || cam == null)
        {
            Debug.LogError(health == null ? "[GameManager] 缺少 MyPlayerHealth" :
                "[GameManager] 未找到启用的 MainCamera", this);
            return false;
        }

        var follow = cam.GetComponent<CameraFollow>();
        var view = cam.GetComponent<ViewModeController>();
        // 单机在 Awake 绑定，同一相机上的脚本可能还没执行 OnEnable。检查组件勾选状态。
        if (follow == null || !follow.enabled || view == null || !view.enabled)
        {
            Debug.LogError("[GameManager] 主相机必须启用 CameraFollow 和 ViewModeController", cam);
            return false;
        }

        // 先对齐镜头，视角控制器随后记录的俯视偏移才不会包含随机出生位移。
        follow.SetTarget(player.transform, Origin.position);
        if (!view.TryBindPlayer(player)) return false;

        health.BindUI(playerHealthText, damageImage, playerHealthSlider);
        var scores = player.GetComponent<MyPlayerScores>();
        if (scores != null && scoresText != null) scores.BindUI(scoresText);
        else Debug.LogWarning("[GameManager] 缺少分数组件或文本", this);

        var crosshair = FindObjectOfType<CrosshairView>();
        if (crosshair != null) crosshair.BindPlayer(player);
        else Debug.LogWarning("[GameManager] 未找到准星", this);

        if (player.TryGetComponent(out PlayerNameplate nameplate)) nameplate.BindLocal(view);
        localPlayer = player;
        return true;
    }
}
