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

    private enum Page { Menu, Join, Connecting, Host, Guest }
    private Page current;
    private int playerCount = -1;

    private void Awake()
    {
        playerName.text = WardrobeProfile.DisplayId;
        if (ColorUtility.TryParseHtmlString("#" + WardrobeProfile.Outfit, out Color color))
            WardrobeProfile.Tint(pajamas, color);

        openJoin.onClick.AddListener(() =>
        {
            Show(Page.Join);
            address.ActivateInputField();
        });
        cancelJoin.onClick.AddListener(() =>
        {
            Show(Page.Menu);
            EventSystem.current?.SetSelectedGameObject(openJoin.gameObject);
        });
        address.onValueChanged.AddListener(UpdateAddress);
        Show(Page.Menu);
    }

    private void UpdateAddress(string value)
    {
        bool valid = IPAddress.TryParse(value.Trim(), out _);
        addressLabel.text = valid || string.IsNullOrWhiteSpace(value) ? "房主 IP" : "请输入正确的 IP 地址";
        join.interactable = valid;
    }

    private void Update()
    {
        var network = NetworkManager.Singleton;
        if (network == null || GameRoot.IsLeaving) return;

        if (network.IsListening)
        {
            Page next = network.IsHost ? Page.Host :
                network.IsConnectedClient ? Page.Guest : Page.Connecting;
            if (current != next) Show(next);
            if (current == Page.Host && playerCount != network.ConnectedClientsIds.Count)
            {
                playerCount = network.ConnectedClientsIds.Count;
                detail.text = $"房间人数   {playerCount}";
            }
        }
        else if (current == Page.Connecting)
        {
            Show(Page.Join);
            addressLabel.text = "连接失败，请检查房主 IP";
        }
        else if (current == Page.Host || current == Page.Guest)
        {
            Show(Page.Menu);
        }
    }

    private void Show(Page page)
    {
        current = page;
        choices.SetActive(page == Page.Menu);
        joinPanel.SetActive(page == Page.Join);
        roomPanel.SetActive(page == Page.Host || page == Page.Guest || page == Page.Connecting);
        startGame.gameObject.SetActive(page == Page.Host);
        playerCount = -1;
        switch (page)
        {
            case Page.Join:
                UpdateAddress(address.text);
                break;
            case Page.Host:
                status.text = "房间已创建";
                break;
            case Page.Guest:
                status.text = "已加入房间";
                detail.text = "等待房主开始游戏";
                break;
            case Page.Connecting:
                status.text = "正在连接";
                detail.text = address.text.Trim();
                break;
        }
    }
}
