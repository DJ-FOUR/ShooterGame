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
    private Button lanTab, relayTab, copyCode;
    private Text heading, menuHint, inputHint, copyLabel;
    private readonly Image[] signal = new Image[3];
    private Image frame;
    private string lastIp, lastCode = "";
    private Page returnPage;
    private bool cancelled;
    private float copiedUntil, connectingSince;
    private int elapsedSeconds;
    private static readonly Color32 HintColor = new(197, 220, 240, 255);
    private static readonly Color32 ErrorColor = new(255, 157, 135, 255);
    private static readonly Color32 InkColor = new(69, 42, 23, 255);

    private void Awake()
    {
        RefreshProfile();
        roster = new LobbyRoster(roomPanel.transform, playerName);
        leaveRect = (RectTransform)lobby.leaveRoomButton.transform;
        wardrobe = Instantiate(Resources.Load<GameObject>("Panel/WardrobeBadge"), transform).GetComponent<Button>();
        wardrobe.GetComponentInChildren<Text>().font = status.font;
        wardrobe.onClick.AddListener(OpenWardrobe);

        var rooms = lobby.GetComponent<LanRoomManager>();
        if (!rooms) rooms = lobby.gameObject.AddComponent<LanRoomManager>();
        browser = Instantiate(Resources.Load<LanRoomBrowser>("Panel/LanRoomBrowser"), joinPanel.transform.parent);
        // 初次隐藏时还未开始搜房，避免在 LanRoomManager.Awake 之前触发 StopSearch。
        browser.gameObject.SetActive(false);
        browser.Initialize(rooms, JoinDiscovered);
        SetupRelayControls();
        lobby.leaveRoomButton.onClick.AddListener(() => cancelled = current == Page.Connecting);
        openJoin.onClick.AddListener(() => Show(lobby.UseRelay ? Page.Join : Page.Browse));
        browser.direct.onClick.AddListener(() => Show(Page.Join));
        cancelJoin.onClick.AddListener(() => Show(lobby.UseRelay ? Page.Menu : Page.Browse));
        browser.back.onClick.AddListener(() => Show(Page.Menu));
        address.onValueChanged.AddListener(UpdateAddress);
        address.onSubmit.AddListener(_ =>
        {
            if (current == Page.Join && join.IsInteractable() && !GameRoot.IsAnyPanelOpen)
                join.onClick.Invoke();
        });
        Show(Page.Menu);
    }

    // 沿用场景按钮的外观、ButtonHoverScale 和声音。OpenJoin 没有 Inspector 事件。
    private void SetupRelayControls()
    {
        heading = transform.Find("Heading/Hint").GetComponent<Text>();
        var parent = choices.transform.parent;
        frame = new GameObject("LobbyFrame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        frame.transform.SetParent(parent, false);
        frame.transform.SetAsFirstSibling();
        frame.sprite = browser.GetComponent<Image>().sprite;
        frame.rectTransform.sizeDelta = new Vector2(528, 580);
        frame.raycastTarget = false;

        lanTab = SmallButton("LanTab", choices.transform, "局域网", -108, 206, 204, 70, 30);
        relayTab = SmallButton("RelayTab", choices.transform, "广域网", 108, 206, 204, 70, 30);
        lanTab.onClick.AddListener(() => SwitchMode(false));
        relayTab.onClick.AddListener(() => SwitchMode(true));
        menuHint = Hint("ModeHint", choices.transform, 135);
        inputHint = Hint("InputHint", joinPanel.transform, -4);
        for (int i = 0; i < signal.Length; i++)
        {
            var bar = new GameObject("Signal" + i, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            bar.transform.SetParent(roomPanel.transform, false);
            bar.rectTransform.sizeDelta = new Vector2(12, 16 + 14 * i);
            bar.rectTransform.anchoredPosition = new Vector2((i - 1) * 20, 142 + 7 * i);
            bar.raycastTarget = false;
            signal[i] = bar;
        }
        copyCode = SmallButton("CopyRoomCode", roomPanel.transform, "复制", 161, 222, 126, 56, 23);
        copyLabel = copyCode.GetComponentInChildren<Text>(true);
        copyCode.image.sprite = browser.rowPrefab.join.image.sprite;
        copyLabel.color = InkColor;
        copyCode.onClick.AddListener(() =>
        {
            if (!lobby.Relay || !lobby.Relay.Joined) return;
            GUIUtility.systemCopyBuffer = lobby.Relay.RoomCode;
            copiedUntil = Time.unscaledTime + 1.5f;
            copyLabel.text = "已复制";
        });
    }

    private Button SmallButton(string id, Transform parent, string title, float x, float y,
        float width, float height, int size)
    {
        var button = Instantiate(browser.direct, parent);
        button.name = id;
        var rect = (RectTransform)button.transform;
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
        var label = button.GetComponentInChildren<Text>(true);
        label.rectTransform.sizeDelta = rect.sizeDelta - new Vector2(16, 8);
        label.fontSize = label.resizeTextMaxSize = size;
        label.text = title;
        return button;
    }

    private Text Hint(string id, Transform parent, float y)
    {
        var label = Instantiate(detail, parent);
        label.name = id;
        label.rectTransform.anchoredPosition = new Vector2(0, y);
        label.rectTransform.sizeDelta = new Vector2(460, 58);
        label.fontSize = label.resizeTextMaxSize = 23;
        label.color = HintColor;
        return label;
    }

    private void SwitchMode(bool relay)
    {
        if (relay == lobby.UseRelay) return;
        lobby.SetMode(relay);
        if (relay != lobby.UseRelay) return;
        if (relay) lastIp = address.text;
        else lastCode = address.text;
        address.SetTextWithoutNotify(relay ? lastCode : lastIp);
        RefreshMode();
    }

    private void RefreshMode()
    {
        bool relay = lobby.UseRelay;
        SetTab(lanTab, !relay);
        SetTab(relayTab, relay);
        menuHint.color = HintColor;
        menuHint.text = relay ? "分享房间码，最多 4 人联机" : "同一网络下搜房或用 IP 直连";
        openJoin.GetComponentInChildren<Text>(true).text = relay ? "输入房间码" : "搜索房间";
        addressLabel.text = relay ? "输入房间码" : "输入房主 IP";
        ((Text)address.placeholder).text = relay ? "粘贴或输入房间码" : "例如 192.168.1.10";
    }

    private void SetTab(Button tab, bool selected)
    {
        tab.image.sprite = selected ? browser.rowPrefab.join.image.sprite : browser.direct.image.sprite;
        tab.GetComponentInChildren<Text>(true).color = selected ? InkColor : Color.white;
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
        string input = value.Trim();
        bool relay = lobby.UseRelay;
        join.interactable = relay ? UosRoomService.ValidCode(input) : LobbyManager.TryParseAddress(input, out _);
        bool invalid = input.Length > 0 && !join.interactable;
        inputHint.color = invalid ? ErrorColor : HintColor;
        inputHint.text = invalid
            ? relay ? "房间码只能包含字母、数字、短横线和下划线" : "请填写完整的 IP 地址"
            : relay ? "向房主获取房间码，注意区分大小写" : "请与房主连接同一局域网";
    }

    // 从主菜单进入时，GameRoot 优先让大厅处理返回，再决定是否打开设置。
    public bool TryGoBack()
    {
        switch (current)
        {
            case Page.Browse: browser.back.onClick.Invoke(); return true;
            case Page.Join: cancelJoin.onClick.Invoke(); return true;
            case Page.Connecting: lobby.leaveRoomButton.onClick.Invoke(); return true;
            default: return false;
        }
    }

    private void Update()
    {
        if (!GameRoot.Instance && Input.GetKeyDown(KeyCode.Escape))
        {
            if (wardrobeView) Destroy(wardrobeView.gameObject);
            else if (!GameRoot.IsLeaving && !lobby.IsStarting) TryGoBack();
        }

        var network = NetworkManager.Singleton;
        if (network == null) return;
        if (GameRoot.IsLeaving || lobby.IsStarting)
        {
            Page busy = lobby.IsStarting ? Page.Starting : Page.Leaving;
            if (current != busy && current != Page.Menu) Show(busy);
            return;
        }

        bool relay = lobby.UseRelay;
        if (relay && lobby.Relay && lobby.Relay.Connecting)
        {
            if (current != Page.Connecting) Show(Page.Connecting);
            status.text = lobby.Relay.Progress;
            UpdateElapsed();
            return;
        }
        if (current == Page.Leaving || (current == Page.Connecting && !network.IsListening))
        {
            var error = relay ? lobby.RelayError : null;
            if (!relay && current == Page.Connecting && !cancelled)
                error = "连接失败，请检查房主 IP 或网络";
            Show(returnPage);
            if (!string.IsNullOrEmpty(error))
            {
                if (current == Page.Browse) browser.ShowFailure();
                else
                {
                    var label = current == Page.Join ? inputHint : menuHint;
                    label.color = ErrorColor;
                    label.text = error;
                }
            }
            return;
        }
        if (network.IsListening)
        {
            Page next = network.IsHost ? Page.Host :
                network.IsConnectedClient ? Page.Guest : Page.Connecting;
            if (current != next) Show(next);
            if (next == Page.Connecting) UpdateElapsed();
            if (copiedUntil > 0 && Time.unscaledTime >= copiedUntil)
            {
                copyLabel.text = "复制";
                copiedUntil = 0;
            }
            if (rosterDirty && (current == Page.Host || current == Page.Guest))
            {
                rosterDirty = false;
                LayoutRoom(roster.Refresh(network));
            }
        }
        else if (current == Page.Host || current == Page.Guest)
            Show(Page.Menu);
    }

    private void UpdateElapsed()
    {
        float elapsed = Time.unscaledTime - connectingSince;
        for (int i = 0; i < signal.Length; i++)
            signal[i].color = (int)(elapsed * 3) % 3 >= i ? status.color : new Color32(64, 86, 112, 255);
        int seconds = (int)elapsed;
        if (seconds == elapsedSeconds) return;
        elapsedSeconds = seconds;
        string caption = joiningRoom ?? "请稍候";
        detail.text = $"{caption}   ·   {seconds} 秒";
    }

    private void LayoutRoom(int count)
    {
        bool host = current == Page.Host;
        string members = count == 0 ? "正在同步成员" : lobby.UseRelay
            ? $"{count} / {UosRoomService.Capacity} 人" : $"{count} 人";
        string hint = !host ? "等待房主开始游戏" : roster.CanScroll ? "滚动查看成员" :
            lobby.UseRelay ? (count >= UosRoomService.Capacity ? "房间已满" : "分享房间码邀请好友") :
            lobby.IsAdvertising ? "好友可搜索房间" : "请用 IP 直连";
        detail.text = $"{members}   ·   {hint}";

        // 名单居中，上方标题与下方按钮随可见行数向两侧展开。
        float half = roster.HalfHeight;
        status.rectTransform.anchoredPosition = new Vector2(lobby.UseRelay ? -70 : 0, 114 + half);
        ((RectTransform)copyCode.transform).anchoredPosition = new Vector2(161, 114 + half);
        detail.rectTransform.anchoredPosition = new Vector2(0, 58 + half);
        ((RectTransform)startGame.transform).anchoredPosition = new Vector2(0, -40 - half);
        leaveRect.anchoredPosition = new Vector2(0, (host ? -128 : -36) - half);
    }

    private void Show(Page page)
    {
        Page previous = current;
        if (page == Page.Connecting)
        {
            returnPage = current;
            cancelled = false;
            connectingSince = Time.unscaledTime;
            elapsedSeconds = -1;
        }
        else if (page != Page.Leaving) returnPage = Page.Menu;
        current = page;
        if (page != Page.Connecting) joiningRoom = null;
        heading.text = page == Page.Menu ? "联机大厅" : lobby.UseRelay ? "广域网大厅" : "局域网大厅";
        frame.enabled = page != Page.Browse;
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
        bool showCode = inRoom && lobby.UseRelay;
        foreach (var bar in signal) bar.enabled = page == Page.Connecting;
        copyCode.gameObject.SetActive(showCode);
        copiedUntil = 0;
        copyLabel.text = "复制";
        roster.SetVisible(inRoom);
        rosterDirty = inRoom;
        status.rectTransform.sizeDelta = new Vector2(showCode ? 306 : 470, 74);
        status.rectTransform.anchoredPosition = new Vector2(0, 56);
        detail.rectTransform.anchoredPosition = new Vector2(0, -10);
        detail.text = "";
        leaveRect.anchoredPosition = new Vector2(0, -146);
        switch (page)
        {
            case Page.Menu:
                RefreshMode();
                if (previous == Page.Browse || previous == Page.Join)
                    EventSystem.current?.SetSelectedGameObject(openJoin.gameObject);
                break;
            case Page.Browse:
                EventSystem.current?.SetSelectedGameObject(browser.direct.gameObject);
                break;
            case Page.Join:
                UpdateAddress(address.text);
                address.ActivateInputField();
                break;
            case Page.Host:
            case Page.Guest:
                status.text = showCode ? "房间码  " + lobby.Relay.RoomCode :
                    page == Page.Host ? "房间已创建" : "已加入房间";
                break;
            case Page.Connecting:
                status.text = "正在连接房间";
                UpdateElapsed();
                break;
            case Page.Leaving:
            case Page.Starting:
                status.text = page == Page.Leaving ? "正在离开房间" : "正在进入游戏";
                break;
        }
    }
}
