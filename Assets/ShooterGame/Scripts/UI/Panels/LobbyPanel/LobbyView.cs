using System.Net;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>只读现有会话状态。建房、加入、开始和退出仍由场景中原来的按钮事件处理。</summary>
public sealed class LobbyView : MonoBehaviour
{
    [SerializeField] private GameObject choices;
    [SerializeField] private GameObject joinPanel;
    [SerializeField] private GameObject roomPanel;
    [SerializeField] private Button openJoin;
    [SerializeField] private Button cancelJoin;
    [SerializeField] private Button join;
    [SerializeField] private Button startGame;
    [SerializeField] private InputField address;
    [SerializeField] private Text addressLabel;
    [SerializeField] private Text status;
    [SerializeField] private Text detail;
    [SerializeField] private Text playerName;
    [SerializeField] private Renderer pajamas;
    [SerializeField] private LobbyManager lobby;
    [SerializeField] private GameObject previewRoom;
    [SerializeField] private GameObject localPlayer;
    [SerializeField] private Text leaveLabel;
    private Button wardrobe;
    private WardrobeView wardrobeView;

    private enum Page { Menu, Browse, Join, Connecting, Host, Guest, Leaving, Starting }
    private LanRoomBrowser browser;
    private string joiningRoom;
    private Page current;
    private LobbyRoster roster;
    private bool rosterDirty;
    private RectTransform leaveRect;
    private Vector2 defaultLeavePosition;

    private void Awake()
    {
        RefreshProfile();
        roster = new LobbyRoster(roomPanel.transform, playerName);
        leaveRect = (RectTransform)lobby.leaveRoomButton.transform;
        defaultLeavePosition = leaveRect.anchoredPosition;
        wardrobe = Instantiate(Resources.Load<GameObject>("Panel/WardrobeBadge"), transform).GetComponent<Button>();
        wardrobe.onClick.AddListener(OpenWardrobe);

        var rooms = lobby.GetComponent<LanRoomManager>();
        if (!rooms) rooms = lobby.gameObject.AddComponent<LanRoomManager>();
        browser = Instantiate(Resources.Load<LanRoomBrowser>("Panel/LanRoomBrowser"), joinPanel.transform.parent);
        browser.Initialize(rooms, JoinDiscovered);
        openJoin.onClick.AddListener(() => Show(Page.Browse));
        browser.direct.onClick.AddListener(() =>
        {
            Show(Page.Join);
            address.ActivateInputField();
        });
        cancelJoin.onClick.AddListener(() => Show(Page.Browse));
        browser.back.onClick.AddListener(() =>
        {
            Show(Page.Menu);
            EventSystem.current?.SetSelectedGameObject(openJoin.gameObject);
        });
        address.onValueChanged.AddListener(UpdateAddress);
        Show(Page.Menu);
    }

    private void JoinDiscovered(RoomInfo room)
    {
        if (!lobby.JoinLanRoom(room))
        {
            browser.ShowFailure();
            return;
        }
        joiningRoom = LanRoomRow.Title(room);
        Show(Page.Connecting);
    }

    private void OnEnable()
    {
        PlayerNameplate.RosterChanged += MarkRosterDirty;
        rosterDirty = true;
    }

    private void OnDisable()
    {
        PlayerNameplate.RosterChanged -= MarkRosterDirty;
    }

    // 等 NGO 完成当次生成或移除，下一次 Update 统一刷新。
    private void MarkRosterDirty() => rosterDirty = true;

    private void RefreshProfile()
    {
        playerName.text = WardrobeProfile.DisplayId;
        if (ColorUtility.TryParseHtmlString("#" + WardrobeProfile.Outfit, out Color color))
            WardrobeProfile.Tint(pajamas, color);
    }

    private void OpenWardrobe()
    {
        if (wardrobeView || GameRoot.IsAnyPanelOpen || GameRoot.IsLeaving || lobby.IsStarting) return;
        if (GameRoot.Instance)
        {
            GameRoot.Panels.Push(new WardrobePanel(GetComponent<Canvas>()));
            wardrobeView = GameRoot.Panels.Top?.Root.GetComponent<WardrobeView>();
        }
        else
        {
            // 从编辑器直接运行大厅时，换装页挂在本地画布。
            wardrobeView = Instantiate(Resources.Load<GameObject>("Panel/Wardrobe"), transform).GetComponent<WardrobeView>();
            choices.transform.parent.gameObject.SetActive(false);
        }
        if (!wardrobeView) return;
        // 两处共用预览贴图和拍摄位置，同时渲染会叠出两个角色。
        previewRoom.SetActive(false);
        localPlayer.SetActive(false);
        wardrobe.gameObject.SetActive(false);
        wardrobeView.Closed += RestorePreview;
    }

