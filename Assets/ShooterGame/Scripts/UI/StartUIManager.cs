using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class StartUIManager : MonoBehaviour
{

    // 单人：和原来一样，直接进入游戏场景
    public void OnSinglePlayerButtonClick()
    {
        SceneManager.LoadScene("MainScene");
    }

    // 多人：先进入开房间/加入房间的大厅
    public void OnMultiplayerButtonClick()
    {
        SceneManager.LoadScene("LobbyScene");
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    // setting 按钮的中转：面板由 GameRoot 的面板管理器统一创建
    public void OpenSettings()
    {
        GameRoot.Panels.Push(new SettingsPanel());
    }


}
