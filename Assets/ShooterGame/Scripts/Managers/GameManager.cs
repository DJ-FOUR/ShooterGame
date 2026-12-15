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

    private GameObject localPlayer;

    private void Awake()
    {
        // 联机模式下玩家由 NetworkManager 生成，这里只负责单机
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) return;

        SpawnLocalPlayer();
    }

    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    /// <summary>单机：从预制体生成玩家，并把场景里的 UI 引用交给玩家组件</summary>
    private void SpawnLocalPlayer()
    {
        if (playerPrefab == null)
        {
            Debug.LogWarning("[GameManager] 没有配置 playerPrefab，单机不会生成玩家");
            return;
        }

        Transform point = playerSpawnPoint != null ? playerSpawnPoint : transform;
        localPlayer = Instantiate(playerPrefab, point.position, point.rotation);
        localPlayer.name = "Player";

        MyPlayerHealth health = localPlayer.GetComponent<MyPlayerHealth>();
        if (health != null)
        {
            // 预制体里的这些字段是空的，场景里的 UI 要在这里补上
            health.BindUI(playerHealthText, damageImage, playerHealthSlider);
        }

        MyPlayerScores scores = localPlayer.GetComponent<MyPlayerScores>();
        if (scores != null)
        {
            scores.ScoresText = scoresText;
        }
    }

    public void OnStartServerBtnClick()
    {
        if (NetworkManager.Singleton.StartServer())
        {
            Debug.Log("start server suc");
        }
        else
        {
            Debug.Log("start server fail");
        }
    }
    public void OnStartClientBtnClick()
    {
        if (NetworkManager.Singleton.StartClient())
        {
            Debug.Log("start client suc");
        }
        else
        {
            Debug.Log("start client fail");
        }
    }
    public void OnStartHostBtnClick()
    {
        if (NetworkManager.Singleton.StartHost())
        {
            Debug.Log("start host suc");
        }
        else
        {
            Debug.Log("start host fail");
        }
    }
    public void OnShutdownNetworkBtnClick()
    {
        NetworkManager.Singleton.Shutdown();
        Debug.Log("shut down network");
    }
}
