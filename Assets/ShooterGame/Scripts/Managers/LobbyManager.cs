using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LobbyManager : MonoBehaviour
{
    public Button createRoomButton;
    public Button joinRoomButton;
    public Button leaveRoomButton;
    public InputField addressInput;

    public void OnCreateRoomClick()   // 创建房间 = StartHost
    {
        NetworkManager.Singleton.StartHost();
    }

    public void OnJoinRoomClick()     // 加入房间 = StartClient（先设置地址）
    {
        // 设置 UnityTransport 的 Address 为输入框里的 IP
        NetworkManager.Singleton.StartClient();
    }

    public void OnLeaveRoomClick()    // 离开/返回主菜单 = Shutdown + 回 StartScene
    {
        NetworkManager.Singleton.Shutdown();
        SceneManager.LoadScene("StartScene");
    }
}