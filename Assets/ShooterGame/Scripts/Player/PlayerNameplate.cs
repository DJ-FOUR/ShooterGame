using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>昵称由玩家本人写入。每台设备分别按自己的镜头调整头顶画布。</summary>
[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
public sealed class PlayerNameplate : NetworkBehaviour
{
    [SerializeField] private Canvas nameCanvas;
    [SerializeField] private TextMeshProUGUI playerName;

    private readonly NetworkVariable<FixedString64Bytes> displayId = new(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    public string DisplayId => displayId.Value.ToString();
    public static event System.Action RosterChanged;
    private Camera viewCamera;
    private ViewModeController localView; // 仅本机操控的玩家需要随视角隐藏昵称

    private void Awake()
    {
        nameCanvas.enabled = false;
        playerName.text = string.Empty;
    }

    public override void OnNetworkSpawn()
    {
        // 大厅和对局共用同一个昵称。后加入的客户端也要读取已有的值。
        if (IsOwner)
        {
            PublishName();
            WardrobeProfile.OutfitSaved += PublishName;
        }
        displayId.OnValueChanged += OnNameChanged;
        playerName.text = DisplayId;
        RosterChanged?.Invoke();
    }

    public override void OnNetworkDespawn()
    {
        WardrobeProfile.OutfitSaved -= PublishName;
        displayId.OnValueChanged -= OnNameChanged;
        RosterChanged?.Invoke();
        nameCanvas.enabled = false;
        playerName.text = string.Empty;
        localView = null;
    }

    private void OnNameChanged(FixedString64Bytes previous, FixedString64Bytes current)
    {
        playerName.text = current.ToString();
        RosterChanged?.Invoke();
    }

    private static string LocalName()
    {
        string id = WardrobeProfile.DisplayId.Trim();
        // 与换装输入框的 12 字符限制保持一致，避免旧存档超出网络字符串容量。
        return id.Length == 0 || id.Length > 12 ? "小玩家" : id;
    }

    private void PublishName()
    {
        if (IsSpawned && IsOwner) displayId.Value = new FixedString64Bytes(LocalName());
    }

    public void BindLocal(ViewModeController view)
    {
        if (IsSpawned && !IsOwner) return;
        localView = view;
        if (!IsSpawned) playerName.text = LocalName();
    }

    private void LateUpdate()
    {
        bool hideSelf = localView != null && (localView.IsTransitioning ||
            localView.CurrentMode == ViewModeController.ViewMode.FirstPerson);
        if (hideSelf || string.IsNullOrEmpty(playerName.text) || GameRoot.IsLeaving)
        {
            nameCanvas.enabled = false;
            return;
        }

        // 玩家会从大厅跨场景保留，不能在 Awake 缓存大厅相机。
        if (!viewCamera || !viewCamera.isActiveAndEnabled)
            viewCamera = SceneManager.GetActiveScene().name == "MainScene" ? Camera.main : null;
        nameCanvas.enabled = viewCamera != null;
        if (viewCamera) nameCanvas.transform.rotation = viewCamera.transform.rotation;
    }
}