    private void RestorePreview()
    {
        if (!this || !isActiveAndEnabled) return;
        wardrobeView = null;
        RefreshProfile();
        previewRoom.SetActive(true);
        localPlayer.SetActive(true);
        wardrobe.gameObject.SetActive(true);
        choices.transform.parent.gameObject.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(wardrobe.gameObject);
    }

    private void UpdateAddress(string value)
    {
        bool valid = IPAddress.TryParse(value.Trim(), out _);
        addressLabel.text = valid || string.IsNullOrWhiteSpace(value) ? "房主 IP" : "请输入正确的 IP 地址";
        join.interactable = valid;
    }

    private void Update()
    {
        if (!GameRoot.Instance && wardrobeView && Input.GetKeyDown(KeyCode.Escape))
            Destroy(wardrobeView.gameObject);

        var network = NetworkManager.Singleton;
        if (network == null) return;
        if (GameRoot.IsLeaving || lobby.IsStarting)
        {
            Page busy = lobby.IsStarting ? Page.Starting : Page.Leaving;
            if (current != busy && current != Page.Menu) Show(busy);
            return;
        }

        if (network.IsListening)
        {
            Page next = network.IsHost ? Page.Host :
                network.IsConnectedClient ? Page.Guest : Page.Connecting;
            if (current != next) Show(next);
            if (rosterDirty && (current == Page.Host || current == Page.Guest))
            {
                rosterDirty = false;
                RefreshRoom(network);
            }
        }
        else if (current == Page.Connecting)
        {
            if (joiningRoom != null)
            {
                Show(Page.Browse);
                browser.ShowFailure();
            }
            else
            {
                Show(Page.Join);
                addressLabel.text = "连接失败，请检查房主 IP";
            }
        }
        else if (current == Page.Host || current == Page.Guest || current == Page.Leaving)
        {
            Show(Page.Menu);
        }
    }

    private void RefreshRoom(NetworkManager network)
    {
        int count = roster.Refresh(network);
        string countText = count == 0 ? "正在同步成员" : $"房间人数   {count}";
        if (roster.CanScroll) countText += "    滚动查看";
        detail.text = current == Page.Host ? countText : $"{countText}    等待房主开始游戏";

        // 名单居中，上方标题与下方按钮随可见行数向两侧展开。
        float halfHeight = roster.HalfHeight;
        status.rectTransform.anchoredPosition = new Vector2(0, 121 + halfHeight);
        detail.rectTransform.anchoredPosition = new Vector2(0, 53 + halfHeight);
        ((RectTransform)startGame.transform).anchoredPosition = new Vector2(0, -53 - halfHeight);
        leaveRect.anchoredPosition = new Vector2(0, (current == Page.Host ? -168 : -53) - halfHeight);
    }

    private void Show(Page page)
    {
        current = page;
        if (page != Page.Connecting) joiningRoom = null;
        browser.gameObject.SetActive(page == Page.Browse);
        choices.SetActive(page == Page.Menu);
        joinPanel.SetActive(page == Page.Join);
        roomPanel.SetActive(page != Page.Menu && page != Page.Join && page != Page.Browse);
        startGame.gameObject.SetActive(page == Page.Host);
        bool busy = page == Page.Leaving || page == Page.Starting;
        wardrobe.interactable = !busy && page != Page.Connecting;
        lobby.leaveRoomButton.gameObject.SetActive(!busy);
        leaveLabel.text = page == Page.Connecting ? "取消连接" : page == Page.Host ? "解散房间" : "离开房间";
        bool inRoom = page == Page.Host || page == Page.Guest;
        roster.SetVisible(inRoom);
        rosterDirty = inRoom;
        status.rectTransform.anchoredPosition = new Vector2(0, 179);
        detail.rectTransform.anchoredPosition = new Vector2(0, 89);
        leaveRect.anchoredPosition = defaultLeavePosition;
        switch (page)
        {
            case Page.Join:
                UpdateAddress(address.text);
                break;
            case Page.Host:
                status.text = lobby.IsAdvertising ? "房间已创建" : "搜房不可用，请用 IP 直连";
                break;
            case Page.Guest:
                status.text = "已加入房间";
                break;
            case Page.Connecting:
                status.text = "正在连接";
                detail.text = joiningRoom ?? address.text.Trim();
                break;
            case Page.Leaving:
            case Page.Starting:
                status.text = page == Page.Leaving ? "正在离开房间" : "正在进入游戏";
                detail.text = "";
                break;
        }
    }
}
